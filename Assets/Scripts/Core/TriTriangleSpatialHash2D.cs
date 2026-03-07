using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public sealed class TriTriangleSpatialHash2D
    {
        const float MinCellSize = 0.0001f;

        private readonly Dictionary<long, List<int>> buckets = new Dictionary<long, List<int>>(1024);
        private readonly int[] queryMarks;
        private readonly float cellSize;
        private int queryToken = 1;

        public int TriangleCount { get; }
        public float CellSize => cellSize;

        private TriTriangleSpatialHash2D(int triangleCount, float cellSize)
        {
            TriangleCount = Mathf.Max(0, triangleCount);
            this.cellSize = Mathf.Max(MinCellSize, cellSize);
            queryMarks = TriangleCount > 0 ? new int[TriangleCount] : null;
        }

        public static TriTriangleSpatialHash2D Build(TriangleCell[] cells, Vector3[] vertices)
        {
            if (cells == null || vertices == null || cells.Length == 0 || vertices.Length == 0)
                return null;

            float size = EstimateCellSize(cells, vertices);
            var hash = new TriTriangleSpatialHash2D(cells.Length, size);
            hash.BuildBuckets(cells, vertices);
            return hash;
        }

        public void QueryCircle(Vector2 center, float radius, List<int> results)
        {
            if (results == null)
                return;

            float r = Mathf.Max(0f, radius);
            QueryAabb(center.x - r, center.y - r, center.x + r, center.y + r, results);
        }

        public void QueryAabb(float minX, float minY, float maxX, float maxY, List<int> results)
        {
            if (results == null)
                return;

            results.Clear();
            if (TriangleCount <= 0 || queryMarks == null || buckets.Count == 0)
                return;

            int token = NextQueryToken();
            int ix0 = Mathf.FloorToInt(minX / cellSize);
            int iy0 = Mathf.FloorToInt(minY / cellSize);
            int ix1 = Mathf.FloorToInt(maxX / cellSize);
            int iy1 = Mathf.FloorToInt(maxY / cellSize);

            for (int iy = iy0; iy <= iy1; iy++)
            {
                for (int ix = ix0; ix <= ix1; ix++)
                {
                    if (!buckets.TryGetValue(CellKey(ix, iy), out List<int> bucket))
                        continue;

                    for (int i = 0; i < bucket.Count; i++)
                    {
                        int triId = bucket[i];
                        if (triId < 0 || triId >= TriangleCount)
                            continue;
                        if (queryMarks[triId] == token)
                            continue;

                        queryMarks[triId] = token;
                        results.Add(triId);
                    }
                }
            }
        }

        void BuildBuckets(TriangleCell[] cells, Vector3[] vertices)
        {
            buckets.Clear();
            for (int triId = 0; triId < cells.Length; triId++)
            {
                TriangleCell c = cells[triId];
                if (c == null)
                    continue;
                if (c.v0 < 0 || c.v0 >= vertices.Length || c.v1 < 0 || c.v1 >= vertices.Length || c.v2 < 0 || c.v2 >= vertices.Length)
                    continue;

                Vector3 av = vertices[c.v0];
                Vector3 bv = vertices[c.v1];
                Vector3 cv = vertices[c.v2];
                float minX = Mathf.Min(av.x, Mathf.Min(bv.x, cv.x));
                float minY = Mathf.Min(av.y, Mathf.Min(bv.y, cv.y));
                float maxX = Mathf.Max(av.x, Mathf.Max(bv.x, cv.x));
                float maxY = Mathf.Max(av.y, Mathf.Max(bv.y, cv.y));

                int ix0 = Mathf.FloorToInt(minX / cellSize);
                int iy0 = Mathf.FloorToInt(minY / cellSize);
                int ix1 = Mathf.FloorToInt(maxX / cellSize);
                int iy1 = Mathf.FloorToInt(maxY / cellSize);

                for (int iy = iy0; iy <= iy1; iy++)
                {
                    for (int ix = ix0; ix <= ix1; ix++)
                    {
                        long key = CellKey(ix, iy);
                        if (!buckets.TryGetValue(key, out List<int> bucket))
                        {
                            bucket = new List<int>(4);
                            buckets[key] = bucket;
                        }

                        bucket.Add(triId);
                    }
                }
            }
        }

        static float EstimateCellSize(TriangleCell[] cells, Vector3[] vertices)
        {
            float totalEdgeLen = 0f;
            int edgeCount = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                TriangleCell c = cells[i];
                if (c == null)
                    continue;
                if (c.v0 < 0 || c.v0 >= vertices.Length || c.v1 < 0 || c.v1 >= vertices.Length || c.v2 < 0 || c.v2 >= vertices.Length)
                    continue;

                Vector3 a = vertices[c.v0];
                Vector3 b = vertices[c.v1];
                Vector3 d = vertices[c.v2];
                totalEdgeLen += Vector2.Distance(new Vector2(a.x, a.y), new Vector2(b.x, b.y));
                totalEdgeLen += Vector2.Distance(new Vector2(b.x, b.y), new Vector2(d.x, d.y));
                totalEdgeLen += Vector2.Distance(new Vector2(d.x, d.y), new Vector2(a.x, a.y));
                edgeCount += 3;
            }

            if (edgeCount > 0)
            {
                float avgEdge = totalEdgeLen / edgeCount;
                if (avgEdge > MinCellSize)
                    return avgEdge * 2f;
            }

            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i];
                minX = Mathf.Min(minX, v.x);
                minY = Mathf.Min(minY, v.y);
                maxX = Mathf.Max(maxX, v.x);
                maxY = Mathf.Max(maxY, v.y);
            }

            float width = Mathf.Max(MinCellSize, maxX - minX);
            float height = Mathf.Max(MinCellSize, maxY - minY);
            float area = width * height;
            float approxCellArea = area / Mathf.Max(1f, cells.Length * 0.5f);
            return Mathf.Max(MinCellSize, Mathf.Sqrt(approxCellArea));
        }

        static long CellKey(int ix, int iy)
        {
            return ((long)(uint)ix << 32) | (uint)iy;
        }

        int NextQueryToken()
        {
            if (queryMarks == null || queryMarks.Length == 0)
                return 1;

            if (queryToken == int.MaxValue)
            {
                System.Array.Clear(queryMarks, 0, queryMarks.Length);
                queryToken = 1;
            }
            else
            {
                queryToken++;
            }

            return queryToken;
        }
    }
}