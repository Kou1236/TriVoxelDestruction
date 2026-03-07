using UnityEngine;
using UnityEngine.Rendering;
using TriVoxel.Runtime;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace TriVoxel.Experimental.Volume3D
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class TriVolumeTetraSurfaceRenderer : MonoBehaviour
    {
        public bool renderInPlayMode = true;
        public Material surfaceMaterial;
        public bool useParentMaterialWhenUnassigned = true;
        public bool autoCorrectInvertedWinding = true;
        public ShadowCastingMode shadowCastingMode = ShadowCastingMode.Off;
        public bool receiveShadows = false;

        [SerializeField, HideInInspector] Mesh surfaceMesh;
        [SerializeField, HideInInspector] Material fallbackMaterial;
        [SerializeField, HideInInspector] Material tetraBoundaryMaterialInstance;
        [SerializeField, HideInInspector] Material strictShellMaterialInstance;
        [SerializeField, HideInInspector] MeshFilter surfaceFilter;
        [SerializeField, HideInInspector] MeshRenderer surfaceRenderer;
        [SerializeField] int lastSurfaceVertexCount;
        [SerializeField] int lastSurfaceTriangleCount;
        [SerializeField] string lastStatusMessage;

        const string SurfaceObjectName = "TriTetraSurface";
        public string LastStatusMessage => lastStatusMessage;

        void OnEnable()
        {
            if (!EnsureSurfaceObject())
                return;

            surfaceRenderer.sharedMaterial = ResolveSurfaceMaterial();
            surfaceRenderer.shadowCastingMode = shadowCastingMode;
            surfaceRenderer.receiveShadows = receiveShadows;
        }

        public bool Apply(Vector3[] tetraVertices, int[] tetrahedra)
        {
            if (!EnsureSurfaceObject())
            {
                if (string.IsNullOrEmpty(lastStatusMessage))
                    lastStatusMessage = "Failed to create/find TriTetraSurface MeshFilter/MeshRenderer.";
                return false;
            }

            if (Application.isPlaying && !renderInPlayMode)
            {
                Clear();
                lastStatusMessage = "Skipped in play mode.";
                return false;
            }

            if (!TriTetraSurfaceExtractionService.TryBuildBoundarySurface(
                    tetraVertices,
                    tetrahedra,
                    out Vector3[] vertices,
                    out int[] triangles,
                    out Vector3[] normals,
                    out string error))
            {
                if (!string.IsNullOrEmpty(error))
                    Debug.LogWarning("[TriVolumeTetraSurfaceRenderer] " + error, this);
                Clear();
                lastStatusMessage = error;
                return false;
            }

            return ApplySurfaceMesh(vertices, triangles, normals, null, "TetraBoundary");
        }

        public bool ApplySurfaceMesh(
            Vector3[] vertices,
            int[] triangles,
            Vector3[] normals,
            Vector2[] uv = null,
            string sourceTag = "Surface")
        {
            if (!EnsureSurfaceObject())
            {
                if (string.IsNullOrEmpty(lastStatusMessage))
                    lastStatusMessage = "Failed to create/find TriTetraSurface MeshFilter/MeshRenderer.";
                return false;
            }

            if (vertices == null || triangles == null || vertices.Length < 3 || triangles.Length < 3 || triangles.Length % 3 != 0)
            {
                Clear();
                lastStatusMessage = $"{sourceTag} apply failed: invalid vertices/triangles.";
                return false;
            }

            EnsureSurfaceMesh();
            ConfigureMeshIndexFormat(surfaceMesh, vertices.Length);
            surfaceMesh.Clear();
            surfaceMesh.vertices = vertices;
            bool flippedWinding = false;
            int[] resolvedTriangles = triangles;
            if (autoCorrectInvertedWinding && ShouldFlipWinding(vertices, triangles))
            {
                resolvedTriangles = (int[])triangles.Clone();
                FlipWinding(resolvedTriangles);
                flippedWinding = true;
            }

            surfaceMesh.triangles = resolvedTriangles;
            if (normals != null && normals.Length == vertices.Length)
            {
                if (flippedWinding)
                {
                    Vector3[] flippedNormals = new Vector3[normals.Length];
                    for (int i = 0; i < normals.Length; i++)
                        flippedNormals[i] = -normals[i];
                    surfaceMesh.normals = flippedNormals;
                }
                else
                {
                    surfaceMesh.normals = normals;
                }
            }
            else
            {
                surfaceMesh.RecalculateNormals();
            }
            if (uv != null && uv.Length == vertices.Length)
            {
                surfaceMesh.uv = uv;
            }
            else
            {
                surfaceMesh.uv = TriMeshUvUtility.GenerateBoundsUv(vertices);
            }
            surfaceMesh.RecalculateBounds();
            surfaceFilter.sharedMesh = surfaceMesh;

            Material resolvedMaterial = ResolveSurfaceMaterial();
            if (!resolvedMaterial)
            {
                lastStatusMessage = $"{sourceTag} apply failed: no surface material resolved.";
                surfaceRenderer.sharedMaterial = null;
                surfaceRenderer.enabled = false;
                return false;
            }

            Material renderMaterial = ResolveRenderMaterialForSource(resolvedMaterial, sourceTag);
            if (!renderMaterial)
            {
                lastStatusMessage = $"{sourceTag} apply failed: render material resolve returned null.";
                surfaceRenderer.sharedMaterial = null;
                surfaceRenderer.enabled = false;
                return false;
            }

            surfaceRenderer.sharedMaterial = renderMaterial;
            surfaceRenderer.shadowCastingMode = shadowCastingMode;
            surfaceRenderer.receiveShadows = receiveShadows;
            surfaceRenderer.enabled = true;
            lastSurfaceVertexCount = vertices.Length;
            lastSurfaceTriangleCount = resolvedTriangles.Length / 3;
            string materialName = renderMaterial.name;
            lastStatusMessage = $"OK({sourceTag}): vertices={lastSurfaceVertexCount}, triangles={lastSurfaceTriangleCount}, flipped={(flippedWinding ? 1 : 0)}, material={materialName}";
            return true;
        }

        public void Clear()
        {
            if (surfaceFilter)
                surfaceFilter.sharedMesh = null;
            if (surfaceRenderer)
                surfaceRenderer.enabled = false;
            lastSurfaceVertexCount = 0;
            lastSurfaceTriangleCount = 0;
        }

        bool EnsureSurfaceObject()
        {
            if (surfaceFilter && surfaceRenderer)
            {
                surfaceFilter.transform.localPosition = Vector3.zero;
                surfaceFilter.transform.localRotation = Quaternion.identity;
                surfaceFilter.transform.localScale = Vector3.one;
                return true;
            }

            if (!gameObject.scene.IsValid())
            {
                lastStatusMessage = "Host GameObject is not in a valid scene (possibly prefab asset context).";
                return false;
            }

            Transform child = transform.Find(SurfaceObjectName);
            GameObject go = child ? child.gameObject : null;
            if (!go)
            {
                go = new GameObject(SurfaceObjectName);
                go.transform.SetParent(transform, false);
            }

            if (!TryEnsureRenderComponents(go, out surfaceFilter, out surfaceRenderer))
            {
                if (go)
                {
                    if (Application.isPlaying)
                        Destroy(go);
                    else
                        DestroyImmediate(go);
                }

                GameObject retry = new GameObject(SurfaceObjectName);
                retry.transform.SetParent(transform, false);
                if (!TryEnsureRenderComponents(retry, out surfaceFilter, out surfaceRenderer))
                {
                    lastStatusMessage = "Failed to create/find TriTetraSurface MeshFilter/MeshRenderer.";
                    return false;
                }
            }

            surfaceFilter.transform.localPosition = Vector3.zero;
            surfaceFilter.transform.localRotation = Quaternion.identity;
            surfaceFilter.transform.localScale = Vector3.one;
            lastStatusMessage = string.Empty;
            return true;
        }

        bool TryEnsureRenderComponents(GameObject go, out MeshFilter filter, out MeshRenderer renderer)
        {
            filter = null;
            renderer = null;
            if (!go)
            {
                lastStatusMessage = "TriTetraSurface GameObject is null.";
                return false;
            }

            filter = go.GetComponent<MeshFilter>();
            if (!filter)
                filter = AddComponentSafe<MeshFilter>(go);

            renderer = go.GetComponent<MeshRenderer>();
            if (!renderer)
                renderer = AddComponentSafe<MeshRenderer>(go);

            if (!filter || !renderer)
            {
                lastStatusMessage = $"Missing components after ensure. MeshFilter={(filter ? "ok" : "null")}, MeshRenderer={(renderer ? "ok" : "null")}.";
                return false;
            }

            return true;
        }

        T AddComponentSafe<T>(GameObject go) where T : Component
        {
            if (!go)
                return null;

            try
            {
    #if UNITY_EDITOR
                if (!Application.isPlaying)
                    return Undo.AddComponent<T>(go);
    #endif
                return go.AddComponent<T>();
            }
            catch (System.Exception ex)
            {
                lastStatusMessage = $"AddComponent<{typeof(T).Name}> failed: {ex.Message}";
                Debug.LogWarning($"[TriVolumeTetraSurfaceRenderer] {lastStatusMessage}", this);
                return go.GetComponent<T>();
            }
        }

        void EnsureSurfaceMesh()
        {
            if (surfaceMesh)
                return;

            surfaceMesh = new Mesh();
            surfaceMesh.name = "TriTetraSurfaceMesh";
        }

        Material ResolveSurfaceMaterial()
        {
            if (surfaceMaterial)
                return surfaceMaterial;

            if (!useParentMaterialWhenUnassigned)
                return null;

            MeshRenderer parentRenderer = GetComponent<MeshRenderer>();
            if (parentRenderer && parentRenderer.sharedMaterial)
                return parentRenderer.sharedMaterial;

            return GetFallbackMaterial();
        }

        Material ResolveRenderMaterialForSource(Material baseMaterial, string sourceTag)
        {
            if (!baseMaterial)
                return null;

            if (string.Equals(sourceTag, "TetraBoundary", System.StringComparison.Ordinal))
            {
                if (!tetraBoundaryMaterialInstance || tetraBoundaryMaterialInstance.shader != baseMaterial.shader)
                {
                    if (tetraBoundaryMaterialInstance)
                    {
                        if (Application.isPlaying)
                            Destroy(tetraBoundaryMaterialInstance);
                        else
                            DestroyImmediate(tetraBoundaryMaterialInstance);
                    }

                    tetraBoundaryMaterialInstance = new Material(baseMaterial);
                    tetraBoundaryMaterialInstance.name = $"{baseMaterial.name}_TetraBoundaryRuntime";
                    tetraBoundaryMaterialInstance.hideFlags = HideFlags.DontSave;
                }
                else
                {
                    tetraBoundaryMaterialInstance.CopyPropertiesFromMaterial(baseMaterial);
                }

                if (tetraBoundaryMaterialInstance.HasProperty("_Cull"))
                    tetraBoundaryMaterialInstance.SetFloat("_Cull", (float)CullMode.Off);
                if (tetraBoundaryMaterialInstance.HasProperty("_AlphaClip"))
                    tetraBoundaryMaterialInstance.SetFloat("_AlphaClip", 0f);
                if (tetraBoundaryMaterialInstance.HasProperty("_Cutoff"))
                    tetraBoundaryMaterialInstance.SetFloat("_Cutoff", 0f);

                return tetraBoundaryMaterialInstance;
            }

            if (!string.Equals(sourceTag, "StrictMCShell", System.StringComparison.Ordinal))
                return baseMaterial;

            if (!strictShellMaterialInstance || strictShellMaterialInstance.shader != baseMaterial.shader)
            {
                if (strictShellMaterialInstance)
                {
                    if (Application.isPlaying)
                        Destroy(strictShellMaterialInstance);
                    else
                        DestroyImmediate(strictShellMaterialInstance);
                }

                strictShellMaterialInstance = new Material(baseMaterial);
                strictShellMaterialInstance.name = $"{baseMaterial.name}_StrictShellRuntime";
                strictShellMaterialInstance.hideFlags = HideFlags.DontSave;
            }
            else
            {
                strictShellMaterialInstance.CopyPropertiesFromMaterial(baseMaterial);
            }

            if (strictShellMaterialInstance.HasProperty("_Cull"))
                strictShellMaterialInstance.SetFloat("_Cull", (float)CullMode.Off);
            if (strictShellMaterialInstance.HasProperty("_AlphaClip"))
                strictShellMaterialInstance.SetFloat("_AlphaClip", 0f);
            if (strictShellMaterialInstance.HasProperty("_Cutoff"))
                strictShellMaterialInstance.SetFloat("_Cutoff", 0f);

            return strictShellMaterialInstance;
        }

        Material GetFallbackMaterial()
        {
            if (fallbackMaterial)
                return fallbackMaterial;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                shader = Shader.Find("Standard");
            if (!shader)
                return null;

            fallbackMaterial = new Material(shader);
            fallbackMaterial.name = "TriTetraSurfaceFallback";
            fallbackMaterial.hideFlags = HideFlags.DontSave;
            if (fallbackMaterial.HasProperty("_Cull"))
                fallbackMaterial.SetFloat("_Cull", (float)CullMode.Off);
            if (fallbackMaterial.HasProperty("_BaseColor"))
                fallbackMaterial.SetColor("_BaseColor", new Color(0.88f, 0.88f, 0.88f, 1f));
            else if (fallbackMaterial.HasProperty("_Color"))
                fallbackMaterial.SetColor("_Color", new Color(0.88f, 0.88f, 0.88f, 1f));
            return fallbackMaterial;
        }

        static bool ShouldFlipWinding(Vector3[] vertices, int[] triangles)
        {
            if (vertices == null || triangles == null || vertices.Length < 3 || triangles.Length < 3)
                return false;

            Vector3 center = Vector3.zero;
            for (int i = 0; i < vertices.Length; i++)
                center += vertices[i];
            center /= vertices.Length;

            double orientationScore = 0.0;
            int triCount = triangles.Length / 3;
            int step = triCount > 4096 ? triCount / 4096 : 1;
            for (int tri = 0; tri < triCount; tri += step)
            {
                int baseIndex = tri * 3;
                int ia = triangles[baseIndex];
                int ib = triangles[baseIndex + 1];
                int ic = triangles[baseIndex + 2];
                if ((uint)ia >= vertices.Length || (uint)ib >= vertices.Length || (uint)ic >= vertices.Length)
                    continue;

                Vector3 a = vertices[ia];
                Vector3 b = vertices[ib];
                Vector3 c = vertices[ic];
                Vector3 faceNormal = Vector3.Cross(b - a, c - a);
                Vector3 faceCenter = (a + b + c) * (1f / 3f);
                orientationScore += Vector3.Dot(faceNormal, faceCenter - center);
            }

            return orientationScore < 0.0;
        }

        static void FlipWinding(int[] triangles)
        {
            if (triangles == null)
                return;

            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                int tmp = triangles[i + 1];
                triangles[i + 1] = triangles[i + 2];
                triangles[i + 2] = tmp;
            }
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
                        $"[TriVolumeTetraSurfaceRenderer] Vertex count ({vertexCount}) exceeds 65535 but 32-bit index buffers are unsupported on this platform.",
                        this);
                }
                return;
            }

            mesh.indexFormat = IndexFormat.UInt16;
        }

        void OnDestroy()
        {
            if (!surfaceMesh)
            {
                if (fallbackMaterial)
                {
                    if (Application.isPlaying)
                        Destroy(fallbackMaterial);
                    else
                        DestroyImmediate(fallbackMaterial);
                    fallbackMaterial = null;
                }
                if (tetraBoundaryMaterialInstance)
                {
                    if (Application.isPlaying)
                        Destroy(tetraBoundaryMaterialInstance);
                    else
                        DestroyImmediate(tetraBoundaryMaterialInstance);
                    tetraBoundaryMaterialInstance = null;
                }
                if (strictShellMaterialInstance)
                {
                    if (Application.isPlaying)
                        Destroy(strictShellMaterialInstance);
                    else
                        DestroyImmediate(strictShellMaterialInstance);
                    strictShellMaterialInstance = null;
                }
                return;
            }

            if (Application.isPlaying)
                Destroy(surfaceMesh);
            else
                DestroyImmediate(surfaceMesh);
            surfaceMesh = null;

            if (fallbackMaterial)
            {
                if (Application.isPlaying)
                    Destroy(fallbackMaterial);
                else
                    DestroyImmediate(fallbackMaterial);
                fallbackMaterial = null;
            }
            if (tetraBoundaryMaterialInstance)
            {
                if (Application.isPlaying)
                    Destroy(tetraBoundaryMaterialInstance);
                else
                    DestroyImmediate(tetraBoundaryMaterialInstance);
                tetraBoundaryMaterialInstance = null;
            }
            if (strictShellMaterialInstance)
            {
                if (Application.isPlaying)
                    Destroy(strictShellMaterialInstance);
                else
                    DestroyImmediate(strictShellMaterialInstance);
                strictShellMaterialInstance = null;
            }
        }
    }
}
