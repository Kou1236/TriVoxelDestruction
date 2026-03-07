using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public sealed class TriInkEdgeOutlineMeshBuilder
    {
        const float PositionQuantize = 1024f;

        struct EdgeKey
        {
            public readonly ulong p0;
            public readonly ulong p1;

            public EdgeKey(ulong a, ulong b)
            {
                if (a <= b)
                {
                    p0 = a;
                    p1 = b;
                }
                else
                {
                    p0 = b;
                    p1 = a;
                }
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((int)p0 * 397) ^ (int)(p0 >> 32) ^ (int)p1 ^ (int)(p1 >> 32);
                }
            }

            public override bool Equals(object obj)
            {
                if (!(obj is EdgeKey))
                    return false;

                EdgeKey other = (EdgeKey)obj;
                return p0 == other.p0 && p1 == other.p1;
            }
        }

        struct EdgeAggregate
        {
            public Vector3 start;
            public Vector3 end;
            public Vector3 centroid;
            public int count;
        }

        readonly List<Vector3> vertices = new List<Vector3>(4096);
        readonly List<Vector2> uv = new List<Vector2>(4096);
        readonly List<int> indices = new List<int>(6144);
        readonly Dictionary<EdgeKey, EdgeAggregate> boundaryMap = new Dictionary<EdgeKey, EdgeAggregate>(4096);

        public int Build(
            Mesh targetMesh,
            TriangleCell[] cells,
            List<EdgeConnection> edges,
            Vector3[] sourceVertices,
            float outlineWidth,
            float depthOffset)
        {
            if (!targetMesh)
                return 0;

            vertices.Clear();
            uv.Clear();
            indices.Clear();
            boundaryMap.Clear();

            if (cells == null || sourceVertices == null || sourceVertices.Length == 0)
            {
                targetMesh.Clear();
                return 0;
            }

            float safeWidth = Mathf.Max(0.0001f, outlineWidth);
            float uCursor = 0f;
            Vector3 zOffset = new Vector3(0f, 0f, depthOffset);

            for (int i = 0; i < cells.Length; i++)
            {
                TriangleCell tri = cells[i];
                if (tri == null || !tri.alive)
                    continue;

                if (!IsValidVertexIndex(tri.v0, sourceVertices.Length) ||
                    !IsValidVertexIndex(tri.v1, sourceVertices.Length) ||
                    !IsValidVertexIndex(tri.v2, sourceVertices.Length))
                    continue;

                Vector3 a = sourceVertices[tri.v0];
                Vector3 b = sourceVertices[tri.v1];
                Vector3 c = sourceVertices[tri.v2];
                Vector3 centroid = (a + b + c) / 3f;

                AccumulateEdge(a, b, centroid);
                AccumulateEdge(b, c, centroid);
                AccumulateEdge(c, a, centroid);
            }

            foreach (KeyValuePair<EdgeKey, EdgeAggregate> kv in boundaryMap)
            {
                EdgeAggregate edge = kv.Value;
                if (edge.count != 1)
                    continue;

                Vector3 a = edge.start;
                Vector3 b = edge.end;
                Vector2 edgeDir = new Vector2(b.x - a.x, b.y - a.y);
                float edgeLength = edgeDir.magnitude;
                if (edgeLength <= 0.0001f)
                    continue;

                Vector3 mid = (a + b) * 0.5f;
                Vector2 outward = new Vector2(mid.x - edge.centroid.x, mid.y - edge.centroid.y);
                if (outward.sqrMagnitude <= 0.000001f)
                    outward = new Vector2(edgeDir.y, -edgeDir.x);
                outward.Normalize();

                Vector3 edgeOffset = new Vector3(outward.x * safeWidth, outward.y * safeWidth, 0f);

                Vector3 innerA = a + zOffset;
                Vector3 innerB = b + zOffset;
                Vector3 outerB = b + edgeOffset + zOffset;
                Vector3 outerA = a + edgeOffset + zOffset;

                float u0 = uCursor;
                float u1 = uCursor + edgeLength;
                uCursor = u1;

                AddQuad(innerA, innerB, outerB, outerA, u0, u1);
            }

            targetMesh.Clear();
            if (vertices.Count == 0)
                return 0;

            targetMesh.SetVertices(vertices);
            targetMesh.SetUVs(0, uv);
            targetMesh.SetTriangles(indices, 0, true);
            targetMesh.RecalculateBounds();
            return indices.Count / 3;
        }

        static bool IsValidVertexIndex(int index, int vertexCount)
        {
            return index >= 0 && index < vertexCount;
        }

        void AccumulateEdge(Vector3 start, Vector3 end, Vector3 centroid)
        {
            ulong a = QuantizePoint(start);
            ulong b = QuantizePoint(end);
            EdgeKey key = new EdgeKey(a, b);

            if (boundaryMap.TryGetValue(key, out EdgeAggregate entry))
            {
                entry.count++;
                boundaryMap[key] = entry;
                return;
            }

            boundaryMap[key] = new EdgeAggregate
            {
                start = start,
                end = end,
                centroid = centroid,
                count = 1
            };
        }

        static ulong QuantizePoint(Vector3 point)
        {
            int qx = Mathf.RoundToInt(point.x * PositionQuantize);
            int qy = Mathf.RoundToInt(point.y * PositionQuantize);
            return ((ulong)(uint)qx << 32) | (uint)qy;
        }

        void AddQuad(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, float u0, float u1)
        {
            int baseIndex = vertices.Count;
            vertices.Add(v0);
            vertices.Add(v1);
            vertices.Add(v2);
            vertices.Add(v3);

            uv.Add(new Vector2(u0, 0f));
            uv.Add(new Vector2(u1, 0f));
            uv.Add(new Vector2(u1, 1f));
            uv.Add(new Vector2(u0, 1f));

            indices.Add(baseIndex + 0);
            indices.Add(baseIndex + 1);
            indices.Add(baseIndex + 2);

            indices.Add(baseIndex + 0);
            indices.Add(baseIndex + 2);
            indices.Add(baseIndex + 3);
        }
    }
}