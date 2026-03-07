using UnityEngine;

namespace TriVoxel.Runtime.Application.Destruction
{
    public readonly struct TriCollapseChunkGeometry
    {
        public TriCollapseChunkGeometry(
            Mesh mesh,
            Vector3 worldCenter,
            float area,
            Vector3[] localVertices,
            int[] localTriangles)
        {
            Mesh = mesh;
            WorldCenter = worldCenter;
            Area = Mathf.Max(0f, area);
            LocalVertices = localVertices ?? new Vector3[0];
            LocalTriangles = localTriangles ?? new int[0];
        }

        public Mesh Mesh { get; }
        public Vector3 WorldCenter { get; }
        public float Area { get; }
        public Vector3[] LocalVertices { get; }
        public int[] LocalTriangles { get; }
    }
}
