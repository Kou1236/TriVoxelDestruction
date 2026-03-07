using System;
using System.Collections.Generic;

namespace TriVoxel.Runtime
{
    public static class TriEdgeDamageService
    {
        public static bool ApplyDamageToTriangle(
            TriangleCell[] cells,
            List<EdgeConnection> edges,
            int triangleIndex,
            float damage,
            out bool edgeBrokenStateChanged,
            Action<int> onEdgeBroken)
        {
            edgeBrokenStateChanged = false;
            if (cells == null || edges == null)
                return false;
            if (triangleIndex < 0 || triangleIndex >= cells.Length || damage <= 0f)
                return false;

            TriangleCell cell = cells[triangleIndex];
            if (!cell.alive || cell.incidentEdges == null)
                return false;

            bool changed = false;
            for (int i = 0; i < cell.incidentEdges.Count; i++)
            {
                int edgeId = cell.incidentEdges[i];
                if (edgeId < 0 || edgeId >= edges.Count)
                    continue;

                EdgeConnection edge = edges[edgeId];
                if (edge.broken)
                    continue;

                TriTopologyMutationWriter.SetEdgeStrength(edge, edge.strength - damage);
                if (edge.strength <= 0f)
                {
                    TriTopologyMutationWriter.BreakEdge(edge);
                    edgeBrokenStateChanged = true;
                    onEdgeBroken?.Invoke(edgeId);
                }

                changed = true;
            }

            return changed;
        }

        public static bool ApplyDamageToTriangle(
            TriangleCell[] cells,
            List<EdgeConnection> edges,
            int triangleIndex,
            float damage,
            out bool edgeBrokenStateChanged)
        {
            return ApplyDamageToTriangle(cells, edges, triangleIndex, damage, out edgeBrokenStateChanged, null);
        }

        public static bool ApplyDamageToTriangle(
            TriangleCell[] cells,
            List<EdgeConnection> edges,
            int triangleIndex,
            float damage)
        {
            return ApplyDamageToTriangle(cells, edges, triangleIndex, damage, out _, null);
        }
    }
}
