using UnityEngine;
using UnityEngine.Rendering;
using TriVoxel.Runtime;

namespace TriVoxel.Experimental.Volume3D
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshCollider))]
    public class TriVolumeTerrainLoader : MonoBehaviour, ITriTerrainSourceVisibilityExempt, ITriTerrainRuntimeLoader
    {
        public TriVolumeTerrainAsset terrainAsset;
        public bool applyOnAwake = true;
        public bool renderPrimarySurfaceMesh = true;
        public bool hidePrimarySurfaceWhenTetraSurfaceVisible = true;
        public bool disableTriGridGenerator = true;
        public bool disableLegacyContourLoader = true;
        [Header("Tetra Surface")]
        public bool renderTetraSurfaceMesh = false;
        public bool renderTetraSurfaceInPlayMode = true;
        public Material tetraSurfaceMaterial;
        public bool tetraSurfaceUseParentMaterialWhenUnassigned = true;
        public ShadowCastingMode tetraSurfaceShadowCastingMode = ShadowCastingMode.Off;
        public bool tetraSurfaceReceiveShadows = false;

        public Object TerrainAssetObject
        {
            get => terrainAsset;
            set => terrainAsset = value as TriVolumeTerrainAsset;
        }

        public bool ApplyOnAwake
        {
            get => applyOnAwake;
            set => applyOnAwake = value;
        }

        public bool CanLoadAsset(Object terrainAsset)
        {
            return terrainAsset is TriVolumeTerrainAsset;
        }

        private Mesh runtimeMesh;

        void Awake()
        {
            if (disableLegacyContourLoader)
                DisableLegacyLoader();

            if (applyOnAwake)
                ApplyTerrain();
        }

        public bool ApplyTerrain()
        {
            if (!terrainAsset || !terrainAsset.HasMeshData)
            {
                Debug.LogWarning("[TriVolumeTerrainLoader] Missing or invalid terrain asset.", this);
                ClearTetraSurfaceRenderer();
                return false;
            }

            if (disableTriGridGenerator)
            {
                TriGridGenerator generator = GetComponent<TriGridGenerator>();
                if (generator)
                    generator.enabled = false;
            }

            MeshFilter mf = GetComponent<MeshFilter>();
            MeshCollider col = GetComponent<MeshCollider>();
            if (!mf || !col)
                return false;

            EnsureRuntimeMesh();
            ConfigureMeshIndexFormat(runtimeMesh, terrainAsset.vertices != null ? terrainAsset.vertices.Length : 0);
            runtimeMesh.Clear();
            runtimeMesh.vertices = terrainAsset.vertices;
            runtimeMesh.triangles = terrainAsset.triangles;
            if (terrainAsset.uv != null && terrainAsset.uv.Length == terrainAsset.vertices.Length)
                runtimeMesh.uv = terrainAsset.uv;
            if (terrainAsset.normals != null && terrainAsset.normals.Length == terrainAsset.vertices.Length)
                runtimeMesh.normals = terrainAsset.normals;
            else
                runtimeMesh.RecalculateNormals();
            runtimeMesh.RecalculateBounds();

            mf.mesh = runtimeMesh;
            TriMeshColliderUtil.RebindSharedMesh(col, runtimeMesh);
            RefreshTetraSurfaceRenderer();
            return true;
        }

        [ContextMenu("Apply Terrain Asset")]
        void ApplyTerrainFromContextMenu()
        {
            ApplyTerrain();
        }

        void EnsureRuntimeMesh()
        {
            if (runtimeMesh)
                return;

            runtimeMesh = new Mesh();
            runtimeMesh.name = "RuntimeVolumeTerrain";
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
                        $"[TriVolumeTerrainLoader] Vertex count ({vertexCount}) exceeds 65535 but 32-bit index buffers are unsupported on this platform. " +
                        "Reduce volume resolution.",
                        this);
                }
                return;
            }

            mesh.indexFormat = IndexFormat.UInt16;
        }

        void DisableLegacyLoader()
        {
            TriContourTerrainLoader legacyLoader = GetComponent<TriContourTerrainLoader>();
            if (!legacyLoader)
                return;

            legacyLoader.applyOnAwake = false;
            legacyLoader.enabled = false;
        }

        void OnDestroy()
        {
            ClearTetraSurfaceRenderer();

            if (runtimeMesh)
                Destroy(runtimeMesh);
        }

        void RefreshTetraSurfaceRenderer()
        {
            TriVolumeTetraSurfaceRenderer tetraRenderer = GetComponent<TriVolumeTetraSurfaceRenderer>();
            bool tetraSurfaceVisible = false;
            if (!renderTetraSurfaceMesh || !terrainAsset)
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

            bool hasTetraData = terrainAsset.tetraVertices != null &&
                                terrainAsset.tetraVertices.Length >= 4 &&
                                terrainAsset.tetrahedra != null &&
                                terrainAsset.tetrahedra.Length >= 4;
            bool strictShellMatch = terrainAsset.strictMatchMarchingCubesBoundary;
            bool canUseStrictShell = strictShellMatch && runtimeMesh && runtimeMesh.vertexCount >= 3;
            if (!hasTetraData && !canUseStrictShell)
            {
                tetraRenderer.Clear();
                ApplyPrimarySurfaceRendererState(false);
                return;
            }

            if (hasTetraData)
            {
                tetraSurfaceVisible = tetraRenderer.Apply(terrainAsset.tetraVertices, terrainAsset.tetrahedra);
                if (!tetraSurfaceVisible &&
                    canUseStrictShell)
                {
                    tetraSurfaceVisible = tetraRenderer.ApplySurfaceMesh(
                        runtimeMesh.vertices,
                        runtimeMesh.triangles,
                        runtimeMesh.normals,
                        runtimeMesh.uv,
                        "StrictMCShell");
                }
            }
            else
            {
                if (canUseStrictShell)
                {
                    tetraSurfaceVisible = tetraRenderer.ApplySurfaceMesh(
                        runtimeMesh.vertices,
                        runtimeMesh.triangles,
                        runtimeMesh.normals,
                        runtimeMesh.uv,
                        "StrictMCShell");
                }
                else
                {
                    tetraSurfaceVisible = tetraRenderer.Apply(terrainAsset.tetraVertices, terrainAsset.tetrahedra);
                }
            }
            if (!tetraSurfaceVisible)
            {
                int tetraCount = terrainAsset.tetrahedra != null ? terrainAsset.tetrahedra.Length / 4 : 0;
                Debug.LogWarning(
                    $"[TriVolumeTerrainLoader] Tetra surface render apply failed. tetraCount={tetraCount}, vertexCount={(terrainAsset.tetraVertices == null ? 0 : terrainAsset.tetraVertices.Length)}, reason={tetraRenderer.LastStatusMessage}",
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
    }
}
