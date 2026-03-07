using UnityEngine;

namespace TriVoxel.Runtime
{
    public interface ITriTerrainAssetMeshSource
    {
        bool HasMeshData { get; }
        Vector3[] Vertices { get; }
    }
}
