using UnityEngine;

namespace TriVoxel.Runtime
{
    public interface ITriTerrainRuntimeLoader
    {
        Object TerrainAssetObject { get; set; }
        bool ApplyOnAwake { get; set; }
        bool CanLoadAsset(Object terrainAsset);
        bool ApplyTerrain();
    }
}
