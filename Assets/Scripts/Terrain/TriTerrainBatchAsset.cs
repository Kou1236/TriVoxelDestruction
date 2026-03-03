using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class TriTerrainBatchEntry
{
    public string id = "terrain";
    public TriContourTerrainAsset terrainAsset;
    public Vector3 localPosition = Vector3.zero;
    public Vector3 localEulerAngles = Vector3.zero;
    public Vector3 localScale = Vector3.one;
    public Material materialOverride;
    public bool activeOnLoad = true;
    public string groupTag = "";
}

[CreateAssetMenu(fileName = "TriTerrainBatch", menuName = "TriVoxel/Terrain/Terrain Batch Asset")]
public class TriTerrainBatchAsset : ScriptableObject
{
    public List<TriTerrainBatchEntry> entries = new List<TriTerrainBatchEntry>();

    public int Count => entries != null ? entries.Count : 0;
}
