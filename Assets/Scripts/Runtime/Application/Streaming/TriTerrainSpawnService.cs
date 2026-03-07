using UnityEngine;

namespace TriVoxel.Runtime.Application.Streaming
{
    public static class TriTerrainSpawnService
    {
        public static void ValidatePrefabConfiguration(GameObject terrainPrefab, Object context)
        {
            if (!terrainPrefab)
                return;

            ITriTerrainRuntimeLoader prefabLoader = ResolveTerrainRuntimeLoader(terrainPrefab);
            if (prefabLoader != null && prefabLoader.ApplyOnAwake)
            {
                Debug.LogWarning(
                    "[TriTerrainBatchManager] terrainPrefab has a runtime terrain loader with applyOnAwake enabled. " +
                    "Set it to false on the prefab to avoid double apply or startup warnings.",
                    context);
            }
        }

        public static GameObject CreateTerrainInstance(GameObject terrainPrefab, Transform parent, Object context)
        {
            if (!terrainPrefab)
            {
                Debug.LogWarning("[TriTerrainBatchManager] terrainPrefab is null.", context);
                return null;
            }

            return Object.Instantiate(terrainPrefab, parent);
        }

        public static ITriTerrainRuntimeLoader ResolveTerrainRuntimeLoader(GameObject instance)
        {
            if (!instance)
                return null;

            MonoBehaviour[] components = instance.GetComponents<MonoBehaviour>();
            for (int i = 0; i < components.Length; i++)
            {
                MonoBehaviour component = components[i];
                if (component is ITriTerrainRuntimeLoader loader)
                    return loader;
            }

            return null;
        }

        public static void ApplyMaterialOverride(GameObject instance, Material materialOverride)
        {
            if (!instance || !materialOverride)
                return;

            MeshRenderer mr = instance.GetComponent<MeshRenderer>();
            if (!mr)
                return;

            mr.sharedMaterial = materialOverride;
        }

        public static bool HasSourceVisibilityExemptMarker(GameObject source)
        {
            if (!source)
                return false;

            MonoBehaviour[] components = source.GetComponents<MonoBehaviour>();
            for (int i = 0; i < components.Length; i++)
            {
                MonoBehaviour component = components[i];
                if (component is ITriTerrainSourceVisibilityExempt)
                    return true;
            }

            return false;
        }

        public static bool TryAssignTerrainAsset(ITriTerrainRuntimeLoader loader, Object terrainAssetObject, Object context)
        {
            if (loader == null)
                return false;

            if (!terrainAssetObject)
            {
                Debug.LogWarning("[TriTerrainBatchManager] Missing terrain asset entry.", context);
                return false;
            }

            if (!loader.CanLoadAsset(terrainAssetObject))
            {
                Debug.LogWarning(
                    $"[TriTerrainBatchManager] Loader '{loader.GetType().Name}' cannot load asset '{terrainAssetObject.name}'.",
                    context);
                return false;
            }

            loader.TerrainAssetObject = terrainAssetObject;
            return true;
        }

        public static void EnsureRuntimeInitialized(GameObject instance)
        {
            if (!instance)
                return;

            TriTerrainRuntimeRoot runtimeRoot = instance.GetComponent<TriTerrainRuntimeRoot>();
            if (!runtimeRoot && instance.GetComponent<TriDestructionOrchestrator>())
                runtimeRoot = instance.AddComponent<TriTerrainRuntimeRoot>();
            if (runtimeRoot)
            {
                runtimeRoot.EnsureBoundAndInitialized();
                return;
            }

            TriDestructionOrchestrator orchestrator = instance.GetComponent<TriDestructionOrchestrator>();
            if (orchestrator)
                orchestrator.EnsureRuntimeInitialized();
        }
    }
}
