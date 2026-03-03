using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

static class TriTerrainBatchSceneLookupUtility
{
    public static List<TriContourTerrainLoader> GatherSceneTerrainLoaders()
    {
        TriContourTerrainLoader[] allLoaders = Resources.FindObjectsOfTypeAll<TriContourTerrainLoader>();
        List<TriContourTerrainLoader> results = new List<TriContourTerrainLoader>(allLoaders.Length);
        HashSet<int> seen = new HashSet<int>();
        for (int i = 0; i < allLoaders.Length; i++)
        {
            TriContourTerrainLoader loader = allLoaders[i];
            if (!loader || !loader.terrainAsset)
                continue;
            if (!loader.gameObject.scene.IsValid())
                continue;
            if (EditorUtility.IsPersistent(loader))
                continue;
            if (!seen.Add(loader.gameObject.GetInstanceID()))
                continue;

            results.Add(loader);
        }

        return results;
    }

    public static List<TriContourTerrainLoader> FindMatchingSceneTerrains(TriTerrainBatchAsset batchAsset)
    {
        List<TriContourTerrainLoader> matches = new List<TriContourTerrainLoader>();
        if (!batchAsset || batchAsset.entries == null || batchAsset.entries.Count == 0)
            return matches;

        HashSet<TriContourTerrainAsset> terrainAssets = new HashSet<TriContourTerrainAsset>();
        for (int i = 0; i < batchAsset.entries.Count; i++)
        {
            TriTerrainBatchEntry entry = batchAsset.entries[i];
            if (entry == null || !entry.terrainAsset)
                continue;
            terrainAssets.Add(entry.terrainAsset);
        }

        if (terrainAssets.Count == 0)
            return matches;

        List<TriContourTerrainLoader> sceneLoaders = GatherSceneTerrainLoaders();
        for (int i = 0; i < sceneLoaders.Count; i++)
        {
            TriContourTerrainLoader loader = sceneLoaders[i];
            if (terrainAssets.Contains(loader.terrainAsset))
                matches.Add(loader);
        }

        return matches;
    }

    public static void SelectLoaders(IList<TriContourTerrainLoader> loaders)
    {
        if (loaders == null || loaders.Count == 0)
            return;

        List<Object> objects = new List<Object>(loaders.Count);
        for (int i = 0; i < loaders.Count; i++)
        {
            TriContourTerrainLoader loader = loaders[i];
            if (!loader)
                continue;
            objects.Add(loader.gameObject);
        }

        if (objects.Count == 0)
            return;

        Selection.objects = objects.ToArray();
        EditorGUIUtility.PingObject(objects[0]);
    }
}
