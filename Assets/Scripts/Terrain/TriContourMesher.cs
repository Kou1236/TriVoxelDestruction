using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public static class TriContourMesher
    {
        const float DuplicatePointEpsilon = 0.0001f;
        const float CollinearEpsilon = 0.00001f;
        const float ConvexEpsilon = 0.0000001f;
        const float GeometryEpsilon = 0.000001f;

        struct Tri
        {
            public int a;
            public int b;
            public int c;
        }

        struct Edge
        {
            public int a;
            public int b;

            public Edge(int x, int y)
            {
                if (x < y)
                {
                    a = x;
                    b = y;
                }
                else
                {
                    a = y;
                    b = x;
                }
            }
        }

        public static bool TryGenerate(
            IList<Vector2> controlPoints,
            bool closedContour,
            bool useSpline,
            int samplesPerSegment,
            int linearSubdivisionsPerSegment,
            float boundarySnapStep,
            bool useDelaunayFill,
            float interiorPointSpacing,
            int maxInteriorPoints,
            bool clockwiseWinding,
            float meshZ,
            out Vector3[] vertices,
            out int[] triangles,
            out string error)
        {
            vertices = null;
            triangles = null;
            error = null;

            if (controlPoints == null || controlPoints.Count < 3)
            {
                error = "Contour needs at least 3 control points.";
                return false;
            }
            if (!closedContour)
            {
                error = "Contour triangulation requires a closed contour.";
                return false;
            }

            List<Vector2> polygon = BuildPolygon(
                controlPoints,
                closedContour,
                useSpline,
                samplesPerSegment,
                linearSubdivisionsPerSegment);
            if (boundarySnapStep > 0.0001f)
                SnapPolygonToGrid(polygon, boundarySnapStep);
            RemoveNearDuplicates(polygon);

            if (polygon.Count < 3)
            {
                error = "Contour polygon became invalid after simplification.";
                return false;
            }

            if (HasSelfIntersection(polygon))
            {
                error = "Contour is self-intersecting. Please adjust control points.";
                return false;
            }

            List<Vector2> triangulationPoints = new List<Vector2>(polygon);
            int safeMaxInterior = Mathf.Clamp(maxInteriorPoints, 0, 20000);
            if (useDelaunayFill && safeMaxInterior > 0)
            {
                AddInteriorFillPoints(
                    polygon,
                    triangulationPoints,
                    interiorPointSpacing,
                    safeMaxInterior);
            }
            List<int> triangleIndices = new List<int>(triangulationPoints.Count * 3);
            bool triangulated = false;

            if (useDelaunayFill && triangulationPoints.Count >= 4)
            {
                triangulated = DelaunayTriangulate(triangulationPoints, triangleIndices);
                if (triangulated)
                    FilterTrianglesInsidePolygon(triangulationPoints, triangleIndices, polygon);
                triangulated = triangleIndices.Count >= 3;
            }

            if (!triangulated)
            {
                triangulationPoints = new List<Vector2>(polygon);
                triangleIndices.Clear();
                triangulated = EarClipTriangulate(triangulationPoints, triangleIndices);
            }

            if (!triangulated)
            {
                error = "Triangulation failed. Try simplifying the contour shape.";
                return false;
            }

            if (clockwiseWinding)
                FlipTriangleWinding(triangleIndices);

            vertices = new Vector3[triangulationPoints.Count];
            for (int i = 0; i < triangulationPoints.Count; i++)
                vertices[i] = new Vector3(triangulationPoints[i].x, triangulationPoints[i].y, meshZ);

            triangles = triangleIndices.ToArray();
            return true;
        }

        static List<Vector2> BuildPolygon(
            IList<Vector2> controlPoints,
            bool closedContour,
            bool useSpline,
            int samplesPerSegment,
            int linearSubdivisionsPerSegment)
        {
            int count = controlPoints.Count;
            int steps = Mathf.Max(1, samplesPerSegment);
            List<Vector2> points = new List<Vector2>(count * Mathf.Max(2, steps));

            if (!useSpline || count < 4)
            {
                int subdiv = Mathf.Max(1, linearSubdivisionsPerSegment);
                if (closedContour)
                {
                    for (int i = 0; i < count; i++)
                    {
                        Vector2 a = controlPoints[i];
                        Vector2 b = controlPoints[WrapIndex(i + 1, count)];
                        points.Add(a);
                        for (int s = 1; s < subdiv; s++)
                        {
                            float t = s / (float)subdiv;
                            points.Add(Vector2.Lerp(a, b, t));
                        }
                    }
                }
                else
                {
                    points.Add(controlPoints[0]);
                    for (int i = 0; i < count - 1; i++)
                    {
                        Vector2 a = controlPoints[i];
                        Vector2 b = controlPoints[i + 1];
                        for (int s = 1; s < subdiv; s++)
                        {
                            float t = s / (float)subdiv;
                            points.Add(Vector2.Lerp(a, b, t));
                        }
                        points.Add(b);
                    }
                }
                return points;
            }

            if (closedContour)
            {
                for (int i = 0; i < count; i++)
                {
                    Vector2 p0 = controlPoints[WrapIndex(i - 1, count)];
                    Vector2 p1 = controlPoints[i];
                    Vector2 p2 = controlPoints[WrapIndex(i + 1, count)];
                    Vector2 p3 = controlPoints[WrapIndex(i + 2, count)];

                    for (int s = 0; s < steps; s++)
                    {
                        if (i > 0 && s == 0)
                            continue;
                        float t = s / (float)steps;
                        points.Add(CatmullRom(p0, p1, p2, p3, t));
                    }
                }

                return points;
            }

            for (int i = 0; i < count - 1; i++)
            {
                Vector2 p0 = controlPoints[Mathf.Max(i - 1, 0)];
                Vector2 p1 = controlPoints[i];
                Vector2 p2 = controlPoints[i + 1];
                Vector2 p3 = controlPoints[Mathf.Min(i + 2, count - 1)];

                for (int s = 0; s < steps; s++)
                {
                    if (i > 0 && s == 0)
                        continue;
                    float t = s / (float)steps;
                    points.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }

            points.Add(controlPoints[count - 1]);
            return points;
        }

        static void SnapPolygonToGrid(List<Vector2> polygon, float step)
        {
            if (polygon == null || polygon.Count == 0 || step <= 0.0001f)
                return;

            float inv = 1f / step;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 p = polygon[i];
                p.x = Mathf.Round(p.x * inv) / inv;
                p.y = Mathf.Round(p.y * inv) / inv;
                polygon[i] = p;
            }
        }

        static void AddInteriorFillPoints(
            List<Vector2> polygon,
            List<Vector2> points,
            float spacing,
            int maxInteriorPoints)
        {
            if (polygon == null || points == null || polygon.Count < 3 || maxInteriorPoints <= 0)
                return;

            Bounds2D b = ComputeBounds(polygon);
            float autoSpacing = EstimateAutoSpacing(polygon, b);
            float step = spacing > 0.001f ? spacing : autoSpacing;
            step = Mathf.Max(0.05f, step);

            int added = 0;
            int seed = 17;
            float minDistance = step * 0.65f;
            float boundaryClearance = step * 0.2f;
            int maxAttempts = Mathf.Max(256, maxInteriorPoints * 16);
            int attempts = 0;
            float cellSize = Mathf.Max(0.01f, minDistance);
            Dictionary<long, List<Vector2>> spatial = new Dictionary<long, List<Vector2>>(points.Count * 2 + 16);

            for (int i = 0; i < points.Count; i++)
                InsertPoint(spatial, points[i], cellSize);

            for (float y = b.minY + step * 0.5f; y <= b.maxY - step * 0.5f; y += step)
            {
                for (float x = b.minX + step * 0.5f; x <= b.maxX - step * 0.5f; x += step)
                {
                    if (added >= maxInteriorPoints || attempts >= maxAttempts)
                        return;

                    attempts++;

                    float jx = Hash01(seed++, x, y) - 0.5f;
                    float jy = Hash01(seed++, y, x) - 0.5f;
                    Vector2 p = new Vector2(x + jx * step * 0.4f, y + jy * step * 0.4f);

                    if (!PointInPolygonInclusive(p, polygon))
                        continue;
                    if (DistanceToPolygonEdges(p, polygon) < boundaryClearance)
                        continue;
                    if (HasNearbyPointSpatial(spatial, p, minDistance, cellSize))
                        continue;

                    points.Add(p);
                    InsertPoint(spatial, p, cellSize);
                    added++;
                }
            }
        }

        static void InsertPoint(Dictionary<long, List<Vector2>> spatial, Vector2 p, float cellSize)
        {
            int cx = Mathf.FloorToInt(p.x / cellSize);
            int cy = Mathf.FloorToInt(p.y / cellSize);
            long key = CellKey(cx, cy);
            List<Vector2> bucket;
            if (!spatial.TryGetValue(key, out bucket))
            {
                bucket = new List<Vector2>(8);
                spatial[key] = bucket;
            }

            bucket.Add(p);
        }

        static bool HasNearbyPointSpatial(
            Dictionary<long, List<Vector2>> spatial,
            Vector2 p,
            float minDistance,
            float cellSize)
        {
            float minSq = minDistance * minDistance;
            int cx = Mathf.FloorToInt(p.x / cellSize);
            int cy = Mathf.FloorToInt(p.y / cellSize);

            for (int y = cy - 1; y <= cy + 1; y++)
            {
                for (int x = cx - 1; x <= cx + 1; x++)
                {
                    List<Vector2> bucket;
                    if (!spatial.TryGetValue(CellKey(x, y), out bucket))
                        continue;

                    for (int i = 0; i < bucket.Count; i++)
                    {
                        if ((bucket[i] - p).sqrMagnitude < minSq)
                            return true;
                    }
                }
            }

            return false;
        }

        static long CellKey(int x, int y)
        {
            return ((long)x << 32) ^ (uint)y;
        }

        static float EstimateAutoSpacing(List<Vector2> polygon, Bounds2D b)
        {
            float perimeter = 0f;
            for (int i = 0; i < polygon.Count; i++)
            {
                int next = WrapIndex(i + 1, polygon.Count);
                perimeter += Vector2.Distance(polygon[i], polygon[next]);
            }

            float avgEdge = perimeter / Mathf.Max(1, polygon.Count);
            float diag = Mathf.Sqrt((b.maxX - b.minX) * (b.maxX - b.minX) + (b.maxY - b.minY) * (b.maxY - b.minY));
            float spacing = Mathf.Max(avgEdge * 1.6f, diag / 48f);
            return Mathf.Clamp(spacing, 0.08f, 4f);
        }

        struct Bounds2D
        {
            public float minX;
            public float minY;
            public float maxX;
            public float maxY;
        }

        static Bounds2D ComputeBounds(List<Vector2> points)
        {
            Bounds2D b = new Bounds2D
            {
                minX = float.MaxValue,
                minY = float.MaxValue,
                maxX = float.MinValue,
                maxY = float.MinValue
            };

            for (int i = 0; i < points.Count; i++)
            {
                Vector2 p = points[i];
                if (p.x < b.minX) b.minX = p.x;
                if (p.y < b.minY) b.minY = p.y;
                if (p.x > b.maxX) b.maxX = p.x;
                if (p.y > b.maxY) b.maxY = p.y;
            }

            return b;
        }

        static float DistanceToPolygonEdges(Vector2 p, List<Vector2> polygon)
        {
            float best = float.MaxValue;
            for (int i = 0; i < polygon.Count; i++)
            {
                int next = WrapIndex(i + 1, polygon.Count);
                float d = DistancePointToSegment(p, polygon[i], polygon[next]);
                if (d < best) best = d;
            }

            return best;
        }

        static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq <= GeometryEpsilon)
                return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            Vector2 proj = a + ab * t;
            return Vector2.Distance(p, proj);
        }

        static float Hash01(int seed, float x, float y)
        {
            int hx = Mathf.RoundToInt(x * 997f);
            int hy = Mathf.RoundToInt(y * 991f);
            int h = seed * 73856093 ^ hx * 19349663 ^ hy * 83492791;
            h = (h << 13) ^ h;
            int n = (h * (h * h * 15731 + 789221) + 1376312589) & 0x7fffffff;
            return n / 2147483647f;
        }

        static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        static void RemoveNearDuplicates(List<Vector2> points)
        {
            if (points == null || points.Count < 2)
                return;

            float epsSq = DuplicatePointEpsilon * DuplicatePointEpsilon;
            for (int i = points.Count - 1; i >= 1; i--)
            {
                if ((points[i] - points[i - 1]).sqrMagnitude <= epsSq)
                    points.RemoveAt(i);
            }

            if (points.Count >= 2 && (points[0] - points[points.Count - 1]).sqrMagnitude <= epsSq)
                points.RemoveAt(points.Count - 1);
        }

        static void RemoveCollinearPoints(List<Vector2> points)
        {
            if (points == null || points.Count < 4)
                return;

            bool changed = true;
            while (changed && points.Count >= 4)
            {
                changed = false;
                for (int i = 0; i < points.Count; i++)
                {
                    int prev = WrapIndex(i - 1, points.Count);
                    int next = WrapIndex(i + 1, points.Count);
                    Vector2 a = points[prev];
                    Vector2 b = points[i];
                    Vector2 c = points[next];
                    float area2 = Cross(b - a, c - b);
                    if (Mathf.Abs(area2) > CollinearEpsilon)
                        continue;

                    points.RemoveAt(i);
                    changed = true;
                    break;
                }
            }
        }

        static bool HasSelfIntersection(List<Vector2> points)
        {
            if (points == null || points.Count < 4)
                return false;

            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                int i2 = WrapIndex(i + 1, n);
                Vector2 a1 = points[i];
                Vector2 a2 = points[i2];

                for (int j = i + 1; j < n; j++)
                {
                    int j2 = WrapIndex(j + 1, n);
                    if (i == j || i2 == j || j2 == i)
                        continue;

                    Vector2 b1 = points[j];
                    Vector2 b2 = points[j2];
                    if (SegmentsIntersect(a1, a2, b1, b2))
                        return true;
                }
            }

            return false;
        }

        static bool SegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
        {
            float o1 = Orientation(p1, p2, q1);
            float o2 = Orientation(p1, p2, q2);
            float o3 = Orientation(q1, q2, p1);
            float o4 = Orientation(q1, q2, p2);
            return o1 * o2 < 0f && o3 * o4 < 0f;
        }

        static bool SegmentsProperlyIntersect(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
        {
            if (PointOnSegment(p1, q1, q2) || PointOnSegment(p2, q1, q2) ||
                PointOnSegment(q1, p1, p2) || PointOnSegment(q2, p1, p2))
                return false;

            float o1 = Orientation(p1, p2, q1);
            float o2 = Orientation(p1, p2, q2);
            float o3 = Orientation(q1, q2, p1);
            float o4 = Orientation(q1, q2, p2);
            return o1 * o2 < -GeometryEpsilon && o3 * o4 < -GeometryEpsilon;
        }

        static float Orientation(Vector2 a, Vector2 b, Vector2 c)
        {
            return Cross(b - a, c - a);
        }

        static bool EarClipTriangulate(List<Vector2> points, List<int> outTriangles)
        {
            outTriangles.Clear();
            if (points == null || points.Count < 3)
                return false;

            if (SignedArea(points) < 0f)
                points.Reverse();

            List<int> poly = new List<int>(points.Count);
            for (int i = 0; i < points.Count; i++)
                poly.Add(i);

            int guard = 0;
            int maxGuard = points.Count * points.Count * 2;

            while (poly.Count > 3 && guard < maxGuard)
            {
                guard++;
                bool earFound = false;

                for (int i = 0; i < poly.Count; i++)
                {
                    int prevId = poly[WrapIndex(i - 1, poly.Count)];
                    int currId = poly[i];
                    int nextId = poly[WrapIndex(i + 1, poly.Count)];

                    Vector2 a = points[prevId];
                    Vector2 b = points[currId];
                    Vector2 c = points[nextId];

                    if (!IsConvex(a, b, c))
                        continue;
                    if (ContainsAnyPoint(points, poly, prevId, currId, nextId, a, b, c))
                        continue;

                    outTriangles.Add(prevId);
                    outTriangles.Add(currId);
                    outTriangles.Add(nextId);
                    poly.RemoveAt(i);
                    earFound = true;
                    break;
                }

                if (!earFound)
                    return false;
            }

            if (poly.Count == 3)
            {
                outTriangles.Add(poly[0]);
                outTriangles.Add(poly[1]);
                outTriangles.Add(poly[2]);
            }

            return outTriangles.Count >= 3;
        }

        static bool DelaunayTriangulate(List<Vector2> points, List<int> outTriangles)
        {
            outTriangles.Clear();
            if (points == null || points.Count < 3)
                return false;

            int originalCount = points.Count;
            List<Vector2> work = new List<Vector2>(points.Count + 3);
            work.AddRange(points);

            Bounds2D b = ComputeBounds(points);
            float dx = b.maxX - b.minX;
            float dy = b.maxY - b.minY;
            float dmax = Mathf.Max(dx, dy);
            float cx = (b.minX + b.maxX) * 0.5f;
            float cy = (b.minY + b.maxY) * 0.5f;

            int s0 = work.Count;
            work.Add(new Vector2(cx - 20f * dmax, cy - dmax));
            int s1 = work.Count;
            work.Add(new Vector2(cx, cy + 20f * dmax));
            int s2 = work.Count;
            work.Add(new Vector2(cx + 20f * dmax, cy - dmax));

            List<Tri> tris = new List<Tri>(originalCount * 2 + 8);
            tris.Add(MakeTri(s0, s1, s2, work));

            List<int> bad = new List<int>(64);
            Dictionary<Edge, int> edgeCounts = new Dictionary<Edge, int>(128);

            for (int pIndex = 0; pIndex < originalCount; pIndex++)
            {
                Vector2 p = work[pIndex];
                bad.Clear();
                edgeCounts.Clear();

                for (int t = 0; t < tris.Count; t++)
                {
                    Tri tri = tris[t];
                    if (!PointInCircumcircle(p, work[tri.a], work[tri.b], work[tri.c]))
                        continue;

                    bad.Add(t);
                    AddEdge(edgeCounts, new Edge(tri.a, tri.b));
                    AddEdge(edgeCounts, new Edge(tri.b, tri.c));
                    AddEdge(edgeCounts, new Edge(tri.c, tri.a));
                }

                for (int i = bad.Count - 1; i >= 0; i--)
                    tris.RemoveAt(bad[i]);

                foreach (KeyValuePair<Edge, int> kv in edgeCounts)
                {
                    if (kv.Value != 1)
                        continue;

                    Edge e = kv.Key;
                    tris.Add(MakeTri(e.a, e.b, pIndex, work));
                }
            }

            for (int i = 0; i < tris.Count; i++)
            {
                Tri t = tris[i];
                if (t.a >= originalCount || t.b >= originalCount || t.c >= originalCount)
                    continue;

                outTriangles.Add(t.a);
                outTriangles.Add(t.b);
                outTriangles.Add(t.c);
            }

            return outTriangles.Count >= 3;
        }

        static void AddEdge(Dictionary<Edge, int> map, Edge e)
        {
            int count;
            map.TryGetValue(e, out count);
            map[e] = count + 1;
        }

        static Tri MakeTri(int a, int b, int c, List<Vector2> points)
        {
            if (Cross(points[b] - points[a], points[c] - points[a]) < 0f)
            {
                int t = b;
                b = c;
                c = t;
            }

            return new Tri { a = a, b = b, c = c };
        }

        static bool PointInCircumcircle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float ax = a.x - p.x;
            float ay = a.y - p.y;
            float bx = b.x - p.x;
            float by = b.y - p.y;
            float cx = c.x - p.x;
            float cy = c.y - p.y;

            float det =
                (ax * ax + ay * ay) * (bx * cy - cx * by) -
                (bx * bx + by * by) * (ax * cy - cx * ay) +
                (cx * cx + cy * cy) * (ax * by - bx * ay);
            return det > GeometryEpsilon;
        }

        static void FilterTrianglesInsidePolygon(List<Vector2> points, List<int> triangles, List<Vector2> polygon)
        {
            if (triangles == null || triangles.Count < 3)
                return;

            List<int> filtered = new List<int>(triangles.Count);
            for (int i = 0; i + 2 < triangles.Count; i += 3)
            {
                int ia = triangles[i];
                int ib = triangles[i + 1];
                int ic = triangles[i + 2];
                Vector2 a = points[ia];
                Vector2 b = points[ib];
                Vector2 c = points[ic];

                Vector2 centroid = (a + b + c) / 3f;
                if (!PointInPolygonInclusive(centroid, polygon))
                    continue;

                if (!TriangleEdgesStayInsidePolygon(a, b, c, polygon))
                    continue;

                filtered.Add(ia);
                filtered.Add(ib);
                filtered.Add(ic);
            }

            triangles.Clear();
            triangles.AddRange(filtered);
        }

        static bool TriangleEdgesStayInsidePolygon(Vector2 a, Vector2 b, Vector2 c, List<Vector2> polygon)
        {
            return EdgeStaysInsidePolygon(a, b, polygon) &&
                   EdgeStaysInsidePolygon(b, c, polygon) &&
                   EdgeStaysInsidePolygon(c, a, polygon);
        }

        static bool EdgeStaysInsidePolygon(Vector2 a, Vector2 b, List<Vector2> polygon)
        {
            Vector2 mid = (a + b) * 0.5f;
            if (!PointInPolygonInclusive(mid, polygon))
                return false;

            for (int i = 0; i < polygon.Count; i++)
            {
                int next = WrapIndex(i + 1, polygon.Count);
                Vector2 p0 = polygon[i];
                Vector2 p1 = polygon[next];
                if (SegmentsProperlyIntersect(a, b, p0, p1))
                    return false;
            }

            return true;
        }

        static bool IsConvex(Vector2 a, Vector2 b, Vector2 c)
        {
            return Cross(b - a, c - b) > ConvexEpsilon;
        }

        static bool ContainsAnyPoint(
            List<Vector2> points,
            List<int> poly,
            int prevId,
            int currId,
            int nextId,
            Vector2 a,
            Vector2 b,
            Vector2 c)
        {
            for (int i = 0; i < poly.Count; i++)
            {
                int id = poly[i];
                if (id == prevId || id == currId || id == nextId)
                    continue;
                if (PointInTriangle(points[id], a, b, c))
                    return true;
            }

            return false;
        }

        static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float c1 = Cross(b - a, p - a);
            float c2 = Cross(c - b, p - b);
            float c3 = Cross(a - c, p - c);
            return c1 >= -ConvexEpsilon && c2 >= -ConvexEpsilon && c3 >= -ConvexEpsilon;
        }

        static bool PointInPolygonInclusive(Vector2 p, List<Vector2> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[j];
                if (PointOnSegment(p, a, b))
                    return true;

                float denom = b.y - a.y;
                if (Mathf.Abs(denom) < GeometryEpsilon)
                    denom = denom >= 0f ? GeometryEpsilon : -GeometryEpsilon;
                bool intersect = ((a.y > p.y) != (b.y > p.y)) &&
                                 (p.x < (b.x - a.x) * (p.y - a.y) / denom + a.x);
                if (intersect)
                    inside = !inside;
            }

            return inside;
        }

        static bool PointOnSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            float cross = Cross(b - a, p - a);
            if (Mathf.Abs(cross) > GeometryEpsilon)
                return false;

            float dot = Vector2.Dot(p - a, b - a);
            if (dot < -GeometryEpsilon)
                return false;

            float lenSq = (b - a).sqrMagnitude;
            if (dot - lenSq > GeometryEpsilon)
                return false;

            return true;
        }

        static void FlipTriangleWinding(List<int> triangles)
        {
            for (int i = 0; i + 2 < triangles.Count; i += 3)
            {
                int t = triangles[i + 1];
                triangles[i + 1] = triangles[i + 2];
                triangles[i + 2] = t;
            }
        }

        static float SignedArea(List<Vector2> points)
        {
            float area = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                int next = WrapIndex(i + 1, points.Count);
                area += points[i].x * points[next].y - points[next].x * points[i].y;
            }
            return area * 0.5f;
        }

        static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }

        static int WrapIndex(int i, int count)
        {
            if (count <= 0)
                return 0;
            int mod = i % count;
            return mod < 0 ? mod + count : mod;
        }
    }
}