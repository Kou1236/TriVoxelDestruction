using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    [System.Serializable]
    public struct TriMaterialBrushPaletteEntry
    {
        [Min(0)] public int materialId;
        public Color color;
    }

    public enum TriMaterialBrushToolMode
    {
        Circle = 0,
        Box = 1,
        Lasso = 2,
        FloodFill = 3
    }

    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshCollider))]
    public partial class TriContourTerrainAuthoring : MonoBehaviour
    {
        static readonly List<int> s_BrushTriangleBuffer = new List<int>(256);
        static readonly TriMaterialBrushPaletteEntry[] s_DefaultBrushPalette =
        {
            new TriMaterialBrushPaletteEntry { materialId = 0, color = new Color(0.55f, 0.55f, 0.55f, 1f) },
            new TriMaterialBrushPaletteEntry { materialId = 1, color = new Color(0.24f, 0.70f, 0.31f, 1f) },
            new TriMaterialBrushPaletteEntry { materialId = 2, color = new Color(0.58f, 0.38f, 0.22f, 1f) },
            new TriMaterialBrushPaletteEntry { materialId = 3, color = new Color(0.85f, 0.67f, 0.27f, 1f) }
        };

        [Header("Contour")]
        public bool closedContour = true;
        public bool useSpline = false;
        [Range(1, 64)] public int samplesPerSegment = 8;
        [Range(1, 12)] public int linearSubdivisionsPerSegment = 2;
        [Min(0f)] public float boundarySnapStep = 0f;

        [Header("Triangulation")]
        public bool useDelaunayFill = true;
        [Min(0f)] public float interiorPointSpacing = 0f;
        [Range(0, 20000)] public int maxInteriorPoints = 1200;

        public bool clockwiseWinding = true;
        public float meshZ = 0f;
        public List<Vector2> controlPoints = new List<Vector2>();

        [Header("Silhouette Import")]
        public Texture2D silhouetteSource;
        [Range(0f, 1f)] public float silhouetteAlphaThreshold = 0.1f;
        [Min(1f)] public float silhouettePixelsPerUnit = 32f;
        [Min(0f)] public float silhouetteSimplifyDistance = 2f;
        [Min(0f)] public float silhouetteMaxSegmentLength = 16f;
        public bool silhouettePickLargestContour = true;
        public bool silhouetteCenterOnImport = true;
        public Vector2 silhouetteOffset = Vector2.zero;
        public bool silhouetteAutoSyncToMaterial = true;

        [Header("Output")]
        public bool applyToMeshCollider = true;
        public bool disableTriGridGenerator = true;
        public bool rebuildOnValidate = true;
        public TriContourTerrainAsset exportAsset;

        [Header("Material Brush")]
        public bool enableMaterialBrush = false;
        [Min(0)] public int brushMaterialId = 0;
        public TriMaterialBrushToolMode materialBrushToolMode = TriMaterialBrushToolMode.Circle;
        [Min(0.01f)] public float materialBrushRadius = 0.75f;
        [Min(2f)] public float regionBrushMinDragPixels = 6f;
        public bool floodFillMatchSeedMaterial = true;
        public bool preserveMaterialIdsOnRebuild = true;
        public bool showMaterialOverlayInScene = true;
        [Range(0f, 1f)] public float materialOverlayAlpha = 0.28f;
        public float materialBrushPreviewDepthOffset = -0.01f;
        public bool materialBrushShowIdLabels = false;

        [SerializeField, HideInInspector] private Mesh generatedMesh;
        [SerializeField, HideInInspector] private int[] triangleMaterialIds = new int[0];
        private List<int>[] cachedTriangleAdjacency;
        private int cachedAdjacencyTriangleCount = -1;
        private int cachedAdjacencyIndexCount = -1;
        private int[] floodVisitMarks;
        private int floodVisitToken = 1;
        private readonly Queue<int> floodQueue = new Queue<int>(256);

        public int TriangleMaterialCount => triangleMaterialIds != null ? triangleMaterialIds.Length : 0;

        void Reset()
        {
            if (controlPoints == null)
                controlPoints = new List<Vector2>();
            controlPoints.Clear();

            controlPoints.Add(new Vector2(-8f, -3f));
            controlPoints.Add(new Vector2(8f, -3f));
            controlPoints.Add(new Vector2(8f, 0f));
            controlPoints.Add(new Vector2(6f, 1.8f));
            controlPoints.Add(new Vector2(3f, 4f));
            controlPoints.Add(new Vector2(0f, 6f));
            controlPoints.Add(new Vector2(-3f, 4f));
            controlPoints.Add(new Vector2(-6f, 1.8f));
            controlPoints.Add(new Vector2(-8f, 0f));

            RebuildMesh();
        }

        void OnEnable()
        {
            if (!UnityEngine.Application.isPlaying && generatedMesh != null)
                generatedMesh.hideFlags = HideFlags.DontSave;

            ApplySilhouetteTextureToMaterial();
        }

        void OnValidate()
        {
            ApplySilhouetteTextureToMaterial();

            if (!rebuildOnValidate)
                return;
            if (controlPoints == null || controlPoints.Count < 3)
                return;

            RebuildMesh();
        }

        public bool RebuildMesh()
        {
            CaptureExistingMaterialState(out Vector3[] oldVertices, out int[] oldTriangles, out int[] oldMaterialIds);

            Vector3[] vertices;
            int[] triangles;
            Vector2[] uv;
            string error;
            if (!TryBuildCurrentMeshData(out vertices, out triangles, out uv, out error))
            {
                if (!string.IsNullOrEmpty(error))
                    Debug.LogWarning("[TriContourTerrainAuthoring] " + error, this);
                return false;
            }

            MeshFilter mf = GetComponent<MeshFilter>();
            if (!mf)
                return false;

            if (disableTriGridGenerator)
            {
                TriGridGenerator generator = GetComponent<TriGridGenerator>();
                if (generator)
                    generator.enabled = false;
            }

            EnsureGeneratedMesh();
            SyncTriangleMaterialIdsAfterRebuild(oldVertices, oldTriangles, oldMaterialIds, vertices, triangles);

            generatedMesh.Clear();
            generatedMesh.vertices = vertices;
            generatedMesh.triangles = triangles;
            generatedMesh.uv = uv;
            generatedMesh.RecalculateBounds();
            generatedMesh.RecalculateNormals();
            mf.sharedMesh = generatedMesh;
            ApplySilhouetteTextureToMaterial();
            PushTriangleMaterialIdsToMeshContext();
            InvalidateAdjacencyCache();

            if (applyToMeshCollider)
            {
                MeshCollider col = GetComponent<MeshCollider>();
                TriMeshColliderUtil.RebindSharedMesh(col, generatedMesh);
            }

            return true;
        }

        public bool ExportToAsset()
        {
            if (!exportAsset)
            {
                Debug.LogWarning("[TriContourTerrainAuthoring] Export failed: exportAsset is null.", this);
                return false;
            }

            Vector3[] vertices;
            int[] triangles;
            Vector2[] uv;
            string error;
            if (!TryBuildCurrentMeshData(out vertices, out triangles, out uv, out error))
            {
                if (!string.IsNullOrEmpty(error))
                    Debug.LogWarning("[TriContourTerrainAuthoring] " + error, this);
                return false;
            }

            exportAsset.vertices = vertices;
            exportAsset.triangles = triangles;
            exportAsset.uv = uv;
            exportAsset.silhouetteTexture = silhouetteSource;

            SyncTriangleMaterialIdsAfterRebuild(null, null, null, vertices, triangles);
            exportAsset.triangleMaterialIds = CopyTriangleMaterialIdsForExport(triangles.Length / 3);

            exportAsset.controlPoints = controlPoints.ToArray();
            exportAsset.clockwiseWinding = clockwiseWinding;

    #if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(exportAsset);
            UnityEditor.AssetDatabase.SaveAssets();
    #endif
            return true;
        }

        void EnsureGeneratedMesh()
        {
            if (generatedMesh)
                return;

            generatedMesh = new Mesh();
            generatedMesh.name = "TriContourTerrainMesh";
            if (!UnityEngine.Application.isPlaying)
                generatedMesh.hideFlags = HideFlags.DontSave;
        }

        void OnDisable()
        {
            if (UnityEngine.Application.isPlaying)
                return;

            if (generatedMesh)
                DestroyImmediate(generatedMesh);
            generatedMesh = null;
            InvalidateAdjacencyCache();
        }

        public bool TryGetCurrentMeshData(out Vector3[] vertices, out int[] triangles)
        {
            vertices = null;
            triangles = null;

            Mesh mesh = generatedMesh;
            if (!mesh)
            {
                MeshFilter mf = GetComponent<MeshFilter>();
                if (mf)
                    mesh = mf.sharedMesh;
            }

            if (!mesh)
                return false;

            vertices = mesh.vertices;
            triangles = mesh.triangles;
            return vertices != null && triangles != null && triangles.Length >= 3 && triangles.Length % 3 == 0;
        }

        public int GetTriangleMaterialId(int triangleId)
        {
            if (triangleMaterialIds == null || triangleId < 0 || triangleId >= triangleMaterialIds.Length)
                return 0;

            return Mathf.Max(0, triangleMaterialIds[triangleId]);
        }

        public Color ResolveMaterialColor(int materialId)
        {
            int safeId = Mathf.Max(0, materialId);
            List<TriMaterialBrushPaletteEntry> palette = exportAsset != null ? exportAsset.materialBrushPalette : null;
            if (palette != null && palette.Count > 0)
            {
                for (int i = 0; i < palette.Count; i++)
                {
                    if (palette[i].materialId == safeId)
                        return palette[i].color;
                }
            }

            for (int i = 0; i < s_DefaultBrushPalette.Length; i++)
            {
                if (s_DefaultBrushPalette[i].materialId == safeId)
                    return s_DefaultBrushPalette[i].color;
            }

            float hue = Mathf.Repeat(safeId * 0.173f, 1f);
            return Color.HSVToRGB(hue, 0.78f, 0.95f);
        }

        public Color ResolveCurrentBrushPreviewColor()
        {
            Color bound = ResolveMaterialColor(brushMaterialId);
            bound.a = 0.95f;
            return bound;
        }

        public bool TryPickNearestTriangleMaterialAtWorld(Vector3 worldPoint, out int materialId, out int triangleId)
        {
            materialId = 0;
            triangleId = -1;
            int hitCount = CollectTrianglesInBrushWorld(worldPoint, 0f, s_BrushTriangleBuffer, true);
            if (hitCount <= 0 || s_BrushTriangleBuffer.Count <= 0)
                return false;

            triangleId = s_BrushTriangleBuffer[0];
            if (triangleId < 0 || triangleId >= triangleMaterialIds.Length)
                return false;

            materialId = Mathf.Max(0, triangleMaterialIds[triangleId]);
            return true;
        }

        public bool NormalizeLocalTriangleMaterialLengthToMesh()
        {
            if (!TryGetCurrentMeshData(out _, out int[] triangles))
                return false;

            int triCount = triangles.Length / 3;
            int before = triangleMaterialIds != null ? triangleMaterialIds.Length : 0;
            EnsureTriangleMaterialArrayLength(triCount, 0);
            PushTriangleMaterialIdsToMeshContext();
            return before != triangleMaterialIds.Length;
        }

        public bool HasDuplicatePaletteIdsOnExportAsset(out int duplicateCount)
        {
            duplicateCount = 0;
            if (exportAsset == null || exportAsset.materialBrushPalette == null || exportAsset.materialBrushPalette.Count == 0)
                return false;

            HashSet<int> seen = new HashSet<int>();
            for (int i = 0; i < exportAsset.materialBrushPalette.Count; i++)
            {
                int id = Mathf.Max(0, exportAsset.materialBrushPalette[i].materialId);
                if (!seen.Add(id))
                    duplicateCount++;
            }

            return duplicateCount > 0;
        }

        public int RemoveDuplicatePaletteEntriesOnExportAsset()
        {
            if (exportAsset == null || exportAsset.materialBrushPalette == null || exportAsset.materialBrushPalette.Count == 0)
                return 0;

            int removed = 0;
            HashSet<int> seen = new HashSet<int>();
            for (int i = exportAsset.materialBrushPalette.Count - 1; i >= 0; i--)
            {
                TriMaterialBrushPaletteEntry e = exportAsset.materialBrushPalette[i];
                int id = Mathf.Max(0, e.materialId);
                if (seen.Contains(id))
                {
                    exportAsset.materialBrushPalette.RemoveAt(i);
                    removed++;
                    continue;
                }

                seen.Add(id);
            }

            return removed;
        }

        public int AutoFillMissingPaletteIdsOnExportAsset()
        {
            if (exportAsset == null)
                return 0;

            if (exportAsset.materialBrushPalette == null)
                exportAsset.materialBrushPalette = new List<TriMaterialBrushPaletteEntry>();

            int maxId = Mathf.Max(GetMaxUsedMaterialId(), GetMaxPaletteId(exportAsset.materialBrushPalette));
            if (maxId < 0)
                return 0;

            HashSet<int> existing = new HashSet<int>();
            for (int i = 0; i < exportAsset.materialBrushPalette.Count; i++)
                existing.Add(Mathf.Max(0, exportAsset.materialBrushPalette[i].materialId));

            int added = 0;
            for (int id = 0; id <= maxId; id++)
            {
                if (existing.Contains(id))
                    continue;

                exportAsset.materialBrushPalette.Add(new TriMaterialBrushPaletteEntry
                {
                    materialId = id,
                    color = GenerateFallbackMaterialColor(id)
                });
                added++;
            }

            exportAsset.materialBrushPalette.Sort((a, b) => a.materialId.CompareTo(b.materialId));
            return added;
        }

        public bool ValidateExportConsistency(out string message)
        {
            message = null;

            if (!TryGetCurrentMeshData(out _, out int[] meshTriangles))
            {
                message = "Current mesh data is missing. Please rebuild mesh first.";
                return false;
            }

            int meshTriCount = meshTriangles.Length / 3;
            int localCount = triangleMaterialIds != null ? triangleMaterialIds.Length : 0;
            if (localCount != meshTriCount)
            {
                message = $"Local triangleMaterialIds length mismatch: local={localCount}, meshTriangles={meshTriCount}. Click 'Normalize Local Material IDs' first.";
                return false;
            }

            if (exportAsset == null)
            {
                message = "exportAsset is null.";
                return false;
            }

            if (HasDuplicatePaletteIdsOnExportAsset(out int duplicateCount))
            {
                message = $"exportAsset.materialBrushPalette has duplicate materialId entries ({duplicateCount}). Click 'Fix Palette Duplicates' first.";
                return false;
            }

            return true;
        }

        public int CollectTrianglesInBrushWorld(
            Vector3 worldPoint,
            float radius,
            List<int> results,
            bool includeNearestWhenEmpty)
        {
            if (results == null)
                return 0;

            results.Clear();
            if (!TryGetCurrentMeshData(out Vector3[] vertices, out int[] triangles))
                return 0;

            int triCount = triangles.Length / 3;
            EnsureTriangleMaterialArrayLength(triCount, 0);

            Vector3 localPoint3 = transform.InverseTransformPoint(worldPoint);
            Vector2 localPoint = new Vector2(localPoint3.x, localPoint3.y);
            float safeRadius = Mathf.Max(0f, radius);
            float radiusSq = safeRadius * safeRadius;
            int nearestTri = -1;
            float nearestDistSq = float.MaxValue;

            for (int triId = 0; triId < triCount; triId++)
            {
                int baseIdx = triId * 3;
                int i0 = triangles[baseIdx];
                int i1 = triangles[baseIdx + 1];
                int i2 = triangles[baseIdx + 2];
                if (i0 < 0 || i1 < 0 || i2 < 0 || i0 >= vertices.Length || i1 >= vertices.Length || i2 >= vertices.Length)
                    continue;

                Vector3 center3 = (vertices[i0] + vertices[i1] + vertices[i2]) / 3f;
                Vector2 center = new Vector2(center3.x, center3.y);
                float distSq = (center - localPoint).sqrMagnitude;
                if (distSq < nearestDistSq)
                {
                    nearestDistSq = distSq;
                    nearestTri = triId;
                }

                if (safeRadius > 0f && distSq <= radiusSq)
                    results.Add(triId);
            }

            if (results.Count == 0 && includeNearestWhenEmpty && nearestTri >= 0)
                results.Add(nearestTri);

            return results.Count;
        }

        public int PaintMaterialAtWorld(Vector3 worldPoint, float radius, int materialId, bool includeNearestWhenEmpty = true)
        {
            int safeMaterialId = Mathf.Max(0, materialId);
            int hitCount = CollectTrianglesInBrushWorld(worldPoint, radius, s_BrushTriangleBuffer, includeNearestWhenEmpty);
            if (hitCount <= 0)
                return 0;

            int changedCount = 0;
            for (int i = 0; i < s_BrushTriangleBuffer.Count; i++)
            {
                int triId = s_BrushTriangleBuffer[i];
                if (triId < 0 || triId >= triangleMaterialIds.Length)
                    continue;
                if (triangleMaterialIds[triId] == safeMaterialId)
                    continue;

                triangleMaterialIds[triId] = safeMaterialId;
                changedCount++;
            }

            if (changedCount > 0)
                PushTriangleMaterialIdsToMeshContext();

            return changedCount;
        }

        public int PaintMaterialByTriangleIds(IList<int> triangleIds, int materialId)
        {
            if (triangleIds == null || triangleIds.Count == 0)
                return 0;
            if (!TryGetCurrentMeshData(out _, out int[] triangles))
                return 0;

            int triCount = triangles.Length / 3;
            EnsureTriangleMaterialArrayLength(triCount, 0);
            int safeMaterialId = Mathf.Max(0, materialId);
            int changedCount = 0;

            for (int i = 0; i < triangleIds.Count; i++)
            {
                int triId = triangleIds[i];
                if (triId < 0 || triId >= triangleMaterialIds.Length)
                    continue;
                if (triangleMaterialIds[triId] == safeMaterialId)
                    continue;

                triangleMaterialIds[triId] = safeMaterialId;
                changedCount++;
            }

            if (changedCount > 0)
                PushTriangleMaterialIdsToMeshContext();

            return changedCount;
        }

        public int FloodFillMaterialFromTriangle(int seedTriangleId, int materialId, bool matchSeedMaterial = true)
        {
            if (!TryGetCurrentMeshData(out _, out int[] triangles))
                return 0;

            int triCount = triangles.Length / 3;
            EnsureTriangleMaterialArrayLength(triCount, 0);
            if (seedTriangleId < 0 || seedTriangleId >= triCount)
                return 0;

            int safeMaterialId = Mathf.Max(0, materialId);
            int seedMaterialId = triangleMaterialIds[seedTriangleId];
            if (matchSeedMaterial && seedMaterialId == safeMaterialId)
                return 0;

            List<int>[] neighbors = GetOrBuildTriangleAdjacency(triangles, triCount);
            if (neighbors == null || neighbors.Length != triCount)
                return 0;

            int changedCount = 0;
            EnsureFloodVisitMarks(triCount);
            int visitToken = NextFloodVisitToken();
            floodQueue.Clear();
            floodQueue.Enqueue(seedTriangleId);
            floodVisitMarks[seedTriangleId] = visitToken;

            while (floodQueue.Count > 0)
            {
                int triId = floodQueue.Dequeue();
                if (!matchSeedMaterial || triangleMaterialIds[triId] == seedMaterialId)
                {
                    if (triangleMaterialIds[triId] != safeMaterialId)
                    {
                        triangleMaterialIds[triId] = safeMaterialId;
                        changedCount++;
                    }

                    List<int> nei = neighbors[triId];
                    for (int i = 0; i < nei.Count; i++)
                    {
                        int n = nei[i];
                        if (n < 0 || n >= triCount || floodVisitMarks[n] == visitToken)
                            continue;
                        if (matchSeedMaterial && triangleMaterialIds[n] != seedMaterialId)
                            continue;

                        floodVisitMarks[n] = visitToken;
                        floodQueue.Enqueue(n);
                    }
                }
            }

            if (changedCount > 0)
                PushTriangleMaterialIdsToMeshContext();

            return changedCount;
        }

        void CaptureExistingMaterialState(out Vector3[] oldVertices, out int[] oldTriangles, out int[] oldMaterialIds)
        {
            oldVertices = null;
            oldTriangles = null;
            oldMaterialIds = null;

            if (preserveMaterialIdsOnRebuild && TryGetCurrentMeshData(out Vector3[] verts, out int[] tris))
            {
                oldVertices = verts;
                oldTriangles = tris;
            }

            if (triangleMaterialIds != null && triangleMaterialIds.Length > 0)
            {
                oldMaterialIds = new int[triangleMaterialIds.Length];
                for (int i = 0; i < triangleMaterialIds.Length; i++)
                    oldMaterialIds[i] = Mathf.Max(0, triangleMaterialIds[i]);
            }
        }

        void SyncTriangleMaterialIdsAfterRebuild(
            Vector3[] oldVertices,
            int[] oldTriangles,
            int[] oldMaterialIds,
            Vector3[] newVertices,
            int[] newTriangles)
        {
            int newTriCount = newTriangles != null ? newTriangles.Length / 3 : 0;
            if (newTriCount <= 0)
            {
                triangleMaterialIds = new int[0];
                return;
            }

            if (!preserveMaterialIdsOnRebuild || oldVertices == null || oldTriangles == null || oldMaterialIds == null)
            {
                EnsureTriangleMaterialArrayLength(newTriCount, 0);
                return;
            }

            int oldTriCount = oldTriangles.Length / 3;
            if (oldTriCount <= 0 || oldMaterialIds.Length != oldTriCount)
            {
                EnsureTriangleMaterialArrayLength(newTriCount, 0);
                return;
            }

            Vector2[] oldCenters = new Vector2[oldTriCount];
            for (int i = 0; i < oldTriCount; i++)
                oldCenters[i] = GetTriangleCenter2D(oldVertices, oldTriangles, i);

            int[] remapped = new int[newTriCount];
            for (int triId = 0; triId < newTriCount; triId++)
            {
                Vector2 center = GetTriangleCenter2D(newVertices, newTriangles, triId);
                int nearest = FindNearestCenterIndex(oldCenters, center);
                remapped[triId] = nearest >= 0 ? Mathf.Max(0, oldMaterialIds[nearest]) : 0;
            }

            triangleMaterialIds = remapped;
        }

        void EnsureTriangleMaterialArrayLength(int triCount, int defaultMaterialId)
        {
            int safeCount = Mathf.Max(0, triCount);
            int safeDefault = Mathf.Max(0, defaultMaterialId);
            if (triangleMaterialIds != null && triangleMaterialIds.Length == safeCount)
                return;

            int[] resized = new int[safeCount];
            int copyCount = Mathf.Min(triangleMaterialIds != null ? triangleMaterialIds.Length : 0, safeCount);
            for (int i = 0; i < copyCount; i++)
                resized[i] = Mathf.Max(0, triangleMaterialIds[i]);
            for (int i = copyCount; i < safeCount; i++)
                resized[i] = safeDefault;

            triangleMaterialIds = resized;
        }

        int[] CopyTriangleMaterialIdsForExport(int triCount)
        {
            int safeCount = Mathf.Max(0, triCount);
            EnsureTriangleMaterialArrayLength(safeCount, 0);

            int[] copy = new int[safeCount];
            for (int i = 0; i < safeCount; i++)
                copy[i] = Mathf.Max(0, triangleMaterialIds[i]);

            return copy;
        }

        void PushTriangleMaterialIdsToMeshContext()
        {
            TriVoxelMeshContext context = GetComponent<TriVoxelMeshContext>();
            if (context)
                context.SetTriangleMaterialIds(triangleMaterialIds);
        }

        static Vector2 GetTriangleCenter2D(Vector3[] vertices, int[] triangles, int triangleId)
        {
            int baseIdx = triangleId * 3;
            if (vertices == null || triangles == null || baseIdx + 2 >= triangles.Length)
                return Vector2.zero;

            int i0 = triangles[baseIdx];
            int i1 = triangles[baseIdx + 1];
            int i2 = triangles[baseIdx + 2];
            if (i0 < 0 || i1 < 0 || i2 < 0 || i0 >= vertices.Length || i1 >= vertices.Length || i2 >= vertices.Length)
                return Vector2.zero;

            Vector3 center = (vertices[i0] + vertices[i1] + vertices[i2]) / 3f;
            return new Vector2(center.x, center.y);
        }

        static int FindNearestCenterIndex(Vector2[] centers, Vector2 point)
        {
            if (centers == null || centers.Length == 0)
                return -1;

            int nearest = -1;
            float nearestDistSq = float.MaxValue;
            for (int i = 0; i < centers.Length; i++)
            {
                float distSq = (centers[i] - point).sqrMagnitude;
                if (distSq >= nearestDistSq)
                    continue;

                nearestDistSq = distSq;
                nearest = i;
            }

            return nearest;
        }

        static int GetMaxPaletteId(List<TriMaterialBrushPaletteEntry> palette)
        {
            if (palette == null || palette.Count == 0)
                return -1;

            int maxId = -1;
            for (int i = 0; i < palette.Count; i++)
                maxId = Mathf.Max(maxId, Mathf.Max(0, palette[i].materialId));

            return maxId;
        }

        int GetMaxUsedMaterialId()
        {
            int maxId = Mathf.Max(0, brushMaterialId);
            if (triangleMaterialIds != null)
            {
                for (int i = 0; i < triangleMaterialIds.Length; i++)
                    maxId = Mathf.Max(maxId, Mathf.Max(0, triangleMaterialIds[i]));
            }

            return maxId;
        }

        static Color GenerateFallbackMaterialColor(int materialId)
        {
            int safeId = Mathf.Max(0, materialId);
            for (int i = 0; i < s_DefaultBrushPalette.Length; i++)
            {
                if (s_DefaultBrushPalette[i].materialId == safeId)
                    return s_DefaultBrushPalette[i].color;
            }

            float hue = Mathf.Repeat(safeId * 0.173f, 1f);
            return Color.HSVToRGB(hue, 0.78f, 0.95f);
        }

        void InvalidateAdjacencyCache()
        {
            cachedTriangleAdjacency = null;
            cachedAdjacencyTriangleCount = -1;
            cachedAdjacencyIndexCount = -1;
            floodVisitMarks = null;
            floodVisitToken = 1;
            floodQueue.Clear();
        }

        List<int>[] GetOrBuildTriangleAdjacency(int[] triangles, int triCount)
        {
            if (triangles == null || triCount <= 0)
                return null;

            if (cachedTriangleAdjacency != null &&
                cachedAdjacencyTriangleCount == triCount &&
                cachedAdjacencyIndexCount == triangles.Length)
            {
                return cachedTriangleAdjacency;
            }

            cachedTriangleAdjacency = BuildTriangleAdjacency(triangles, triCount);
            cachedAdjacencyTriangleCount = triCount;
            cachedAdjacencyIndexCount = triangles.Length;
            return cachedTriangleAdjacency;
        }

        void EnsureFloodVisitMarks(int triCount)
        {
            if (floodVisitMarks == null || floodVisitMarks.Length != triCount)
            {
                floodVisitMarks = new int[triCount];
                floodVisitToken = 1;
            }
        }

        int NextFloodVisitToken()
        {
            if (floodVisitMarks == null || floodVisitMarks.Length == 0)
                return 1;

            if (floodVisitToken == int.MaxValue)
            {
                System.Array.Clear(floodVisitMarks, 0, floodVisitMarks.Length);
                floodVisitToken = 1;
            }
            else
            {
                floodVisitToken++;
            }

            return floodVisitToken;
        }

        static List<int>[] BuildTriangleAdjacency(int[] triangles, int triCount)
        {
            if (triangles == null || triCount <= 0)
                return null;

            List<int>[] neighbors = new List<int>[triCount];
            for (int i = 0; i < triCount; i++)
                neighbors[i] = new List<int>(3);

            Dictionary<long, int> edgeOwner = new Dictionary<long, int>(triCount * 3);
            for (int triId = 0; triId < triCount; triId++)
            {
                int baseIdx = triId * 3;
                if (baseIdx + 2 >= triangles.Length)
                    continue;

                int a = triangles[baseIdx];
                int b = triangles[baseIdx + 1];
                int c = triangles[baseIdx + 2];

                ConnectEdge(edgeOwner, neighbors, triId, a, b);
                ConnectEdge(edgeOwner, neighbors, triId, b, c);
                ConnectEdge(edgeOwner, neighbors, triId, c, a);
            }

            return neighbors;
        }

        static void ConnectEdge(Dictionary<long, int> edgeOwner, List<int>[] neighbors, int triId, int v0, int v1)
        {
            long key = MakeEdgeKey(v0, v1);
            if (edgeOwner.TryGetValue(key, out int otherTri))
            {
                if (otherTri != triId)
                {
                    if (!neighbors[triId].Contains(otherTri))
                        neighbors[triId].Add(otherTri);
                    if (!neighbors[otherTri].Contains(triId))
                        neighbors[otherTri].Add(triId);
                }
                return;
            }

            edgeOwner[key] = triId;
        }

        static long MakeEdgeKey(int v0, int v1)
        {
            uint a = (uint)Mathf.Min(v0, v1);
            uint b = (uint)Mathf.Max(v0, v1);
            return ((long)a << 32) | b;
        }
    }

}
