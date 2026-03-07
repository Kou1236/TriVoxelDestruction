using System;
using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public static class TriTipCleanupService
    {
        sealed class TipCleanupScratch
        {
            public readonly HashSet<int> seen = new HashSet<int>();
            public readonly HashSet<int> nextSeen = new HashSet<int>();
            public readonly List<int> candidates = new List<int>(256);
            public readonly List<int> toRemove = new List<int>(128);
            public readonly List<int> nextCandidates = new List<int>(256);
            public readonly Queue<int> bfsTriangles = new Queue<int>();
            public readonly Queue<int> bfsDepth = new Queue<int>();

            public void Clear()
            {
                seen.Clear();
                nextSeen.Clear();
                candidates.Clear();
                toRemove.Clear();
                nextCandidates.Clear();
                bfsTriangles.Clear();
                bfsDepth.Clear();
            }
        }

        [ThreadStatic] static TipCleanupScratch threadScratch;

        static TipCleanupScratch AcquireScratch()
        {
            if (threadScratch == null)
                threadScratch = new TipCleanupScratch();

            threadScratch.Clear();
            return threadScratch;
        }

        public static int RemoveProtrudingTipsNearTriangles(
            TriangleCell[] cells,
            Vector3[] verts,
            int[] runtimeTriangles,
            float minCenterY,
            int iterations,
            IReadOnlyList<int> seedTriangles,
            int seedNeighborDepth,
            Func<int, int, bool> hasIntactEdgeBetween,
            Action<int> onTriangleRemoved)
        {
            if (cells == null || verts == null || runtimeTriangles == null)
                return 0;
            if (seedTriangles == null || seedTriangles.Count == 0)
                return RemoveProtrudingTips(cells, verts, runtimeTriangles, minCenterY, iterations, hasIntactEdgeBetween, onTriangleRemoved);

            int n = cells.Length;
            int loopCount = Mathf.Max(0, iterations);
            if (n <= 0 || loopCount <= 0)
                return 0;

            TipCleanupScratch scratch = AcquireScratch();
            float heightThreshold = ComputeHeightThreshold(verts, minCenterY);
            int neighborDepth = Mathf.Max(0, seedNeighborDepth);

            HashSet<int> seen = scratch.seen;
            List<int> candidates = scratch.candidates;
            Queue<int> bfsTriangles = scratch.bfsTriangles;
            Queue<int> bfsDepth = scratch.bfsDepth;

            for (int i = 0; i < seedTriangles.Count; i++)
            {
                int triId = seedTriangles[i];
                if (triId < 0 || triId >= n || !seen.Add(triId))
                    continue;
                candidates.Add(triId);
                bfsTriangles.Enqueue(triId);
                bfsDepth.Enqueue(0);
            }

            while (bfsTriangles.Count > 0)
            {
                int triId = bfsTriangles.Dequeue();
                int depth = bfsDepth.Dequeue();
                if (depth >= neighborDepth)
                    continue;

                TriangleCell c = cells[triId];
                if (c == null || c.neighbors == null)
                    continue;

                for (int i = 0; i < c.neighbors.Count; i++)
                {
                    int nei = c.neighbors[i];
                    if (nei < 0 || nei >= n || !seen.Add(nei))
                        continue;
                    candidates.Add(nei);
                    bfsTriangles.Enqueue(nei);
                    bfsDepth.Enqueue(depth + 1);
                }
            }

            if (candidates.Count == 0)
                return 0;

            int totalRemoved = 0;
            List<int> toRemove = scratch.toRemove;
            List<int> nextCandidates = scratch.nextCandidates;
            HashSet<int> nextSeen = scratch.nextSeen;

            for (int it = 0; it < loopCount; it++)
            {
                toRemove.Clear();
                for (int i = 0; i < candidates.Count; i++)
                {
                    int triId = candidates[i];
                    if (IsProtrudingTip(cells, verts, triId, heightThreshold, hasIntactEdgeBetween))
                        toRemove.Add(triId);
                }

                if (toRemove.Count == 0)
                    break;

                nextCandidates.Clear();
                nextSeen.Clear();
                for (int i = 0; i < toRemove.Count; i++)
                {
                    int triId = toRemove[i];
                    TriangleCell c = cells[triId];
                    if (c == null || !c.alive)
                        continue;

                    TriTopologyMutationWriter.SetAlive(c, false);
                    onTriangleRemoved?.Invoke(triId);
                    DegenerateTriangle(runtimeTriangles, triId, c.v0);
                    totalRemoved++;

                    AddNextCandidate(triId);
                    if (c.neighbors != null)
                    {
                        for (int nId = 0; nId < c.neighbors.Count; nId++)
                            AddNextCandidate(c.neighbors[nId]);
                    }
                }

                candidates.Clear();
                candidates.AddRange(nextCandidates);
            }

            return totalRemoved;

            void AddNextCandidate(int triId)
            {
                if (triId < 0 || triId >= n)
                    return;
                if (!nextSeen.Add(triId))
                    return;
                nextCandidates.Add(triId);
            }
        }

        public static int RemoveProtrudingTips(
            TriangleCell[] cells,
            Vector3[] verts,
            int[] runtimeTriangles,
            float minCenterY,
            int iterations,
            Func<int, int, bool> hasIntactEdgeBetween,
            Action<int> onTriangleRemoved)
        {
            if (cells == null || verts == null || runtimeTriangles == null)
                return 0;

            int totalRemoved = 0;
            int loopCount = Mathf.Max(0, iterations);
            float heightThreshold = ComputeHeightThreshold(verts, minCenterY);
            TipCleanupScratch scratch = AcquireScratch();
            List<int> toRemove = scratch.toRemove;

            for (int it = 0; it < loopCount; it++)
            {
                toRemove.Clear();

                for (int i = 0; i < cells.Length; i++)
                {
                    if (IsProtrudingTip(cells, verts, i, heightThreshold, hasIntactEdgeBetween))
                        toRemove.Add(i);
                }

                if (toRemove.Count == 0)
                    break;

                for (int i = 0; i < toRemove.Count; i++)
                {
                    int id = toRemove[i];
                    TriangleCell c = cells[id];
                    if (!c.alive)
                        continue;

                    TriTopologyMutationWriter.SetAlive(c, false);
                    onTriangleRemoved?.Invoke(id);
                    DegenerateTriangle(runtimeTriangles, id, c.v0);
                    totalRemoved++;
                }
            }

            return totalRemoved;
        }

        static float ComputeHeightThreshold(Vector3[] verts, float minCenterY)
        {
            float relativeThreshold = Mathf.Max(0f, minCenterY);
            float globalMinY = float.MaxValue;
            for (int i = 0; i < verts.Length; i++)
            {
                float y = verts[i].y;
                if (y < globalMinY)
                    globalMinY = y;
            }

            return globalMinY + relativeThreshold;
        }

        static bool IsProtrudingTip(
            TriangleCell[] cells,
            Vector3[] verts,
            int triId,
            float heightThreshold,
            Func<int, int, bool> hasIntactEdgeBetween)
        {
            if (triId < 0 || triId >= cells.Length)
                return false;

            TriangleCell c = cells[triId];
            if (c == null || !c.alive || c.anchored)
                return false;

            float centerY = (verts[c.v0].y + verts[c.v1].y + verts[c.v2].y) / 3f;
            if (centerY < heightThreshold)
                return false;

            int connectedNeighborCount = 0;
            if (c.neighbors != null)
            {
                for (int i = 0; i < c.neighbors.Count; i++)
                {
                    int nei = c.neighbors[i];
                    if (nei < 0 || nei >= cells.Length)
                        continue;
                    if (!cells[nei].alive)
                        continue;
                    if (hasIntactEdgeBetween != null && !hasIntactEdgeBetween(triId, nei))
                        continue;
                    connectedNeighborCount++;
                }
            }

            // After edge-break-aware connectivity, a protruding tip can have 0 or 1 intact neighbors.
            // Keep both cases removable to avoid residual sawtooth triangles.
            return connectedNeighborCount <= 1;
        }

        public static void DegenerateTriangle(int[] runtimeTriangles, int triangleId, int collapsedVertex)
        {
            if (runtimeTriangles == null || triangleId < 0)
                return;

            int baseIdx = triangleId * 3;
            if (baseIdx + 2 >= runtimeTriangles.Length)
                return;

            runtimeTriangles[baseIdx] = collapsedVertex;
            runtimeTriangles[baseIdx + 1] = collapsedVertex;
            runtimeTriangles[baseIdx + 2] = collapsedVertex;
        }
    }
}
