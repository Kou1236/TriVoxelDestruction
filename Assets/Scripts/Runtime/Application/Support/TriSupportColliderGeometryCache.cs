using UnityEngine;

namespace TriVoxel.Runtime.Application.Support
{
    public sealed class TriSupportColliderGeometryCache
    {
        bool[] valid;
        Vector2[] p0;
        Vector2[] p1;
        Vector2[] p2;

        public int TriangleCount => valid != null ? valid.Length : 0;

        public void Ensure(TriangleCell[] cells, Vector3[] verts)
        {
            int triCount = cells != null ? cells.Length : 0;
            if (triCount <= 0 || verts == null)
            {
                valid = null;
                p0 = null;
                p1 = null;
                p2 = null;
                return;
            }

            if (valid != null && valid.Length == triCount)
                return;

            valid = new bool[triCount];
            p0 = new Vector2[triCount];
            p1 = new Vector2[triCount];
            p2 = new Vector2[triCount];

            for (int i = 0; i < triCount; i++)
            {
                TriangleCell cell = cells[i];
                if (cell == null)
                    continue;
                if (cell.v0 < 0 || cell.v0 >= verts.Length || cell.v1 < 0 || cell.v1 >= verts.Length || cell.v2 < 0 || cell.v2 >= verts.Length)
                    continue;

                Vector2 a = new Vector2(verts[cell.v0].x, verts[cell.v0].y);
                Vector2 b = new Vector2(verts[cell.v1].x, verts[cell.v1].y);
                Vector2 c = new Vector2(verts[cell.v2].x, verts[cell.v2].y);

                float area2 = SignedArea(a, b, c);
                if (Mathf.Abs(area2) <= 0.000001f)
                    continue;

                if (area2 < 0f)
                {
                    Vector2 t = b;
                    b = c;
                    c = t;
                }

                valid[i] = true;
                p0[i] = a;
                p1[i] = b;
                p2[i] = c;
            }
        }

        public bool IsValid(int triangleId)
        {
            return valid != null && triangleId >= 0 && triangleId < valid.Length && valid[triangleId];
        }

        public bool TryFillTrianglePath(int triangleId, Vector2[] target)
        {
            if (target == null || target.Length < 3 || !IsValid(triangleId))
                return false;

            target[0] = p0[triangleId];
            target[1] = p1[triangleId];
            target[2] = p2[triangleId];
            return true;
        }

        public bool TryGetTrianglePoints(int triangleId, out Vector2 a, out Vector2 b, out Vector2 c)
        {
            a = Vector2.zero;
            b = Vector2.zero;
            c = Vector2.zero;
            if (!IsValid(triangleId))
                return false;

            a = p0[triangleId];
            b = p1[triangleId];
            c = p2[triangleId];
            return true;
        }

        public Vector2 GetCollapsedPoint(int triangleId)
        {
            if (!IsValid(triangleId))
                return Vector2.zero;

            return p0[triangleId];
        }

        static float SignedArea(Vector2 a, Vector2 b, Vector2 c)
        {
            return (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
        }
    }
}
