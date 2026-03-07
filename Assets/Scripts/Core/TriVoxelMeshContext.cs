using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    [RequireComponent(typeof(MeshFilter))]
    public class TriVoxelMeshContext : MonoBehaviour
    {
        public MeshFilter meshFilter;
        public TriDestructionConfig tuning;
        [SerializeField, HideInInspector] private int[] initialTriangleMaterialIds = new int[0];

        public Mesh mesh;
        public Vector3[] vertices;
        public int[] indices;

        public TriangleCell[] cells;
        public List<EdgeConnection> edges = new List<EdgeConnection>();
        public TriTriangleSpatialHash2D triangleSpatialHash2D;
        private readonly Dictionary<long, int> edgeIdByTriPair = new Dictionary<long, int>();

        // 不再用 Awake，在外部显式调用
        public void InitializeFromMesh()
        {
            if (!meshFilter) meshFilter = GetComponent<MeshFilter>();
            tuning = TriConfigProvider.Resolve(tuning);

            mesh = meshFilter.mesh;
            if (!mesh)
            {
                Debug.LogError("[TriVoxelMeshContext] meshFilter.mesh is null, make sure grid is generated first.");
                return;
            }

            vertices = mesh.vertices;
            Vector2[] meshUv = mesh.uv;
            if (meshUv == null || meshUv.Length != vertices.Length)
                mesh.uv = TriMeshUvUtility.GenerateBoundsUv(vertices);
            indices = mesh.triangles;

            BuildCellsAndEdges();
        }

        struct EdgeKey
        {
            public int a;
            public int b;

            public EdgeKey(int i, int j)
            {
                if (i < j)
                {
                    a = i;
                    b = j;
                }
                else
                {
                    a = j;
                    b = i;
                }
            }
        }

        static long GetTriPairKey(int triA, int triB)
        {
            if (triA < triB)
            {
                return ((long)triA << 32) | (uint)triB;
            }

            return ((long)triB << 32) | (uint)triA;
        }

        public bool HasIntactEdgeBetween(int triA, int triB)
        {
            if (triA < 0 || triB < 0 || triA == triB)
                return false;

            if (!edgeIdByTriPair.TryGetValue(GetTriPairKey(triA, triB), out int edgeId))
                return false;

            if (edgeId < 0 || edgeId >= edges.Count)
                return false;

            return !edges[edgeId].broken;
        }

        public void SetTriangleMaterialIds(int[] triangleMaterialIds)
        {
            if (triangleMaterialIds == null || triangleMaterialIds.Length == 0)
            {
                initialTriangleMaterialIds = new int[0];
                return;
            }

            initialTriangleMaterialIds = new int[triangleMaterialIds.Length];
            for (int i = 0; i < triangleMaterialIds.Length; i++)
                initialTriangleMaterialIds[i] = Mathf.Max(0, triangleMaterialIds[i]);
        }

        void BuildCellsAndEdges()
        {
            int triCount = indices.Length / 3;
            cells = new TriangleCell[triCount];
            float edgeStrength = 1f;

            if (tuning)
                edgeStrength = Mathf.Max(0.01f, tuning.initialEdgeStrength);

            // 1. TriangleCell
            for (int t = 0; t < triCount; t++)
            {
                int i0 = indices[t * 3 + 0];
                int i1 = indices[t * 3 + 1];
                int i2 = indices[t * 3 + 2];

                cells[t] = new TriangleCell
                {
                    id = t,
                    v0 = i0,
                    v1 = i1,
                    v2 = i2,
                    alive = true,
                    materialId = ResolveInitialMaterialId(t)
                };
            }

            // 2. edge → triangle list
            var edgeMap = new Dictionary<EdgeKey, List<int>>();

            for (int t = 0; t < triCount; t++)
            {
                var c = cells[t];
                int[] vs = { c.v0, c.v1, c.v2 };

                for (int e = 0; e < 3; e++)
                {
                    int a = vs[e];
                    int b = vs[(e + 1) % 3];

                    var key = new EdgeKey(a, b);

                    if (!edgeMap.TryGetValue(key, out var list))
                    {
                        list = new List<int>();
                        edgeMap[key] = list;
                    }
                    list.Add(t);
                }
            }

            // 3. EdgeConnection + neighbors
            edges.Clear();
            edgeIdByTriPair.Clear();
            int edgeId = 0;

            foreach (var kvp in edgeMap)
            {
                var key = kvp.Key;
                var tris = kvp.Value;
                int matA = 0;
                int matB = 0;
                bool hasSecondMat = false;

                if (tris.Count >= 1)
                    matA = cells[tris[0]].materialId;
                if (tris.Count >= 2)
                {
                    matB = cells[tris[1]].materialId;
                    hasSecondMat = true;
                }

                float edgeStrengthMultiplier = TriMaterialProfileUtil.GetEdgeStrengthMultiplier(
                    tuning,
                    matA,
                    matB,
                    hasSecondMat);
                float edgeMaxStrength = Mathf.Max(0.0001f, edgeStrength * edgeStrengthMultiplier);

                var edge = new EdgeConnection
                {
                    id = edgeId++,
                    vA = key.a,
                    vB = key.b,
                    maxStrength = edgeMaxStrength,
                    strength = edgeMaxStrength,
                    broken = false
                };

                if (tris.Count == 2)
                {
                    edge.tA = tris[0];
                    edge.tB = tris[1];

                    // 邻接三角
                    cells[edge.tA].neighbors.Add(edge.tB);
                    cells[edge.tB].neighbors.Add(edge.tA);

                    // 把这条边记到两侧的三角上
                    cells[edge.tA].incidentEdges.Add(edge.id);
                    cells[edge.tB].incidentEdges.Add(edge.id);
                    edgeIdByTriPair[GetTriPairKey(edge.tA, edge.tB)] = edge.id;
                }
                else if (tris.Count == 1)
                {
                    edge.tA = tris[0];
                    edge.tB = -1;

                    // 边界边只记到这一侧
                    cells[edge.tA].incidentEdges.Add(edge.id);
                }

                edges.Add(edge);
            }

            // 4. anchored
            int anchoredCount = TriAnchorClassificationService.ApplyAnchors(
                cells,
                edges,
                vertices,
                tuning,
                out float anchorMaxY);
            triangleSpatialHash2D = TriTriangleSpatialHash2D.Build(cells, vertices);

            Debug.Log($"[TriVoxelMeshContext] Initialized: {triCount} triangles, {edges.Count} edges, anchors={anchoredCount} (anchorMaxY={anchorMaxY:F3}).");
        }

        int ResolveInitialMaterialId(int triangleId)
        {
            if (initialTriangleMaterialIds == null || triangleId < 0 || triangleId >= initialTriangleMaterialIds.Length)
                return 0;

            return Mathf.Max(0, initialTriangleMaterialIds[triangleId]);
        }
    }
}