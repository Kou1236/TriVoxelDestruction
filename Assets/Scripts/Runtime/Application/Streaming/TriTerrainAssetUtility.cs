using UnityEngine;

namespace TriVoxel.Runtime.Application.Streaming
{
    public static class TriTerrainAssetUtility
    {
        public static bool HasTerrainAsset(TriTerrainBatchEntry entry)
        {
            return entry != null && entry.HasTerrainAsset;
        }

        public static string ResolveAssetName(Object terrainAssetObject)
        {
            return terrainAssetObject ? terrainAssetObject.name : string.Empty;
        }

        public static int ResolveVertexCount(Object terrainAssetObject)
        {
            ITriTerrainAssetMeshSource meshSource = terrainAssetObject as ITriTerrainAssetMeshSource;
            if (meshSource == null || meshSource.Vertices == null)
                return 0;

            return meshSource.Vertices.Length;
        }

        public static Bounds ComputeLocalBounds(Object terrainAssetObject)
        {
            ITriTerrainAssetMeshSource meshSource = terrainAssetObject as ITriTerrainAssetMeshSource;
            if (meshSource == null || !meshSource.HasMeshData || meshSource.Vertices == null || meshSource.Vertices.Length == 0)
                return new Bounds(Vector3.zero, Vector3.zero);

            Vector3[] vertices = meshSource.Vertices;
            Bounds bounds = new Bounds(vertices[0], Vector3.zero);
            for (int i = 1; i < vertices.Length; i++)
                bounds.Encapsulate(vertices[i]);

            if (bounds.size.z < 0.01f)
                bounds.Expand(new Vector3(0f, 0f, 0.01f));

            return bounds;
        }
    }
}
