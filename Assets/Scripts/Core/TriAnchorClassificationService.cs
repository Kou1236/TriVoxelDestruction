using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public static class TriAnchorClassificationService
    {
        public static int ApplyAnchors(
            TriangleCell[] cells,
            List<EdgeConnection> edges,
            Vector3[] vertices,
            TriDestructionConfig tuning,
            out float anchorMaxY)
        {
            anchorMaxY = 0f;
            if (cells == null || vertices == null || cells.Length == 0 || vertices.Length == 0)
                return 0;

            float globalMinY = float.MaxValue;
            float globalMaxY = float.MinValue;
            for (int i = 0; i < vertices.Length; i++)
            {
                float y = vertices[i].y;
                if (y < globalMinY)
                    globalMinY = y;
                if (y > globalMaxY)
                    globalMaxY = y;
            }

            float yRange = Mathf.Max(0.0001f, globalMaxY - globalMinY);
            float anchorTolerance = Mathf.Max(0.001f, yRange * 0.001f);
            bool useRelativeThresholds = tuning && tuning.useTerrainRelativeThresholds;
            float referenceHeight = tuning ? Mathf.Max(0.1f, tuning.thresholdReferenceHeight) : 10f;
            float anchorBandWorldAuthored = tuning ? Mathf.Max(0f, tuning.anchorBandWorld) : 0.05f;
            float anchorBandWorld = TriScaleNormalizationUtil.ScaleByTerrainHeight(
                anchorBandWorldAuthored,
                yRange,
                useRelativeThresholds,
                referenceHeight);
            float anchorBandRatio = tuning ? Mathf.Max(0f, tuning.anchorBandRatio) : 0.015f;
            bool requireBoundaryEdge = !tuning || tuning.anchorRequireBoundaryEdge;
            float anchorBand = Mathf.Max(anchorTolerance, anchorBandWorld, yRange * anchorBandRatio);
            anchorMaxY = globalMinY + anchorBand;

            int anchoredCount = 0;
            for (int t = 0; t < cells.Length; t++)
            {
                TriangleCell c = cells[t];
                TriTopologyMutationWriter.SetAnchored(c, false);
                TriAnchorOverrideMode anchorOverride = TriMaterialProfileUtil.GetAnchorOverride(tuning, c.materialId);
                if (anchorOverride == TriAnchorOverrideMode.ForceAnchored)
                {
                    TriTopologyMutationWriter.SetAnchored(c, true);
                    anchoredCount++;
                    continue;
                }
                if (anchorOverride == TriAnchorOverrideMode.ForceUnanchored)
                    continue;

                Vector3 v0 = vertices[c.v0];
                Vector3 v1 = vertices[c.v1];
                Vector3 v2 = vertices[c.v2];
                float triMinY = Mathf.Min(v0.y, Mathf.Min(v1.y, v2.y));
                if (triMinY > anchorMaxY + anchorTolerance)
                    continue;
                if (requireBoundaryEdge &&
                    !TouchesBoundaryEdgeWithinBand(c, edges, vertices, anchorMaxY, anchorTolerance))
                    continue;

                TriTopologyMutationWriter.SetAnchored(c, true);
                anchoredCount++;
            }

            // Fallback to the lowest actual boundary-edge strip if the chosen band yields none.
            if (anchoredCount <= 0)
            {
                if (!requireBoundaryEdge)
                {
                    float fallbackMaxY = globalMinY + anchorTolerance;
                    anchorMaxY = fallbackMaxY;
                    for (int t = 0; t < cells.Length; t++)
                    {
                        TriangleCell c = cells[t];
                        TriAnchorOverrideMode anchorOverride = TriMaterialProfileUtil.GetAnchorOverride(tuning, c.materialId);
                        if (anchorOverride == TriAnchorOverrideMode.ForceUnanchored)
                            continue;

                        Vector3 v0 = vertices[c.v0];
                        Vector3 v1 = vertices[c.v1];
                        Vector3 v2 = vertices[c.v2];
                        float triMinY = Mathf.Min(v0.y, Mathf.Min(v1.y, v2.y));
                        if (triMinY > fallbackMaxY + anchorTolerance)
                            continue;

                        TriTopologyMutationWriter.SetAnchored(c, true);
                        anchoredCount++;
                    }
                }
                else
                {
                    float fallbackEdgeTopY = FindLowestBoundaryEdgeTopY(edges, vertices);
                    if (fallbackEdgeTopY < float.MaxValue)
                    {
                        float fallbackMaxY = fallbackEdgeTopY + anchorTolerance;
                        anchorMaxY = fallbackMaxY;
                        for (int t = 0; t < cells.Length; t++)
                        {
                            TriangleCell c = cells[t];
                            TriAnchorOverrideMode anchorOverride = TriMaterialProfileUtil.GetAnchorOverride(tuning, c.materialId);
                            if (anchorOverride == TriAnchorOverrideMode.ForceUnanchored)
                                continue;

                            if (!TouchesBoundaryEdgeWithinBand(c, edges, vertices, fallbackMaxY, anchorTolerance))
                                continue;

                            TriTopologyMutationWriter.SetAnchored(c, true);
                            anchoredCount++;
                        }
                    }
                }
            }

            return anchoredCount;
        }

        static bool TouchesBoundaryEdgeWithinBand(
            TriangleCell cell,
            List<EdgeConnection> edges,
            Vector3[] vertices,
            float maxEdgeY,
            float tolerance)
        {
            if (cell == null || cell.incidentEdges == null || edges == null || vertices == null)
                return false;

            for (int i = 0; i < cell.incidentEdges.Count; i++)
            {
                int edgeId = cell.incidentEdges[i];
                if (edgeId < 0 || edgeId >= edges.Count)
                    continue;

                EdgeConnection edge = edges[edgeId];
                if (edge == null || edge.tB >= 0)
                    continue;
                if (edge.vA < 0 || edge.vA >= vertices.Length || edge.vB < 0 || edge.vB >= vertices.Length)
                    continue;

                float edgeTopY = Mathf.Max(vertices[edge.vA].y, vertices[edge.vB].y);
                if (edgeTopY <= maxEdgeY + tolerance)
                    return true;
            }

            return false;
        }

        static float FindLowestBoundaryEdgeTopY(List<EdgeConnection> edges, Vector3[] vertices)
        {
            if (edges == null || vertices == null)
                return float.MaxValue;

            float best = float.MaxValue;
            for (int i = 0; i < edges.Count; i++)
            {
                EdgeConnection edge = edges[i];
                if (edge == null || edge.tB >= 0)
                    continue;
                if (edge.vA < 0 || edge.vA >= vertices.Length || edge.vB < 0 || edge.vB >= vertices.Length)
                    continue;

                float edgeTopY = Mathf.Max(vertices[edge.vA].y, vertices[edge.vB].y);
                if (edgeTopY < best)
                    best = edgeTopY;
            }

            return best;
        }
    }
}
