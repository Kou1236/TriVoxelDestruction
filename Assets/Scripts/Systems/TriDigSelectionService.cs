using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public static class TriDigSelectionService
    {
        private static readonly List<int> digCandidateTriangles = new List<int>(256);

        public static int FindBestDigTriangle(
            TriVoxelMeshContext context,
            Transform meshTransform,
            Vector3 worldPoint,
            Vector2 aimDir2,
            bool hasAimDir,
            float digRange,
            float digConeAngle,
            bool digUseConeSelection,
            out float nearestDistance)
        {
            nearestDistance = float.PositiveInfinity;
            if (context == null || context.cells == null || context.vertices == null || context.edges == null || meshTransform == null)
                return -1;

            int nearest = -1;
            float bestDistSq = float.MaxValue;
            var cells = context.cells;
            var verts = context.vertices;
            float maxRange = Mathf.Max(0.01f, digRange);
            float maxRangeSq = maxRange * maxRange;
            float cosHalfAngle = Mathf.Cos(Mathf.Deg2Rad * Mathf.Clamp(digConeAngle, 1f, 180f) * 0.5f);
            bool useCone = digUseConeSelection && hasAimDir;
            if (context.triangleSpatialHash2D != null)
            {
                Vector3 localPoint = meshTransform.InverseTransformPoint(worldPoint);
                Vector3 scale = meshTransform.lossyScale;
                float minAbsScale = Mathf.Min(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
                if (minAbsScale < 0.0001f)
                    minAbsScale = 1f;
                float localQueryRadius = maxRange / minAbsScale;

                context.triangleSpatialHash2D.QueryCircle(
                    new Vector2(localPoint.x, localPoint.y),
                    localQueryRadius,
                    digCandidateTriangles);

                for (int idx = 0; idx < digCandidateTriangles.Count; idx++)
                    EvaluateTriangle(digCandidateTriangles[idx]);
            }
            else
            {
                for (int i = 0; i < cells.Length; i++)
                    EvaluateTriangle(i);
            }

            nearestDistance = nearest >= 0 ? Mathf.Sqrt(bestDistSq) : float.PositiveInfinity;
            return nearest;

            void EvaluateTriangle(int i)
            {
                if (i < 0 || i >= cells.Length)
                    return;

                TriangleCell c = cells[i];
                if (!c.alive)
                    return;
                if (!IsTriangleDiggable(context, i))
                    return;

                Vector3 center3 = (verts[c.v0] + verts[c.v1] + verts[c.v2]) / 3f;
                Vector3 worldCenter = meshTransform.TransformPoint(center3);
                Vector2 toTri2 = new Vector2(worldCenter.x - worldPoint.x, worldCenter.y - worldPoint.y);
                float distSq = toTri2.sqrMagnitude;
                if (distSq > maxRangeSq || distSq <= 0.0000001f)
                    return;

                if (useCone)
                {
                    Vector2 toTriDir = toTri2 / Mathf.Sqrt(distSq);
                    float dot = Vector2.Dot(aimDir2, toTriDir);
                    if (dot < cosHalfAngle)
                        return;

                    float anglePenalty = 1f + (1f - dot) * 0.6f;
                    distSq *= anglePenalty;
                }

                if (distSq >= bestDistSq)
                    return;

                bestDistSq = distSq;
                nearest = i;
            }
        }

        public static bool IsTriangleDiggable(TriVoxelMeshContext context, int triId)
        {
            if (context == null || context.cells == null || context.edges == null)
                return false;
            if (triId < 0 || triId >= context.cells.Length)
                return false;

            TriangleCell c = context.cells[triId];
            if (!c.alive || c.anchored)
                return false;
            if (!TriMaterialProfileUtil.IsDiggable(context.tuning, c.materialId))
                return false;

            int intactConnectedSides = 0;
            for (int i = 0; i < c.incidentEdges.Count; i++)
            {
                int edgeId = c.incidentEdges[i];
                if (edgeId < 0 || edgeId >= context.edges.Count)
                    continue;

                EdgeConnection edge = context.edges[edgeId];
                if (edge.broken)
                    continue;
                if (edge.tB < 0)
                    continue;

                int otherTri = edge.tA == triId ? edge.tB : edge.tA;
                if (otherTri < 0 || otherTri >= context.cells.Length)
                    continue;
                if (!context.cells[otherTri].alive)
                    continue;

                intactConnectedSides++;
                if (intactConnectedSides >= 3)
                    return false;
            }

            return true;
        }
    }
}