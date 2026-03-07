using System.Collections.Generic;

namespace TriVoxel.Runtime.Application.Destruction
{
    public sealed class TriTopologyBatchTracker
    {
        readonly List<int> removedTriangles = new List<int>(256);
        readonly List<int> damageTouchedTriangles = new List<int>(128);
        readonly List<int> damageBrokenEdges = new List<int>(128);
        bool[] removedTriangleFlags;
        bool[] damageTouchedTriangleFlags;
        bool[] damageBrokenEdgeFlags;

        public IReadOnlyList<int> RemovedTriangles => removedTriangles;
        public IReadOnlyList<int> DamageTouchedTriangles => damageTouchedTriangles;
        public IReadOnlyList<int> DamageBrokenEdges => damageBrokenEdges;
        public int RemovedTriangleCount => removedTriangles.Count;
        public int DamageTouchedTriangleCount => damageTouchedTriangles.Count;
        public int DamageBrokenEdgeCount => damageBrokenEdges.Count;
        public bool DamageBatchEdgeBroken { get; private set; }

        public void ResetForTopology(int triangleCount, int edgeCount)
        {
            removedTriangleFlags = triangleCount > 0 ? new bool[triangleCount] : null;
            damageTouchedTriangleFlags = triangleCount > 0 ? new bool[triangleCount] : null;
            damageBrokenEdgeFlags = edgeCount > 0 ? new bool[edgeCount] : null;
            removedTriangles.Clear();
            damageTouchedTriangles.Clear();
            damageBrokenEdges.Clear();
            DamageBatchEdgeBroken = false;
        }

        public void BeginRemovedBatch(int triangleCount)
        {
            EnsureTriangleCapacity(triangleCount, ref removedTriangleFlags);
            ClearTrackedFlags(removedTriangles, removedTriangleFlags);
            removedTriangles.Clear();
        }

        public void BeginDamageBatch(int triangleCount, int edgeCount)
        {
            EnsureTriangleCapacity(triangleCount, ref damageTouchedTriangleFlags);
            EnsureEdgeCapacity(edgeCount);
            ClearTrackedFlags(damageTouchedTriangles, damageTouchedTriangleFlags);
            ClearTrackedFlags(damageBrokenEdges, damageBrokenEdgeFlags);
            damageTouchedTriangles.Clear();
            damageBrokenEdges.Clear();
            DamageBatchEdgeBroken = false;
        }

        public void MarkDamageBatchEdgeBroken()
        {
            DamageBatchEdgeBroken = true;
        }

        public bool TryRecordDamageTouchedTriangle(int triangleId, int triangleCount)
        {
            EnsureTriangleCapacity(triangleCount, ref damageTouchedTriangleFlags);
            return TryRecord(triangleId, damageTouchedTriangles, damageTouchedTriangleFlags);
        }

        public bool TryRecordDamageBrokenEdge(int edgeId, int edgeCount)
        {
            EnsureEdgeCapacity(edgeCount);
            return TryRecord(edgeId, damageBrokenEdges, damageBrokenEdgeFlags);
        }

        public bool TryRecordRemovedTriangle(int triangleId, int triangleCount)
        {
            EnsureTriangleCapacity(triangleCount, ref removedTriangleFlags);
            return TryRecord(triangleId, removedTriangles, removedTriangleFlags);
        }

        void EnsureTriangleCapacity(int triangleCount, ref bool[] flags)
        {
            if (triangleCount <= 0)
            {
                flags = null;
                return;
            }

            if (flags == null || flags.Length != triangleCount)
                flags = new bool[triangleCount];
        }

        void EnsureEdgeCapacity(int edgeCount)
        {
            if (edgeCount <= 0)
            {
                damageBrokenEdgeFlags = null;
                return;
            }

            if (damageBrokenEdgeFlags == null || damageBrokenEdgeFlags.Length != edgeCount)
                damageBrokenEdgeFlags = new bool[edgeCount];
        }

        static void ClearTrackedFlags(List<int> trackedIds, bool[] flags)
        {
            if (flags == null)
                return;

            for (int i = 0; i < trackedIds.Count; i++)
            {
                int id = trackedIds[i];
                if (id >= 0 && id < flags.Length)
                    flags[id] = false;
            }
        }

        static bool TryRecord(int id, List<int> buffer, bool[] flags)
        {
            if (id < 0 || flags == null || id >= flags.Length)
                return false;
            if (flags[id])
                return false;

            flags[id] = true;
            buffer.Add(id);
            return true;
        }
    }
}
