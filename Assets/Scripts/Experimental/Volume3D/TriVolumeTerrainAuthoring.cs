using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TriVoxel.Runtime;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace TriVoxel.Experimental.Volume3D
{
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshCollider))]
    public class TriVolumeTerrainAuthoring : MonoBehaviour, ITriTerrainSourceVisibilityExempt
    {
        [Header("Input")]
        public TriContourTerrainAuthoring sourceAuthoring;
        public TriContourTerrainAsset sourceContourAsset;
        public List<Vector2> fallbackControlPoints = new List<Vector2>();
        public Texture2D depthMap;

        [Header("Generation")]
        public TriVolumeGenerationSettings generationSettings;

        [Header("Output")]
        public bool applyToMeshCollider = true;
        public bool renderPrimarySurfaceMesh = true;
        public bool hidePrimarySurfaceWhenTetraSurfaceVisible = true;
        public bool rebuildOnValidate = false;
        public TriVolumeTerrainAsset exportAsset;
        [Header("Debug")]
        public bool drawTetraGizmos = false;
        public bool drawTetraGizmosInPlayMode = false;
        public bool drawFullTetraGizmos = false;
        [Min(1)] public int tetraGizmoMaxCount = 2000;
        [Min(1)] public int tetraGizmoHardSafetyMaxCount = 30000;
        public bool showTetraGizmoStats = true;
        public Color tetraGizmoColor = new Color(0.12f, 0.9f, 0.85f, 1f);
        [Header("Tetra Surface")]
        public bool renderTetraSurfaceMesh = false;
        public bool renderTetraSurfaceInPlayMode = true;
        public Material tetraSurfaceMaterial;
        public bool tetraSurfaceUseParentMaterialWhenUnassigned = true;
        public ShadowCastingMode tetraSurfaceShadowCastingMode = ShadowCastingMode.Off;
        public bool tetraSurfaceReceiveShadows = false;
        [Header("Runtime")]
        public bool autoBuildOnPlay = true;
        public bool disableLegacyContourLoaderOnPlay = true;

        [SerializeField, HideInInspector] private Mesh generatedMesh;
        [SerializeField, HideInInspector] private Vector3Int generatedResolution = new Vector3Int(64, 64, 24);
        [SerializeField, HideInInspector] private Vector3 generatedOrigin;
        [SerializeField, HideInInspector] private Vector3 generatedVoxelSize = Vector3.one;
        [SerializeField, HideInInspector] private byte[] generatedOccupancy = new byte[0];
        [SerializeField, HideInInspector] private Vector3[] generatedTetraVertices = new Vector3[0];
        [SerializeField, HideInInspector] private int[] generatedTetrahedra = new int[0];

        static readonly List<Vector2> s_ContourBuffer = new List<Vector2>(1024);

        void Reset()
        {
            generationSettings = TriVolumeGenerationSettings.CreateDefault();
        }

        void Awake()
        {
            if (!Application.isPlaying)
                return;

            if (disableLegacyContourLoaderOnPlay)
                DisableLegacyContourLoader();

            if (autoBuildOnPlay)
                RebuildVolumeMesh();
        }

        void OnEnable()
        {
            if (!Application.isPlaying && generatedMesh != null)
                generatedMesh.hideFlags = HideFlags.DontSave;
        }

        void OnValidate()
        {
            if (!rebuildOnValidate)
                return;

            RebuildVolumeMesh();
        }

        [ContextMenu("Rebuild Volume Mesh")]
        void RebuildVolumeMeshFromContextMenu()
        {
            RebuildVolumeMesh();
        }

        public bool RebuildVolumeMesh()
        {
            if (!TryResolveContour(out List<Vector2> contour, out string contourError))
            {
                if (!string.IsNullOrEmpty(contourError))
                    Debug.LogWarning("[TriVolumeTerrainAuthoring] " + contourError, this);
                ClearTetraSurfaceRenderer();
                return false;
            }

            if (!TriVolumeBuildPipeline.TryBuildFromContour(
                    contour,
                    depthMap,
                    generationSettings,
                    out TriVolumeBuildArtifacts buildArtifacts,
                    out string buildError))
            {
                if (!string.IsNullOrEmpty(buildError))
                    Debug.LogWarning("[TriVolumeTerrainAuthoring] " + buildError, this);
                ClearTetraSurfaceRenderer();
                return false;
            }

            Vector3Int resolution = buildArtifacts.Resolution;
            Vector3 origin = buildArtifacts.Origin;
            Vector3 voxelSize = buildArtifacts.VoxelSize;
            byte[] occupancy = buildArtifacts.Occupancy;
            Vector3[] vertices = buildArtifacts.Vertices;
            int[] triangles = buildArtifacts.Triangles;
            Vector3[] normals = buildArtifacts.Normals;
            Vector2[] uv = buildArtifacts.Uv;

            EnsureGeneratedMesh();
            ConfigureMeshIndexFormat(generatedMesh, vertices.Length);
            generatedMesh.Clear();
            generatedMesh.vertices = vertices;
            generatedMesh.triangles = triangles;
            if (uv != null && uv.Length == vertices.Length)
                generatedMesh.uv = uv;
            if (normals != null && normals.Length == vertices.Length)
                generatedMesh.normals = normals;
            else
                generatedMesh.RecalculateNormals();
            generatedMesh.RecalculateBounds();

            MeshFilter mf = GetComponent<MeshFilter>();
            if (!mf)
                return false;
            mf.sharedMesh = generatedMesh;

            if (applyToMeshCollider)
            {
                MeshCollider col = GetComponent<MeshCollider>();
                TriMeshColliderUtil.RebindSharedMesh(col, generatedMesh);
            }

            generatedResolution = resolution;
            generatedOrigin = origin;
            generatedVoxelSize = voxelSize;
            generatedOccupancy = CopyArray(occupancy);
            generatedTetraVertices = buildArtifacts.TetraVertices != null ? buildArtifacts.TetraVertices : new Vector3[0];
            generatedTetrahedra = buildArtifacts.Tetrahedra != null ? buildArtifacts.Tetrahedra : new int[0];

            RefreshTetraSurfaceRenderer();
            return true;
        }

        public bool ExportToAsset()
        {
            if (!exportAsset)
            {
                Debug.LogWarning("[TriVolumeTerrainAuthoring] Export failed: exportAsset is null.", this);
                return false;
            }

            if (!generatedMesh || generatedMesh.vertexCount <= 0)
            {
                if (!RebuildVolumeMesh())
                    return false;
            }

            exportAsset.silhouetteTexture = ResolveSilhouetteTexture();
            exportAsset.depthTexture = generationSettings.useDepthMap ? depthMap : null;
            exportAsset.voxelResolution = generatedResolution;
            exportAsset.voxelSize = generatedVoxelSize;
            exportAsset.volumeOrigin = generatedOrigin;
            exportAsset.occupancy = CopyArray(generatedOccupancy);
            exportAsset.vertices = generatedMesh.vertices;
            exportAsset.triangles = generatedMesh.triangles;
            exportAsset.normals = generatedMesh.normals;
            exportAsset.uv = generatedMesh.uv;
            exportAsset.tetraVertices = generatedTetraVertices != null ? generatedTetraVertices : new Vector3[0];
            exportAsset.tetrahedra = generatedTetrahedra != null ? generatedTetrahedra : new int[0];
            exportAsset.strictMatchMarchingCubesBoundary = generationSettings.ResolveStrictMatchMarchingCubesBoundary();

    #if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(exportAsset);
            UnityEditor.AssetDatabase.SaveAssets();
    #endif
            return true;
        }

        [ContextMenu("Export Volume Asset")]
        void ExportToAssetFromContextMenu()
        {
            ExportToAsset();
        }

        Texture2D ResolveSilhouetteTexture()
        {
            if (sourceAuthoring && sourceAuthoring.silhouetteSource)
                return sourceAuthoring.silhouetteSource;
            if (sourceContourAsset && sourceContourAsset.silhouetteTexture)
                return sourceContourAsset.silhouetteTexture;
            return null;
        }

        bool TryResolveContour(out List<Vector2> contour, out string error)
        {
            contour = s_ContourBuffer;
            contour.Clear();
            error = null;

            TriContourTerrainAuthoring authoring = sourceAuthoring ? sourceAuthoring : GetComponent<TriContourTerrainAuthoring>();
            if (authoring && authoring.controlPoints != null && authoring.controlPoints.Count >= 3)
            {
                contour.AddRange(authoring.controlPoints);
            }
            else if (sourceContourAsset && sourceContourAsset.controlPoints != null && sourceContourAsset.controlPoints.Length >= 3)
            {
                contour.AddRange(sourceContourAsset.controlPoints);
            }
            else if (fallbackControlPoints != null && fallbackControlPoints.Count >= 3)
            {
                contour.AddRange(fallbackControlPoints);
            }
            else
            {
                error = "No valid contour source found. Assign sourceAuthoring/sourceContourAsset/fallbackControlPoints.";
                return false;
            }

            TrimDuplicatedClosingPoint(contour);
            if (contour.Count < 3)
            {
                error = "Resolved contour has fewer than 3 points.";
                return false;
            }

            return true;
        }

        void DisableLegacyContourLoader()
        {
            TriContourTerrainLoader legacyLoader = GetComponent<TriContourTerrainLoader>();
            if (!legacyLoader)
                return;

            legacyLoader.applyOnAwake = false;
            legacyLoader.enabled = false;
        }

        static void TrimDuplicatedClosingPoint(List<Vector2> points)
        {
            if (points == null || points.Count < 2)
                return;

            Vector2 first = points[0];
            Vector2 last = points[points.Count - 1];
            if ((first - last).sqrMagnitude <= 0.000001f)
                points.RemoveAt(points.Count - 1);
        }

        void EnsureGeneratedMesh()
        {
            if (generatedMesh)
                return;

            generatedMesh = new Mesh();
            generatedMesh.name = "TriVolumeTerrainMesh";
            if (!Application.isPlaying)
                generatedMesh.hideFlags = HideFlags.DontSave;
        }

        void ConfigureMeshIndexFormat(Mesh mesh, int vertexCount)
        {
            if (!mesh)
                return;

            if (vertexCount > 65535)
            {
                if (SystemInfo.supports32bitsIndexBuffer)
                {
                    mesh.indexFormat = IndexFormat.UInt32;
                }
                else
                {
                    mesh.indexFormat = IndexFormat.UInt16;
                    Debug.LogWarning(
                        $"[TriVolumeTerrainAuthoring] Vertex count ({vertexCount}) exceeds 65535 but 32-bit index buffers are unsupported on this platform. " +
                        "Reduce volume resolution.",
                        this);
                }
                return;
            }

            mesh.indexFormat = IndexFormat.UInt16;
        }

        void OnDisable()
        {
            ClearTetraSurfaceRenderer();

            if (Application.isPlaying)
                return;

            if (generatedMesh)
                DestroyImmediate(generatedMesh);
            generatedMesh = null;
        }

        void OnDrawGizmosSelected()
        {
            if (!drawTetraGizmos)
                return;
            if (Application.isPlaying && !drawTetraGizmosInPlayMode)
                return;
            if (generatedTetraVertices == null || generatedTetrahedra == null || generatedTetrahedra.Length < 4)
                return;

            int tetraCount = generatedTetrahedra.Length / 4;
            int safetyMax = Mathf.Max(1, tetraGizmoHardSafetyMaxCount);
            bool requestedFull = drawFullTetraGizmos;
            bool forcedSampleBySafety = requestedFull && tetraCount > safetyMax;
            bool drawFull = requestedFull && !forcedSampleBySafety;
            int maxCount = Mathf.Max(1, tetraGizmoMaxCount);
            int drawCount = drawFull ? tetraCount : Mathf.Min(maxCount, tetraCount);
            int step = drawFull ? 1 : Mathf.Max(1, tetraCount / drawCount);

            Gizmos.color = tetraGizmoColor;
            for (int i = 0; i < drawCount; i++)
            {
                int tetraIndex = drawFull ? i : Mathf.Min(i * step, tetraCount - 1);
                int baseIdx = tetraIndex * 4;
                int a = generatedTetrahedra[baseIdx + 0];
                int b = generatedTetrahedra[baseIdx + 1];
                int c = generatedTetrahedra[baseIdx + 2];
                int d = generatedTetrahedra[baseIdx + 3];
                if (!IsValidTetraVertexIndex(a) || !IsValidTetraVertexIndex(b) || !IsValidTetraVertexIndex(c) || !IsValidTetraVertexIndex(d))
                    continue;

                Vector3 va = transform.TransformPoint(generatedTetraVertices[a]);
                Vector3 vb = transform.TransformPoint(generatedTetraVertices[b]);
                Vector3 vc = transform.TransformPoint(generatedTetraVertices[c]);
                Vector3 vd = transform.TransformPoint(generatedTetraVertices[d]);
                Gizmos.DrawLine(va, vb);
                Gizmos.DrawLine(vb, vc);
                Gizmos.DrawLine(vc, va);
                Gizmos.DrawLine(va, vd);
                Gizmos.DrawLine(vb, vd);
                Gizmos.DrawLine(vc, vd);
            }

    #if UNITY_EDITOR
            if (showTetraGizmoStats)
            {
                Vector3 worldBoundsCenter = transform.position;
                if (generatedMesh != null)
                    worldBoundsCenter = transform.TransformPoint(generatedMesh.bounds.center);
                else if (generatedTetraVertices.Length > 0)
                    worldBoundsCenter = transform.TransformPoint(generatedTetraVertices[0]);
                Handles.color = tetraGizmoColor;
                string mode = drawFull ? "Full" : "Sampled";
                string safety = forcedSampleBySafety
                    ? $" (Safety cap active: tetraCount {tetraCount} > {safetyMax})"
                    : string.Empty;
                Handles.Label(worldBoundsCenter, $"Tetra Count: {tetraCount} | Drawn: {drawCount} | Mode: {mode}{safety}");
            }
    #endif
        }

        bool IsValidTetraVertexIndex(int index)
        {
            return generatedTetraVertices != null &&
                   index >= 0 &&
                   index < generatedTetraVertices.Length;
        }

        void RefreshTetraSurfaceRenderer()
        {
            TriVolumeTetraSurfaceRenderer tetraRenderer = GetComponent<TriVolumeTetraSurfaceRenderer>();
            bool tetraSurfaceVisible = false;
            if (!renderTetraSurfaceMesh)
            {
                if (tetraRenderer)
                    tetraRenderer.Clear();
                ApplyPrimarySurfaceRendererState(false);
                return;
            }

            if (!tetraRenderer)
                tetraRenderer = gameObject.AddComponent<TriVolumeTetraSurfaceRenderer>();

            tetraRenderer.renderInPlayMode = renderTetraSurfaceInPlayMode;
            tetraRenderer.surfaceMaterial = tetraSurfaceMaterial;
            tetraRenderer.useParentMaterialWhenUnassigned = tetraSurfaceUseParentMaterialWhenUnassigned;
            tetraRenderer.shadowCastingMode = tetraSurfaceShadowCastingMode;
            tetraRenderer.receiveShadows = tetraSurfaceReceiveShadows;
            if (Application.isPlaying && !renderTetraSurfaceInPlayMode)
            {
                tetraRenderer.Clear();
                ApplyPrimarySurfaceRendererState(false);
                return;
            }

            bool hasTetraData = generatedTetraVertices != null &&
                                generatedTetraVertices.Length >= 4 &&
                                generatedTetrahedra != null &&
                                generatedTetrahedra.Length >= 4;
            bool strictShellMatch = generationSettings.ResolveStrictMatchMarchingCubesBoundary();
            if (hasTetraData)
            {
                tetraSurfaceVisible = tetraRenderer.Apply(generatedTetraVertices, generatedTetrahedra);
                if (!tetraSurfaceVisible &&
                    strictShellMatch &&
                    generatedMesh &&
                    generatedMesh.vertexCount >= 3)
                {
                    tetraSurfaceVisible = tetraRenderer.ApplySurfaceMesh(
                        generatedMesh.vertices,
                        generatedMesh.triangles,
                        generatedMesh.normals,
                        generatedMesh.uv,
                        "StrictMCShell");
                }
            }
            else
            {
                if (strictShellMatch && generatedMesh && generatedMesh.vertexCount >= 3)
                {
                    tetraSurfaceVisible = tetraRenderer.ApplySurfaceMesh(
                        generatedMesh.vertices,
                        generatedMesh.triangles,
                        generatedMesh.normals,
                        generatedMesh.uv,
                        "StrictMCShell");
                }
                else
                {
                    tetraSurfaceVisible = tetraRenderer.Apply(generatedTetraVertices, generatedTetrahedra);
                }
            }
            if (!tetraSurfaceVisible)
            {
                int tetraCount = generatedTetrahedra != null ? generatedTetrahedra.Length / 4 : 0;
                Debug.LogWarning(
                    $"[TriVolumeTerrainAuthoring] Tetra surface render apply failed. tetraCount={tetraCount}, vertexCount={(generatedTetraVertices == null ? 0 : generatedTetraVertices.Length)}, reason={tetraRenderer.LastStatusMessage}",
                    this);
            }

            ApplyPrimarySurfaceRendererState(tetraSurfaceVisible);
        }

        void ClearTetraSurfaceRenderer()
        {
            TriVolumeTetraSurfaceRenderer tetraRenderer = GetComponent<TriVolumeTetraSurfaceRenderer>();
            if (tetraRenderer)
                tetraRenderer.Clear();
            ApplyPrimarySurfaceRendererState(false);
        }

        void ApplyPrimarySurfaceRendererState(bool tetraSurfaceVisible)
        {
            MeshRenderer renderer = GetComponent<MeshRenderer>();
            if (!renderer)
                return;

            bool showPrimary = renderPrimarySurfaceMesh;
            if (hidePrimarySurfaceWhenTetraSurfaceVisible && tetraSurfaceVisible)
                showPrimary = false;
            renderer.enabled = showPrimary;
        }

        static byte[] CopyArray(byte[] src)
        {
            if (src == null || src.Length == 0)
                return new byte[0];

            byte[] dst = new byte[src.Length];
            for (int i = 0; i < src.Length; i++)
                dst[i] = src[i];
            return dst;
        }
    }
}
