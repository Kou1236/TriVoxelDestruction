using System.Collections.Generic;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    static class TriSilhouetteContourImporter
    {
        struct IntPoint
        {
            public int x;
            public int y;

            public IntPoint(int px, int py)
            {
                x = px;
                y = py;
            }
        }

        struct Edge
        {
            public IntPoint start;
            public IntPoint end;
        }

        public static bool TryExtractControlPoints(
            Texture2D source,
            float alphaThreshold,
            float pixelsPerUnit,
            float simplifyDistancePixels,
            float maxSegmentLengthPixels,
            bool pickLargestContour,
            bool centerOnImport,
            Vector2 offset,
            bool clockwiseWinding,
            out List<Vector2> controlPoints,
            out string error)
        {
            controlPoints = null;
            error = null;

            if (!source)
            {
                error = "Silhouette texture is null.";
                return false;
            }

            if (!source.isReadable)
            {
                error = "Texture is not readable. Enable Read/Write in the texture import settings.";
                return false;
            }

            int width = source.width;
            int height = source.height;
            if (width <= 0 || height <= 0)
            {
                error = "Texture has invalid size.";
                return false;
            }

            Color32[] pixels = source.GetPixels32();
            if (pixels == null || pixels.Length != width * height)
            {
                error = "Failed to read texture pixels.";
                return false;
            }

            bool[] mask = BuildMask(pixels, width, height, alphaThreshold);
            if (!HasAnyFilled(mask))
            {
                error = "No opaque silhouette pixels found above the alpha threshold.";
                return false;
            }

            List<List<IntPoint>> loops = BuildBoundaryLoops(mask, width, height);
            if (loops == null || loops.Count == 0)
            {
                error = "Failed to extract a closed contour from the silhouette.";
                return false;
            }

            List<IntPoint> selectedLoop = SelectLoop(loops, pickLargestContour);
            if (selectedLoop == null || selectedLoop.Count < 3)
            {
                error = "The extracted contour is too small.";
                return false;
            }

            controlPoints = ConvertLoopToLocalPoints(
                selectedLoop,
                width,
                height,
                Mathf.Max(1f, pixelsPerUnit),
                centerOnImport,
                offset);

            controlPoints = SimplifyClosedContour(controlPoints, Mathf.Max(0f, simplifyDistancePixels) / Mathf.Max(1f, pixelsPerUnit));
            controlPoints = ResampleLongEdges(
                controlPoints,
                Mathf.Max(0f, maxSegmentLengthPixels) / Mathf.Max(1f, pixelsPerUnit));
            if (controlPoints == null || controlPoints.Count < 3)
            {
                error = "Contour simplification removed too many points.";
                return false;
            }

            EnsureWinding(controlPoints, clockwiseWinding);
            return true;
        }

        static bool[] BuildMask(Color32[] pixels, int width, int height, float alphaThreshold)
        {
            bool[] mask = new bool[pixels.Length];
            byte alphaByte = (byte)Mathf.Clamp(Mathf.RoundToInt(alphaThreshold * 255f), 0, 255);
            for (int i = 0; i < pixels.Length; i++)
                mask[i] = pixels[i].a >= alphaByte;

            return mask;
        }

        static bool HasAnyFilled(bool[] mask)
        {
            for (int i = 0; i < mask.Length; i++)
            {
                if (mask[i])
                    return true;
            }

            return false;
        }

        static List<List<IntPoint>> BuildBoundaryLoops(bool[] mask, int width, int height)
        {
            List<Edge> edges = new List<Edge>(width * height);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (!mask[y * width + x])
                        continue;

                    if (!IsFilled(mask, width, height, x, y - 1))
                        edges.Add(new Edge { start = new IntPoint(x, y), end = new IntPoint(x + 1, y) });
                    if (!IsFilled(mask, width, height, x + 1, y))
                        edges.Add(new Edge { start = new IntPoint(x + 1, y), end = new IntPoint(x + 1, y + 1) });
                    if (!IsFilled(mask, width, height, x, y + 1))
                        edges.Add(new Edge { start = new IntPoint(x + 1, y + 1), end = new IntPoint(x, y + 1) });
                    if (!IsFilled(mask, width, height, x - 1, y))
                        edges.Add(new Edge { start = new IntPoint(x, y + 1), end = new IntPoint(x, y) });
                }
            }

            if (edges.Count == 0)
                return null;

            Dictionary<long, List<int>> outgoing = new Dictionary<long, List<int>>(edges.Count);
            for (int i = 0; i < edges.Count; i++)
            {
                long key = PackPoint(edges[i].start);
                if (!outgoing.TryGetValue(key, out List<int> list))
                {
                    list = new List<int>(2);
                    outgoing[key] = list;
                }

                list.Add(i);
            }

            bool[] visited = new bool[edges.Count];
            List<List<IntPoint>> loops = new List<List<IntPoint>>(4);
            for (int i = 0; i < edges.Count; i++)
            {
                if (visited[i])
                    continue;

                List<IntPoint> loop = TraceLoop(i, edges, outgoing, visited);
                if (loop != null && loop.Count >= 3)
                    loops.Add(loop);
            }

            return loops;
        }

        static List<IntPoint> TraceLoop(int startEdgeIndex, List<Edge> edges, Dictionary<long, List<int>> outgoing, bool[] visited)
        {
            List<IntPoint> loop = new List<IntPoint>(128);
            int edgeIndex = startEdgeIndex;
            IntPoint firstPoint = edges[edgeIndex].start;
            IntPoint currentPoint = firstPoint;
            int safety = 0;
            int safetyCap = Mathf.Max(16, edges.Count * 2);

            while (safety++ < safetyCap && edgeIndex >= 0 && edgeIndex < edges.Count && !visited[edgeIndex])
            {
                Edge edge = edges[edgeIndex];
                visited[edgeIndex] = true;
                loop.Add(edge.start);
                currentPoint = edge.end;

                if (currentPoint.x == firstPoint.x && currentPoint.y == firstPoint.y)
                    break;

                edgeIndex = FindNextEdge(currentPoint, outgoing, visited);
                if (edgeIndex < 0)
                    return null;
            }

            if (loop.Count >= 2)
            {
                IntPoint last = loop[loop.Count - 1];
                if (last.x == firstPoint.x && last.y == firstPoint.y)
                    loop.RemoveAt(loop.Count - 1);
            }

            return loop;
        }

        static int FindNextEdge(IntPoint start, Dictionary<long, List<int>> outgoing, bool[] visited)
        {
            if (!outgoing.TryGetValue(PackPoint(start), out List<int> list) || list == null)
                return -1;

            for (int i = 0; i < list.Count; i++)
            {
                int edgeIndex = list[i];
                if (edgeIndex >= 0 && edgeIndex < visited.Length && !visited[edgeIndex])
                    return edgeIndex;
            }

            return -1;
        }

        static List<IntPoint> SelectLoop(List<List<IntPoint>> loops, bool pickLargestContour)
        {
            if (loops == null || loops.Count == 0)
                return null;
            if (!pickLargestContour)
                return loops[0];

            List<IntPoint> best = loops[0];
            float bestArea = Mathf.Abs(ComputeSignedArea(best));
            for (int i = 1; i < loops.Count; i++)
            {
                float area = Mathf.Abs(ComputeSignedArea(loops[i]));
                if (area <= bestArea)
                    continue;

                bestArea = area;
                best = loops[i];
            }

            return best;
        }

        static List<Vector2> ConvertLoopToLocalPoints(
            List<IntPoint> loop,
            int width,
            int height,
            float pixelsPerUnit,
            bool centerOnImport,
            Vector2 offset)
        {
            List<Vector2> points = new List<Vector2>(loop.Count);
            float pivotX = centerOnImport ? width * 0.5f : 0f;
            float pivotY = centerOnImport ? height * 0.5f : 0f;
            for (int i = 0; i < loop.Count; i++)
            {
                IntPoint p = loop[i];
                points.Add(new Vector2(
                    (p.x - pivotX) / pixelsPerUnit + offset.x,
                    (p.y - pivotY) / pixelsPerUnit + offset.y));
            }

            return points;
        }

        static List<Vector2> SimplifyClosedContour(List<Vector2> points, float minDistance)
        {
            if (points == null || points.Count < 3 || minDistance <= 0f)
                return points != null ? new List<Vector2>(points) : null;

            List<Vector2> simplified = new List<Vector2>(points.Count);
            simplified.Add(points[0]);

            for (int i = 1; i < points.Count; i++)
            {
                if ((points[i] - simplified[simplified.Count - 1]).sqrMagnitude >= minDistance * minDistance)
                    simplified.Add(points[i]);
            }

            if (simplified.Count >= 2 && (simplified[0] - simplified[simplified.Count - 1]).sqrMagnitude < minDistance * minDistance)
                simplified.RemoveAt(simplified.Count - 1);

            bool removedAny = true;
            float lineTolerance = minDistance * 0.35f;
            while (removedAny && simplified.Count > 3)
            {
                removedAny = false;
                for (int i = 0; i < simplified.Count && simplified.Count > 3; i++)
                {
                    Vector2 prev = simplified[(i - 1 + simplified.Count) % simplified.Count];
                    Vector2 current = simplified[i];
                    Vector2 next = simplified[(i + 1) % simplified.Count];
                    if (DistancePointToSegment(current, prev, next) > lineTolerance)
                        continue;

                    simplified.RemoveAt(i);
                    removedAny = true;
                    i--;
                }
            }

            return simplified;
        }

        static List<Vector2> ResampleLongEdges(List<Vector2> points, float maxSegmentLength)
        {
            if (points == null || points.Count < 3 || maxSegmentLength <= 0f)
                return points != null ? new List<Vector2>(points) : null;

            float maxLenSq = maxSegmentLength * maxSegmentLength;
            List<Vector2> result = new List<Vector2>(points.Count * 2);
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Count];
                result.Add(a);

                float segLenSq = (b - a).sqrMagnitude;
                if (segLenSq <= maxLenSq)
                    continue;

                float segLen = Mathf.Sqrt(segLenSq);
                int inserts = Mathf.Max(1, Mathf.CeilToInt(segLen / maxSegmentLength) - 1);
                for (int s = 1; s <= inserts; s++)
                {
                    float t = s / (float)(inserts + 1);
                    result.Add(Vector2.Lerp(a, b, t));
                }
            }

            return result;
        }

        static void EnsureWinding(List<Vector2> points, bool clockwise)
        {
            if (points == null || points.Count < 3)
                return;

            float signedArea = ComputeSignedArea(points);
            bool isClockwise = signedArea < 0f;
            if (isClockwise == clockwise)
                return;

            points.Reverse();
        }

        static float ComputeSignedArea(List<IntPoint> points)
        {
            if (points == null || points.Count < 3)
                return 0f;

            float area = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                IntPoint a = points[i];
                IntPoint b = points[(i + 1) % points.Count];
                area += (a.x * b.y) - (b.x * a.y);
            }

            return area * 0.5f;
        }

        static float ComputeSignedArea(List<Vector2> points)
        {
            if (points == null || points.Count < 3)
                return 0f;

            float area = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Count];
                area += (a.x * b.y) - (b.x * a.y);
            }

            return area * 0.5f;
        }

        static float DistancePointToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float denom = ab.sqrMagnitude;
            if (denom <= 0.000001f)
                return Vector2.Distance(point, a);

            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / denom);
            Vector2 closest = a + ab * t;
            return Vector2.Distance(point, closest);
        }

        static bool IsFilled(bool[] mask, int width, int height, int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
                return false;

            return mask[y * width + x];
        }

        static long PackPoint(IntPoint p)
        {
            return ((long)(uint)p.x << 32) | (uint)p.y;
        }
    }
}