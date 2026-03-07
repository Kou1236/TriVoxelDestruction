using System;
using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime.Application.Destruction
{
    public static class TriDetachedChunkComponentResolver
    {
        public static int BuildAliveComponents(
            TriangleCell[] cells,
            Vector3[] vertices,
            Func<int, int, bool> hasIntactEdgeBetween,
            List<List<int>> components,
            List<float> componentAreas)
        {
            if (components == null || componentAreas == null)
                return 0;

            components.Clear();
            componentAreas.Clear();
            if (cells == null || vertices == null || hasIntactEdgeBetween == null)
                return 0;

            int cellCount = cells.Length;
            if (cellCount <= 0)
                return 0;

            var visited = new bool[cellCount];
            var queue = new Queue<int>(Mathf.Max(8, cellCount / 4));

            for (int i = 0; i < cellCount; i++)
            {
                TriangleCell seed = cells[i];
                if (seed == null || !seed.alive || visited[i])
                    continue;

                var component = new List<int>(64);
                float area = 0f;
                visited[i] = true;
                queue.Enqueue(i);

                while (queue.Count > 0)
                {
                    int current = queue.Dequeue();
                    if (current < 0 || current >= cellCount)
                        continue;

                    TriangleCell cell = cells[current];
                    if (cell == null || !cell.alive)
                        continue;

                    component.Add(current);
                    area += ComputeTriangleArea(vertices, cell);

                    if (cell.neighbors == null)
                        continue;

                    for (int n = 0; n < cell.neighbors.Count; n++)
                    {
                        int neighborId = cell.neighbors[n];
                        if (neighborId < 0 || neighborId >= cellCount || visited[neighborId])
                            continue;

                        TriangleCell neighbor = cells[neighborId];
                        if (neighbor == null || !neighbor.alive)
                            continue;
                        if (!hasIntactEdgeBetween(current, neighborId))
                            continue;

                        visited[neighborId] = true;
                        queue.Enqueue(neighborId);
                    }
                }

                if (component.Count <= 0)
                    continue;

                components.Add(component);
                componentAreas.Add(area);
            }

            return components.Count;
        }

        public static int FindKeepIndex(IReadOnlyList<List<int>> components, IReadOnlyList<float> componentAreas)
        {
            if (components == null || componentAreas == null)
                return -1;
            if (components.Count <= 0 || componentAreas.Count != components.Count)
                return -1;

            int keepIndex = 0;
            float keepArea = componentAreas[0];
            int keepCount = components[0] != null ? components[0].Count : 0;
            for (int i = 1; i < components.Count; i++)
            {
                float area = componentAreas[i];
                int count = components[i] != null ? components[i].Count : 0;
                if (area > keepArea + 0.0001f || (Mathf.Abs(area - keepArea) <= 0.0001f && count > keepCount))
                {
                    keepIndex = i;
                    keepArea = area;
                    keepCount = count;
                }
            }

            return keepIndex;
        }

        static float ComputeTriangleArea(Vector3[] vertices, TriangleCell cell)
        {
            if (cell == null ||
                cell.v0 < 0 || cell.v0 >= vertices.Length ||
                cell.v1 < 0 || cell.v1 >= vertices.Length ||
                cell.v2 < 0 || cell.v2 >= vertices.Length)
            {
                return 0f;
            }

            Vector3 a = vertices[cell.v0];
            Vector3 b = vertices[cell.v1];
            Vector3 c = vertices[cell.v2];
            return Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) * 0.5f;
        }
    }
}
