using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;
using TriVoxel.Runtime.Application.Streaming;

namespace TriVoxel.Editor
{
    static class TriTerrainBatchSceneLookupUtility
    {
        public static List<MonoBehaviour> GatherSceneTerrainLoaders()
        {
            MonoBehaviour[] allBehaviours = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
            List<MonoBehaviour> results = new List<MonoBehaviour>(allBehaviours.Length);
            HashSet<int> seen = new HashSet<int>();
            for (int i = 0; i < allBehaviours.Length; i++)
            {
                MonoBehaviour loaderComponent = allBehaviours[i];
                if (!loaderComponent || !(loaderComponent is ITriTerrainRuntimeLoader loader) || !loader.TerrainAssetObject)
                    continue;
                if (!loaderComponent.gameObject.scene.IsValid())
                    continue;
                if (EditorUtility.IsPersistent(loaderComponent))
                    continue;
                if (!seen.Add(loaderComponent.gameObject.GetInstanceID()))
                    continue;

                results.Add(loaderComponent);
            }

            return results;
        }

        public static List<MonoBehaviour> FindMatchingSceneTerrains(TriTerrainBatchAsset batchAsset)
        {
            List<MonoBehaviour> matches = new List<MonoBehaviour>();
            if (!batchAsset || batchAsset.entries == null || batchAsset.entries.Count == 0)
                return matches;

            HashSet<Object> terrainAssets = new HashSet<Object>();
            for (int i = 0; i < batchAsset.entries.Count; i++)
            {
                TriTerrainBatchEntry entry = batchAsset.entries[i];
                if (!TriTerrainAssetUtility.HasTerrainAsset(entry))
                    continue;
                terrainAssets.Add(entry.TerrainAssetObject);
            }

            if (terrainAssets.Count == 0)
                return matches;

            List<MonoBehaviour> sceneLoaders = GatherSceneTerrainLoaders();
            for (int i = 0; i < sceneLoaders.Count; i++)
            {
                MonoBehaviour loaderComponent = sceneLoaders[i];
                ITriTerrainRuntimeLoader loader = loaderComponent as ITriTerrainRuntimeLoader;
                if (loader != null && terrainAssets.Contains(loader.TerrainAssetObject))
                    matches.Add(loaderComponent);
            }

            return matches;
        }

        public static void SelectLoaders(IList<MonoBehaviour> loaders)
        {
            if (loaders == null || loaders.Count == 0)
                return;

            List<Object> objects = new List<Object>(loaders.Count);
            for (int i = 0; i < loaders.Count; i++)
            {
                MonoBehaviour loaderComponent = loaders[i];
                if (!loaderComponent)
                    continue;
                objects.Add(loaderComponent.gameObject);
            }

            if (objects.Count == 0)
                return;

            Selection.objects = objects.ToArray();
            EditorGUIUtility.PingObject(objects[0]);
        }
    }
}
