using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PolygonCollider2D))]
    public sealed class TriCollapseChunkColliderSync : MonoBehaviour
    {
        TriDestructionOrchestrator orchestrator;
        TriVoxelMeshContext context;
        PolygonCollider2D polygonCollider;

        int[] pathByTriangle;
        int[] triangleByPath;
        bool[] aliveSnapshot;
        readonly List<Vector2> swapPathBuffer = new List<Vector2>(8);
        bool initialized;

        void Awake()
        {
            ResolveReferences();
        }

        void OnEnable()
        {
            ResolveReferences();
            if (!orchestrator || !polygonCollider)
                return;

            orchestrator.RuntimeInitialized += OnRuntimeInitialized;
            orchestrator.TrianglesRemovedBatch += OnTrianglesRemovedBatch;
            orchestrator.RuntimeMeshCommitted += OnRuntimeMeshCommitted;
        }

        void OnDisable()
        {
            if (!orchestrator)
                return;

            orchestrator.RuntimeInitialized -= OnRuntimeInitialized;
            orchestrator.TrianglesRemovedBatch -= OnTrianglesRemovedBatch;
            orchestrator.RuntimeMeshCommitted -= OnRuntimeMeshCommitted;
        }

        void OnRuntimeInitialized(TriTerrainRuntimeInitializedEvent runtimeEvent)
        {
            ResolveReferences();
            FullRebuildCollider();
        }

        void OnTrianglesRemovedBatch(TriTrianglesRemovedBatchEvent batchEvent)
        {
            ResolveReferences();
            IReadOnlyList<int> removedTriangles = batchEvent.RemovedTriangles;
            if (!polygonCollider || !context || context.cells == null || removedTriangles == null || removedTriangles.Count == 0)
                return;

            if (!initialized || pathByTriangle == null || pathByTriangle.Length != context.cells.Length)
            {
                FullRebuildCollider();
                return;
            }

            bool anyChanged = false;
            for (int i = 0; i < removedTriangles.Count; i++)
            {
                if (RemovePathImmediate(removedTriangles[i]))
                    anyChanged = true;
            }

            if (anyChanged)
                Physics2D.SyncTransforms();
        }

        void OnRuntimeMeshCommitted(TriRuntimeMeshAppliedEvent runtimeEvent)
        {
            ResolveReferences();
            if (!polygonCollider || !context || context.cells == null)
                return;

            if (!initialized || pathByTriangle == null || pathByTriangle.Length != context.cells.Length)
                FullRebuildCollider();
        }

        void FullRebuildCollider()
        {
            ResolveReferences();
            if (!context || context.cells == null || context.vertices == null || !polygonCollider)
                return;

            TriangleCell[] cells = context.cells;
            int triCount = cells.Length;

            if (pathByTriangle == null || pathByTriangle.Length != triCount)
                pathByTriangle = new int[triCount];
            if (triangleByPath == null || triangleByPath.Length != triCount)
                triangleByPath = new int[triCount];
            if (aliveSnapshot == null || aliveSnapshot.Length != triCount)
                aliveSnapshot = new bool[triCount];

            for (int i = 0; i < triCount; i++)
            {
                pathByTriangle[i] = -1;
                triangleByPath[i] = -1;
                aliveSnapshot[i] = false;
            }

            int aliveCount = 0;
            for (int i = 0; i < triCount; i++)
            {
                TriangleCell cell = cells[i];
                if (cell != null && cell.alive)
                    aliveCount++;
            }

            if (aliveCount <= 0)
            {
                polygonCollider.pathCount = 0;
                polygonCollider.enabled = false;
                initialized = true;
                Physics2D.SyncTransforms();
                return;
            }

            polygonCollider.enabled = true;
            polygonCollider.pathCount = aliveCount;

            Vector3[] verts = context.vertices;
            int pathIndex = 0;
            Vector2[] triPath = new Vector2[3];
            for (int i = 0; i < triCount; i++)
            {
                TriangleCell cell = cells[i];
                if (cell == null || !cell.alive)
                    continue;

                Vector2 p0 = ToV2(verts[cell.v0]);
                Vector2 p1 = ToV2(verts[cell.v1]);
                Vector2 p2 = ToV2(verts[cell.v2]);
                float signedArea = (p1.x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (p1.y - p0.y);
                if (Mathf.Abs(signedArea) <= 0.000001f)
                    continue;

                if (signedArea < 0f)
                {
                    Vector2 temp = p1;
                    p1 = p2;
                    p2 = temp;
                }

                triPath[0] = p0;
                triPath[1] = p1;
                triPath[2] = p2;
                polygonCollider.SetPath(pathIndex, triPath);
                pathByTriangle[i] = pathIndex;
                triangleByPath[pathIndex] = i;
                aliveSnapshot[i] = true;
                pathIndex++;
            }

            if (pathIndex != aliveCount)
                polygonCollider.pathCount = pathIndex;

            initialized = true;
            Physics2D.SyncTransforms();
        }

        bool RemovePathImmediate(int triId)
        {
            if (pathByTriangle == null || aliveSnapshot == null || !polygonCollider)
                return false;
            if (triId < 0 || triId >= pathByTriangle.Length)
                return false;

            int pathIndex = pathByTriangle[triId];
            if (pathIndex < 0)
            {
                aliveSnapshot[triId] = false;
                return false;
            }

            int currentPathCount = polygonCollider.pathCount;
            if (pathIndex >= currentPathCount || currentPathCount <= 0)
            {
                pathByTriangle[triId] = -1;
                aliveSnapshot[triId] = false;
                return false;
            }

            int lastPathIndex = currentPathCount - 1;
            if (pathIndex != lastPathIndex)
            {
                swapPathBuffer.Clear();
                polygonCollider.GetPath(lastPathIndex, swapPathBuffer);
                if (swapPathBuffer.Count > 0)
                    polygonCollider.SetPath(pathIndex, swapPathBuffer);

                int movedTriId = triangleByPath != null &&
                                 lastPathIndex >= 0 &&
                                 lastPathIndex < triangleByPath.Length
                    ? triangleByPath[lastPathIndex]
                    : -1;
                if (movedTriId >= 0 && movedTriId < pathByTriangle.Length)
                    pathByTriangle[movedTriId] = pathIndex;
                if (triangleByPath != null &&
                    pathIndex >= 0 &&
                    pathIndex < triangleByPath.Length)
                    triangleByPath[pathIndex] = movedTriId;
            }

            polygonCollider.pathCount = lastPathIndex;
            if (triangleByPath != null &&
                lastPathIndex >= 0 &&
                lastPathIndex < triangleByPath.Length)
                triangleByPath[lastPathIndex] = -1;

            pathByTriangle[triId] = -1;
            aliveSnapshot[triId] = false;

            bool hasPath = polygonCollider.pathCount > 0;
            polygonCollider.enabled = hasPath;
            return true;
        }

        static Vector2 ToV2(Vector3 v)
        {
            return new Vector2(v.x, v.y);
        }

        void ResolveReferences()
        {
            if (!orchestrator)
                orchestrator = GetComponent<TriDestructionOrchestrator>();
            if (!orchestrator)
                orchestrator = GetComponentInParent<TriDestructionOrchestrator>();

            if (!context)
                context = GetComponent<TriVoxelMeshContext>();
            if (!context)
                context = GetComponentInParent<TriVoxelMeshContext>();

            if (!polygonCollider)
                polygonCollider = GetComponent<PolygonCollider2D>();
        }
    }
}
