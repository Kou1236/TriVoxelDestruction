using System.Collections.Generic;
using UnityEngine;
using TriVoxel.Runtime.Application.Streaming;

namespace TriVoxel.Runtime
{
    public partial class TriTerrainBatchManager : MonoBehaviour
    {
        [Header("Source")]
        public TriTerrainBatchAsset batchAsset;
        public GameObject terrainPrefab;

        [Header("Spawn")]
        public Transform terrainRoot;
        public bool loadOnAwake = true;
        public bool unloadOnDestroy = true;
        public bool clearBeforeLoad = true;
        public bool disableExistingSourceTerrainsOnLoad = true;
        public bool useEntryIdAsName = true;

        readonly TriTerrainInstanceRegistry terrainRegistry = new TriTerrainInstanceRegistry();

        public int SpawnedCount => terrainRegistry.SpawnedCount;

        void Awake()
        {
            if (enableDistanceStreaming)
            {
                if (loadOnAwake)
                    ScheduleInitialStreamingRefresh();
                return;
            }

            if (loadOnAwake)
                LoadAll();
        }

        public void LoadAll()
        {
            if (enableDistanceStreaming)
            {
                RefreshStreamingNow();
                return;
            }

            TriTerrainCatalog catalog = GetCatalog();
            if (catalog.Entries == null)
            {
                Debug.LogWarning("[TriTerrainBatchManager] Missing batchAsset.", this);
                return;
            }

            if (clearBeforeLoad)
                UnloadAll();

            ValidatePrefabConfiguration();

            Transform parent = terrainRoot ? terrainRoot : transform;
            LoadMatchingEntries(catalog, parent, null, false);
        }

        public void UnloadAll()
        {
            terrainRegistry.DestroyTrackedTerrains(DestroyRuntimeObject);
            RestoreHiddenSourceTerrains();
            ClearStreamingCache();
        }

        public bool ReloadTerrain(string id)
        {
            if (!terrainRegistry.TryGetTerrain(id, out GameObject instance) || !instance)
                return false;

            TriTerrainCatalog catalog = GetCatalog();
            if (!catalog.TryGetEntryById(id, out TriTerrainBatchEntry entry, out _))
                return false;

            ITriTerrainRuntimeLoader loader = TriTerrainSpawnService.ResolveTerrainRuntimeLoader(instance);
            if (loader == null)
                return false;

            if (!TriTerrainSpawnService.TryAssignTerrainAsset(loader, entry.TerrainAssetObject, this))
                return false;
            if (entry.materialOverride)
                TriTerrainSpawnService.ApplyMaterialOverride(instance, entry.materialOverride);

            return loader.ApplyTerrain();
        }

        public bool SetTerrainActive(string id, bool active)
        {
            if (!terrainRegistry.TryGetTerrain(id, out GameObject instance) || !instance)
                return false;

            instance.SetActive(active);
            return true;
        }

        public bool TryGetTerrain(string id, out GameObject terrainObject)
        {
            return terrainRegistry.TryGetTerrain(id, out terrainObject);
        }

        public int LoadGroup(string groupTag)
        {
            if (enableDistanceStreaming)
            {
                RefreshStreamingNow();
                return 0;
            }

            TriTerrainCatalog catalog = GetCatalog();
            if (catalog.Entries == null || string.IsNullOrEmpty(groupTag))
                return 0;

            ValidatePrefabConfiguration();

            Transform parent = terrainRoot ? terrainRoot : transform;
            return LoadMatchingEntries(catalog, parent, groupTag, true);
        }

        public int UnloadGroup(string groupTag)
        {
            TriTerrainCatalog catalog = GetCatalog();
            if (string.IsNullOrEmpty(groupTag) || catalog.Entries == null)
                return 0;

            int removed = 0;
            var entries = catalog.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                TriTerrainBatchEntry entry = entries[i];
                if (entry == null)
                    continue;
                if (!string.Equals(entry.groupTag, groupTag))
                    continue;

                string id = catalog.BuildStableEntryId(entry, i);
                if (UnloadTerrainById(id))
                    removed++;
            }

            return removed;
        }

        void OnDestroy()
        {
            if (unloadOnDestroy)
                UnloadAll();
        }

        void ValidatePrefabConfiguration()
        {
            TriTerrainSpawnService.ValidatePrefabConfiguration(terrainPrefab, this);
        }

        void HideExistingSourceTerrains(Transform parent)
        {
            if (!disableExistingSourceTerrainsOnLoad || !parent || terrainRegistry.HasHiddenSourceTerrains)
                return;

            MonoBehaviour[] loaders = parent.GetComponentsInChildren<MonoBehaviour>(true);
            if (loaders == null || loaders.Length == 0)
                return;

            HashSet<int> seenSourceIds = new HashSet<int>();
            HashSet<int> spawnedIds = terrainRegistry.BuildSpawnedInstanceIdSet();

            for (int i = 0; i < loaders.Length; i++)
            {
                MonoBehaviour loaderComponent = loaders[i];
                if (!loaderComponent || !(loaderComponent is ITriTerrainRuntimeLoader))
                    continue;

                GameObject source = loaderComponent.gameObject;
                if (!source || spawnedIds.Contains(source.GetInstanceID()))
                    continue;
                if (!seenSourceIds.Add(source.GetInstanceID()))
                    continue;
                if (source == parent.gameObject)
                    continue;
                if (TriTerrainSpawnService.HasSourceVisibilityExemptMarker(source))
                    continue;

                terrainRegistry.TryTrackHiddenSource(source);
                source.SetActive(false);
            }
        }

        void RestoreHiddenSourceTerrains()
        {
            terrainRegistry.RestoreHiddenSourceTerrains();
        }

        bool UnloadTerrainById(string id)
        {
            if (!terrainRegistry.Unregister(id, out GameObject instance) || !instance)
                return false;

            DestroyRuntimeObject(instance);
            return true;
        }

        static void DestroyRuntimeObject(GameObject instance)
        {
            if (!instance)
                return;

            if (UnityEngine.Application.isPlaying)
                Destroy(instance);
            else
                DestroyImmediate(instance);
        }

        bool TrySpawnEntry(TriTerrainBatchEntry entry, string id, Transform parent)
        {
            bool initialActiveState = enableDistanceStreaming ? true : entry.activeOnLoad;
            return TrySpawnEntry(entry, id, parent, initialActiveState);
        }

        bool TrySpawnEntry(TriTerrainBatchEntry entry, string id, Transform parent, bool initialActiveState)
        {
            GameObject instance = TriTerrainSpawnService.CreateTerrainInstance(terrainPrefab, parent, this);
            if (!instance)
                return false;

            if (useEntryIdAsName)
                instance.name = id;

            Transform tr = instance.transform;
            tr.localPosition = entry.localPosition;
            tr.localRotation = Quaternion.Euler(entry.localEulerAngles);
            tr.localScale = entry.localScale == Vector3.zero ? Vector3.one : entry.localScale;

            ITriTerrainRuntimeLoader loader = TriTerrainSpawnService.ResolveTerrainRuntimeLoader(instance);
            if (loader == null)
            {
                if (entry.terrainAsset)
                    loader = instance.AddComponent<TriContourTerrainLoader>();
                else
                {
                    Debug.LogWarning(
                        $"[TriTerrainBatchManager] terrainPrefab has no compatible runtime loader for asset '{entry.TerrainAssetName}'.",
                        this);
                }
            }

            if (loader == null)
            {
                if (UnityEngine.Application.isPlaying)
                    Destroy(instance);
                else
                    DestroyImmediate(instance);
                return false;
            }

            loader.ApplyOnAwake = false;
            if (!TriTerrainSpawnService.TryAssignTerrainAsset(loader, entry.TerrainAssetObject, this))
            {
                if (UnityEngine.Application.isPlaying)
                    Destroy(instance);
                else
                    DestroyImmediate(instance);
                return false;
            }
            if (entry.materialOverride)
                TriTerrainSpawnService.ApplyMaterialOverride(instance, entry.materialOverride);

            if (!loader.ApplyTerrain())
            {
                if (UnityEngine.Application.isPlaying)
                    Destroy(instance);
                else
                    DestroyImmediate(instance);
                return false;
            }

            if (enableDistanceStreaming)
                TriTerrainSpawnService.EnsureRuntimeInitialized(instance);

            instance.SetActive(initialActiveState);
            terrainRegistry.Register(id, instance);
            return true;
        }

        int LoadMatchingEntries(TriTerrainCatalog catalog, Transform parent, string requiredGroupTag, bool filterByGroup)
        {
            var entries = catalog.Entries;
            if (entries == null || entries.Count == 0)
                return 0;

            HideExistingSourceTerrains(parent);

            int loaded = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                TriTerrainBatchEntry entry = entries[i];
                if (!TriTerrainAssetUtility.HasTerrainAsset(entry))
                    continue;
                if (filterByGroup && !string.Equals(entry.groupTag, requiredGroupTag))
                    continue;

                string id = catalog.BuildStableEntryId(entry, i);
                if (terrainRegistry.ContainsId(id))
                {
                    if (!filterByGroup)
                        Debug.LogWarning($"[TriTerrainBatchManager] Duplicate terrain id '{id}' skipped.", this);
                    continue;
                }

                if (TrySpawnEntry(entry, id, parent))
                    loaded++;
            }

            return loaded;
        }

        TriTerrainCatalog GetCatalog()
        {
            return new TriTerrainCatalog(batchAsset);
        }
    }
}
