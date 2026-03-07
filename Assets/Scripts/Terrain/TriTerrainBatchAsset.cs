using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using Object = UnityEngine.Object;

namespace TriVoxel.Runtime
{
    [Serializable]
    public class TriTerrainBatchEntry
    {
        public string id = "terrain";
        [FormerlySerializedAs("terrainAsset")]
        [SerializeField] private Object terrainAssetObject;
        public Vector3 localPosition = Vector3.zero;
        public Vector3 localEulerAngles = Vector3.zero;
        public Vector3 localScale = Vector3.one;
        public Material materialOverride;
        public bool activeOnLoad = true;
        public string groupTag = "";

        public Object TerrainAssetObject
        {
            get => terrainAssetObject;
            set => terrainAssetObject = value;
        }

        public TriContourTerrainAsset terrainAsset
        {
            get => terrainAssetObject as TriContourTerrainAsset;
            set => terrainAssetObject = value;
        }

        public bool HasTerrainAsset => terrainAssetObject;
        public string TerrainAssetName => terrainAssetObject ? terrainAssetObject.name : string.Empty;
    }

    [CreateAssetMenu(fileName = "TriTerrainBatch", menuName = "TriVoxel/Terrain/Terrain Batch Asset")]
    public class TriTerrainBatchAsset : ScriptableObject
    {
        public List<TriTerrainBatchEntry> entries = new List<TriTerrainBatchEntry>();

        public int Count => entries != null ? entries.Count : 0;
    }
}
