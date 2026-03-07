using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public partial class TriFractureSystem
    {
        private int[] flatNeighborOffsetsManaged;
        private int[] flatNeighborsManaged;
        private int[] flatNeighborEdgeIdsManaged;
        private int flatAdjacencyTriangleCount = -1;
        private int flatAdjacencyEdgeCount = -1;
        private TriangleCell[] flatAdjacencyCellsRef;
        private List<EdgeConnection> flatAdjacencyEdgesRef;
        private bool nativeAdjacencyUploaded;

        private NativeArray<int> nativeNeighborOffsets;
        private NativeArray<int> nativeNeighbors;
        private NativeArray<int> nativeNeighborEdgeIds;

        private NativeArray<byte> nativeAlive;
        private NativeArray<byte> nativeAnchored;
        private NativeArray<byte> nativeEdgeBroken;
        private NativeArray<byte> nativeSupportedA;
        private NativeArray<byte> nativeSupportedB;
        private NativeArray<int> nativeLabelsA;
        private NativeArray<int> nativeLabelsB;
        private NativeArray<byte> nativeChangedFlags;
        private bool nativeSupportedResultIsA = true;
        private bool nativeLabelsResultIsA;

        [BurstCompile]
        struct SeedSupportedJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<byte> alive;
            [ReadOnly] public NativeArray<byte> anchored;
            public NativeArray<byte> supported;

            public void Execute(int index)
            {
                supported[index] = (byte)((alive[index] != 0 && anchored[index] != 0) ? 1 : 0);
            }
        }

        [BurstCompile]
        struct PropagateSupportedJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<byte> alive;
            [ReadOnly] public NativeArray<byte> edgeBroken;
            [ReadOnly] public NativeArray<int> neighborOffsets;
            [ReadOnly] public NativeArray<int> neighbors;
            [ReadOnly] public NativeArray<int> neighborEdgeIds;
            [ReadOnly] public NativeArray<byte> currentSupported;
            public NativeArray<byte> nextSupported;
            public NativeArray<byte> changedFlags;

            public void Execute(int triId)
            {
                if (alive[triId] == 0)
                {
                    nextSupported[triId] = 0;
                    changedFlags[triId] = 0;
                    return;
                }

                if (currentSupported[triId] != 0)
                {
                    nextSupported[triId] = 1;
                    changedFlags[triId] = 0;
                    return;
                }

                int start = neighborOffsets[triId];
                int end = neighborOffsets[triId + 1];
                for (int i = start; i < end; i++)
                {
                    int nei = neighbors[i];
                    int edgeId = neighborEdgeIds[i];
                    if (nei < 0 || nei >= alive.Length)
                        continue;
                    if (edgeId < 0 || edgeId >= edgeBroken.Length)
                        continue;
                    if (alive[nei] == 0)
                        continue;
                    if (edgeBroken[edgeId] != 0)
                        continue;
                    if (currentSupported[nei] == 0)
                        continue;

                    nextSupported[triId] = 1;
                    changedFlags[triId] = 1;
                    return;
                }

                nextSupported[triId] = 0;
                changedFlags[triId] = 0;
            }
        }

        bool ResolveFractureWithJobs(
            TriangleCell[] cells,
            List<EdgeConnection> edges,
            int[] runtimeTriangles,
            out int spawnedCount)
        {
            spawnedCount = 0;
            if (cells == null || edges == null || cells.Length == 0)
                return false;

            EnsureTraversalMarkCapacity(cells.Length);
            EnsureFlatAdjacency(cells, edges);
            EnsureNativeJobBuffers(cells.Length, edges.Count, flatNeighborsManaged != null ? flatNeighborsManaged.Length : 0);
            UploadAdjacencyToNativeIfNeeded();
            UploadDynamicState(cells, edges);

            int currentSupportedToken = NextSupportedToken();
            ComputeSupportedWithJobs(cells.Length, currentSupportedToken);
            detachedGroupBuffer.Clear();
            for (int triId = 0; triId < cells.Length; triId++)
            {
                TriangleCell c = cells[triId];
                if (c == null || !c.alive)
                    continue;
                if (supportedMarks[triId] == currentSupportedToken)
                    continue;

                detachedGroupBuffer.Add(triId);
            }

            if (detachedGroupBuffer.Count <= 0)
                return true;

            DegenerateGroupTrianglesInMainMesh(detachedGroupBuffer, runtimeTriangles);
            return true;
        }

        void EnsureFlatAdjacency(TriangleCell[] cells, List<EdgeConnection> edges)
        {
            if (cells == null || edges == null)
                return;

            int triCount = cells.Length;
            int edgeCount = edges.Count;
            bool sameTopologyRef = ReferenceEquals(flatAdjacencyCellsRef, cells) &&
                                   ReferenceEquals(flatAdjacencyEdgesRef, edges);
            if (flatNeighborOffsetsManaged != null &&
                flatAdjacencyTriangleCount == triCount &&
                flatAdjacencyEdgeCount == edgeCount &&
                sameTopologyRef)
            {
                return;
            }

            flatAdjacencyTriangleCount = triCount;
            flatAdjacencyEdgeCount = edgeCount;
            flatAdjacencyCellsRef = cells;
            flatAdjacencyEdgesRef = edges;
            flatNeighborOffsetsManaged = new int[triCount + 1];

            int total = 0;
            for (int triId = 0; triId < triCount; triId++)
            {
                flatNeighborOffsetsManaged[triId] = total;
                TriangleCell c = cells[triId];
                if (c == null || c.incidentEdges == null)
                    continue;

                for (int i = 0; i < c.incidentEdges.Count; i++)
                {
                    int edgeId = c.incidentEdges[i];
                    if (edgeId < 0 || edgeId >= edgeCount)
                        continue;
                    EdgeConnection edge = edges[edgeId];
                    int other = edge.tA == triId ? edge.tB : (edge.tB == triId ? edge.tA : -1);
                    if (other < 0 || other >= triCount)
                        continue;
                    total++;
                }
            }

            flatNeighborOffsetsManaged[triCount] = total;
            flatNeighborsManaged = new int[total];
            flatNeighborEdgeIdsManaged = new int[total];

            int write = 0;
            for (int triId = 0; triId < triCount; triId++)
            {
                TriangleCell c = cells[triId];
                if (c == null || c.incidentEdges == null)
                    continue;

                for (int i = 0; i < c.incidentEdges.Count; i++)
                {
                    int edgeId = c.incidentEdges[i];
                    if (edgeId < 0 || edgeId >= edgeCount)
                        continue;
                    EdgeConnection edge = edges[edgeId];
                    int other = edge.tA == triId ? edge.tB : (edge.tB == triId ? edge.tA : -1);
                    if (other < 0 || other >= triCount)
                        continue;

                    flatNeighborsManaged[write] = other;
                    flatNeighborEdgeIdsManaged[write] = edgeId;
                    write++;
                }
            }

            nativeAdjacencyUploaded = false;
        }

        void EnsureNativeJobBuffers(int triCount, int edgeCount, int flatNeighborCount)
        {
            EnsureNativeIntArray(ref nativeNeighborOffsets, triCount + 1);
            EnsureNativeIntArray(ref nativeNeighbors, flatNeighborCount);
            EnsureNativeIntArray(ref nativeNeighborEdgeIds, flatNeighborCount);
            EnsureNativeByteArray(ref nativeAlive, triCount);
            EnsureNativeByteArray(ref nativeAnchored, triCount);
            EnsureNativeByteArray(ref nativeEdgeBroken, edgeCount);
            EnsureNativeByteArray(ref nativeSupportedA, triCount);
            EnsureNativeByteArray(ref nativeSupportedB, triCount);
            EnsureNativeIntArray(ref nativeLabelsA, triCount);
            EnsureNativeIntArray(ref nativeLabelsB, triCount);
            EnsureNativeByteArray(ref nativeChangedFlags, triCount);
        }

        void UploadAdjacencyToNativeIfNeeded()
        {
            if (nativeAdjacencyUploaded)
                return;
            if (flatNeighborOffsetsManaged == null || flatNeighborsManaged == null || flatNeighborEdgeIdsManaged == null)
                return;
            if (!nativeNeighborOffsets.IsCreated || !nativeNeighbors.IsCreated || !nativeNeighborEdgeIds.IsCreated)
                return;

            for (int i = 0; i < flatNeighborOffsetsManaged.Length; i++)
                nativeNeighborOffsets[i] = flatNeighborOffsetsManaged[i];
            for (int i = 0; i < flatNeighborsManaged.Length; i++)
                nativeNeighbors[i] = flatNeighborsManaged[i];
            for (int i = 0; i < flatNeighborEdgeIdsManaged.Length; i++)
                nativeNeighborEdgeIds[i] = flatNeighborEdgeIdsManaged[i];

            nativeAdjacencyUploaded = true;
        }

        void UploadDynamicState(TriangleCell[] cells, List<EdgeConnection> edges)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                TriangleCell c = cells[i];
                nativeAlive[i] = (byte)(c != null && c.alive ? 1 : 0);
                nativeAnchored[i] = (byte)(c != null && c.anchored ? 1 : 0);
            }

            for (int i = 0; i < edges.Count; i++)
                nativeEdgeBroken[i] = (byte)(edges[i] != null && edges[i].broken ? 1 : 0);
        }

        void ComputeSupportedWithJobs(int triCount, int currentSupportedToken)
        {
            var seedJob = new SeedSupportedJob
            {
                alive = nativeAlive,
                anchored = nativeAnchored,
                supported = nativeSupportedA
            };
            seedJob.Schedule(triCount, 64).Complete();

            NativeArray<byte> current = nativeSupportedA;
            NativeArray<byte> next = nativeSupportedB;
            bool currentIsA = true;
            int iterationCap = Mathf.Max(1, triCount);

            for (int iter = 0; iter < iterationCap; iter++)
            {
                var propagate = new PropagateSupportedJob
                {
                    alive = nativeAlive,
                    edgeBroken = nativeEdgeBroken,
                    neighborOffsets = nativeNeighborOffsets,
                    neighbors = nativeNeighbors,
                    neighborEdgeIds = nativeNeighborEdgeIds,
                    currentSupported = current,
                    nextSupported = next,
                    changedFlags = nativeChangedFlags
                };
                propagate.Schedule(triCount, 64).Complete();

                bool changed = false;
                for (int i = 0; i < triCount; i++)
                {
                    if (nativeChangedFlags[i] != 0)
                    {
                        changed = true;
                        break;
                    }
                }

                NativeArray<byte> tmp = current;
                current = next;
                next = tmp;
                currentIsA = !currentIsA;
                if (!changed)
                    break;
            }

            nativeSupportedResultIsA = currentIsA;
            for (int i = 0; i < triCount; i++)
            {
                if (current[i] != 0)
                    supportedMarks[i] = currentSupportedToken;
            }
        }

        void DisposeJobBuffers()
        {
            flatAdjacencyCellsRef = null;
            flatAdjacencyEdgesRef = null;
            DisposeNative(ref nativeNeighborOffsets);
            DisposeNative(ref nativeNeighbors);
            DisposeNative(ref nativeNeighborEdgeIds);
            DisposeNative(ref nativeAlive);
            DisposeNative(ref nativeAnchored);
            DisposeNative(ref nativeEdgeBroken);
            DisposeNative(ref nativeSupportedA);
            DisposeNative(ref nativeSupportedB);
            DisposeNative(ref nativeLabelsA);
            DisposeNative(ref nativeLabelsB);
            DisposeNative(ref nativeChangedFlags);
        }

        static void EnsureNativeIntArray(ref NativeArray<int> array, int length)
        {
            int safeLength = Math.Max(0, length);
            if (array.IsCreated && array.Length == safeLength)
                return;

            DisposeNative(ref array);
            if (safeLength > 0)
                array = new NativeArray<int>(safeLength, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
        }

        static void EnsureNativeByteArray(ref NativeArray<byte> array, int length)
        {
            int safeLength = Math.Max(0, length);
            if (array.IsCreated && array.Length == safeLength)
                return;

            DisposeNative(ref array);
            if (safeLength > 0)
                array = new NativeArray<byte>(safeLength, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
        }

        static void DisposeNative<T>(ref NativeArray<T> array) where T : struct
        {
            if (!array.IsCreated)
                return;

            array.Dispose();
        }
    }


}