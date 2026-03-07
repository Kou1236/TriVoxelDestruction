using UnityEngine;

namespace TriVoxel.Runtime
{
    public static class TriGeometry2DUtil
    {
        const float Epsilon = 0.000001f;

        public static float DistancePointToTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            if (PointInTriangleInclusive(p, a, b, c))
                return 0f;

            float d0 = DistancePointToSegment(p, a, b);
            float d1 = DistancePointToSegment(p, b, c);
            float d2 = DistancePointToSegment(p, c, a);
            return Mathf.Min(d0, Mathf.Min(d1, d2));
        }

        public static float ExplosionDistanceHybrid(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            if (PointInTriangleInclusive(p, a, b, c))
                return 0f;

            Vector2 center = (a + b + c) / 3f;
            return Vector2.Distance(p, center);
        }

        public static int FindClosestAliveTriangle(
            TriangleCell[] cells,
            Vector3[] verts,
            Vector2 p,
            out float bestDistance)
        {
            bestDistance = float.MaxValue;
            if (cells == null || verts == null)
                return -1;

            int bestId = -1;
            for (int i = 0; i < cells.Length; i++)
            {
                TriangleCell c = cells[i];
                if (!c.alive)
                    continue;

                Vector2 a = new Vector2(verts[c.v0].x, verts[c.v0].y);
                Vector2 b = new Vector2(verts[c.v1].x, verts[c.v1].y);
                Vector2 d = new Vector2(verts[c.v2].x, verts[c.v2].y);
                float dist = DistancePointToTriangle(p, a, b, d);
                if (dist >= bestDistance)
                    continue;

                bestDistance = dist;
                bestId = i;
                if (bestDistance <= Epsilon)
                    break;
            }

            return bestId;
        }

        public static bool PointInTriangleInclusive(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float c1 = Cross(b - a, p - a);
            float c2 = Cross(c - b, p - b);
            float c3 = Cross(a - c, p - c);

            bool hasNeg = c1 < -Epsilon || c2 < -Epsilon || c3 < -Epsilon;
            bool hasPos = c1 > Epsilon || c2 > Epsilon || c3 > Epsilon;
            return !(hasNeg && hasPos);
        }

        public static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq <= Epsilon)
                return Vector2.Distance(p, a);

            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            Vector2 projection = a + ab * t;
            return Vector2.Distance(p, projection);
        }

        static float Cross(Vector2 u, Vector2 v)
        {
            return u.x * v.y - u.y * v.x;
        }
    }
}