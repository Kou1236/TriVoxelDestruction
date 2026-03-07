using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TriVoxel.Runtime.Application.Destruction
{
    public static class TriCollapseChunkGeometryBuilder
    {
        public static bool TryBuild(
            Transform owner,
            TriVoxelMeshContext context,
            Mesh sourceMesh,
            IReadOnlyList<int> removedTriangles,
            out TriCollapseChunkGeometry geometry)
        {
            geometry = new TriCollapseChunkGeometry(
                null,
                Vector3.zero,
                0f,
                new Vector3[0],
                new int[0]);

            if (owner == null ||
                context == null ||
                context.cells == null ||
                context.vertices == null ||
                removedTriangles == null ||
                removedTriangles.Count <= 0)
            {
                return false;
            }

            TriangleCell[] cells = context.cells;
            Vector3[] sourceVertices = context.vertices;
            Vector2[] sourceUv = sourceMesh != null ? sourceMesh.uv : null;
            bool hasUv = sourceUv != null && sourceUv.Length == sourceVertices.Length;

            var vertexRemap = new Dictionary<int, int>(Mathf.Max(64, removedTriangles.Count / 2));
            var worldVertexBuffer = new List<Vector3>(Mathf.Max(64, removedTriangles.Count));
            List<Vector2> uvBuffer = hasUv ? new List<Vector2>(Mathf.Max(64, removedTriangles.Count)) : null;
            var triangleBuffer = new List<int>(Mathf.Max(96, removedTriangles.Count * 3));
            float area = 0f;

            for (int i = 0; i < removedTriangles.Count; i++)
            {
                int triId = removedTriangles[i];
                if (triId < 0 || triId >= cells.Length)
                    continue;

                TriangleCell cell = cells[triId];
                if (cell == null)
                    continue;

                if (!TryMapWorldVertex(cell.v0, sourceVertices, sourceUv, hasUv, owner, vertexRemap, worldVertexBuffer, uvBuffer, out int a))
                    continue;
                if (!TryMapWorldVertex(cell.v1, sourceVertices, sourceUv, hasUv, owner, vertexRemap, worldVertexBuffer, uvBuffer, out int b))
                    continue;
                if (!TryMapWorldVertex(cell.v2, sourceVertices, sourceUv, hasUv, owner, vertexRemap, worldVertexBuffer, uvBuffer, out int c))
                    continue;

                Vector3 wa = worldVertexBuffer[a];
                Vector3 wb = worldVertexBuffer[b];
                Vector3 wc = worldVertexBuffer[c];
                area += Vector3.Cross(wb - wa, wc - wa).magnitude * 0.5f;

                triangleBuffer.Add(a);
                triangleBuffer.Add(b);
                triangleBuffer.Add(c);
            }

            if (triangleBuffer.Count <= 0 || worldVertexBuffer.Count < 3)
                return false;

            Vector3 worldCenter = Vector3.zero;
            for (int i = 0; i < worldVertexBuffer.Count; i++)
                worldCenter += worldVertexBuffer[i];
            worldCenter /= worldVertexBuffer.Count;

            Vector3[] localVertices = new Vector3[worldVertexBuffer.Count];
            for (int i = 0; i < worldVertexBuffer.Count; i++)
                localVertices[i] = worldVertexBuffer[i] - worldCenter;
            int[] localTriangles = triangleBuffer.ToArray();

            Mesh chunkMesh = new Mesh
            {
                name = $"TriCollapseChunkMesh_{Time.frameCount}"
            };
            if (localVertices.Length > 65535)
                chunkMesh.indexFormat = IndexFormat.UInt32;

            chunkMesh.vertices = localVertices;
            chunkMesh.triangles = localTriangles;
            if (hasUv && uvBuffer != null && uvBuffer.Count == localVertices.Length)
                chunkMesh.SetUVs(0, uvBuffer);
            chunkMesh.RecalculateNormals();
            chunkMesh.RecalculateBounds();

            geometry = new TriCollapseChunkGeometry(
                chunkMesh,
                worldCenter,
                area,
                localVertices,
                localTriangles);
            return true;
        }

        public static bool TryBuildColliderPaths(Vector3[] localVertices, int[] localTriangles, List<Vector2[]> output)
        {
            if (output == null)
                return false;

            output.Clear();
            if (localVertices == null || localTriangles == null)
                return false;

            int triCount = localTriangles.Length / 3;
            if (triCount <= 0)
                return false;

            for (int i = 0; i < triCount; i++)
            {
                int triBase = i * 3;
                Vector2 p0 = ToV2(localVertices[localTriangles[triBase + 0]]);
                Vector2 p1 = ToV2(localVertices[localTriangles[triBase + 1]]);
                Vector2 p2 = ToV2(localVertices[localTriangles[triBase + 2]]);
                float signedArea = (p1.x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (p1.y - p0.y);
                if (Mathf.Abs(signedArea) <= 0.000001f)
                    continue;

                if (signedArea < 0f)
                {
                    Vector2 temp = p1;
                    p1 = p2;
                    p2 = temp;
                }

                output.Add(new[] { p0, p1, p2 });
            }

            return output.Count > 0;
        }

        static bool TryMapWorldVertex(
            int sourceVertexId,
            Vector3[] sourceVertices,
            Vector2[] sourceUv,
            bool hasUv,
            Transform owner,
            Dictionary<int, int> remap,
            List<Vector3> worldVertexBuffer,
            List<Vector2> uvBuffer,
            out int mappedId)
        {
            mappedId = -1;
            if (sourceVertexId < 0 || sourceVertexId >= sourceVertices.Length)
                return false;

            if (remap.TryGetValue(sourceVertexId, out mappedId))
                return true;

            mappedId = worldVertexBuffer.Count;
            remap[sourceVertexId] = mappedId;
            worldVertexBuffer.Add(owner.TransformPoint(sourceVertices[sourceVertexId]));
            if (hasUv && uvBuffer != null)
                uvBuffer.Add(sourceUv[sourceVertexId]);
            return true;
        }

        static Vector2 ToV2(Vector3 value)
        {
            return new Vector2(value.x, value.y);
        }
    }
}
