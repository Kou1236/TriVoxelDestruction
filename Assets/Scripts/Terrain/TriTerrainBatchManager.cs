using System.Collections.Generic;
using UnityEngine;

public partial class TriTerrainBatchManager : MonoBehaviour
{
    struct SourceTerrainState
    {
        public GameObject gameObject;
        public bool wasActive;
    }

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

    readonly List<GameObject> spawnedTerrains = new List<GameObject>(32);
    readonly Dictionary<string, GameObject> terrainById = new Dictionary<string, GameObject>(32);
    readonly List<SourceTerrainState> hiddenSourceTerrains = new List<SourceTerrainState>(32);

    public int SpawnedCount => spawnedTerrains.Count;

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

        if (!batchAsset)
        {
            Debug.LogWarning("[TriTerrainBatchManager] Missing batchAsset.", this);
            return;
        }

        if (clearBeforeLoad)
            UnloadAll();

        ValidatePrefabConfiguration();

        Transform parent = terrainRoot ? terrainRoot : transform;
        LoadMatchingEntries(batchAsset.entries, parent, null, false);
    }

    public void UnloadAll()
    {
        for (int i = spawnedTerrains.Count - 1; i >= 0; i--)
        {
            GameObject go = spawnedTerrains[i];
            if (!go)
                continue;

            if (Application.isPlaying)
                Destroy(go);
            else
                DestroyImmediate(go);
        }

        spawnedTerrains.Clear();
        terrainById.Clear();
        RestoreHiddenSourceTerrains();
    }

    public bool ReloadTerrain(string id)
    {
        if (string.IsNullOrEmpty(id) || !terrainById.TryGetValue(id, out GameObject instance) || !instance)
            return false;

        int entryIndex = FindEntryIndexById(id);
        if (entryIndex < 0)
            return false;

        TriTerrainBatchEntry entry = batchAsset.entries[entryIndex];
        TriContourTerrainLoader loader = instance.GetComponent<TriContourTerrainLoader>();
        if (!loader)
            return false;

        loader.terrainAsset = entry.terrainAsset;
        if (entry.materialOverride)
            ApplyMaterialOverride(instance, entry.materialOverride);

        return loader.ApplyTerrain();
    }

    public bool SetTerrainActive(string id, bool active)
    {
        if (string.IsNullOrEmpty(id) || !terrainById.TryGetValue(id, out GameObject instance) || !instance)
            return false;

        instance.SetActive(active);
        return true;
    }

    public bool TryGetTerrain(string id, out GameObject terrainObject)
    {
        if (string.IsNullOrEmpty(id))
        {
            terrainObject = null;
            return false;
        }

        if (terrainById.TryGetValue(id, out terrainObject) && terrainObject)
            return true;

        terrainObject = null;
        return false;
    }

    public int LoadGroup(string groupTag)
    {
        if (enableDistanceStreaming)
        {
            RefreshStreamingNow();
            return 0;
        }

        if (!batchAsset || string.IsNullOrEmpty(groupTag))
            return 0;

        ValidatePrefabConfiguration();

        Transform parent = terrainRoot ? terrainRoot : transform;
        return LoadMatchingEntries(batchAsset.entries, parent, groupTag, true);
    }

    public int UnloadGroup(string groupTag)
    {
        if (string.IsNullOrEmpty(groupTag) || !batchAsset)
            return 0;

        int removed = 0;
        List<TriTerrainBatchEntry> entries = batchAsset.entries;
        for (int i = 0; i < entries.Count; i++)
        {
            TriTerrainBatchEntry entry = entries[i];
            if (entry == null)
                continue;
            if (!string.Equals(entry.groupTag, groupTag))
                continue;

            string id = BuildStableEntryId(entry, i);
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
        if (!terrainPrefab)
            return;

        TriContourTerrainLoader prefabLoader = terrainPrefab.GetComponent<TriContourTerrainLoader>();
        if (prefabLoader && prefabLoader.applyOnAwake)
        {
            Debug.LogWarning(
                "[TriTerrainBatchManager] terrainPrefab has TriContourTerrainLoader.applyOnAwake enabled. " +
                "Set it to false on the prefab to avoid double apply or startup warnings.",
                this);
        }
    }

    void HideExistingSourceTerrains(Transform parent)
    {
        if (!disableExistingSourceTerrainsOnLoad || !parent || hiddenSourceTerrains.Count > 0)
            return;

        TriContourTerrainLoader[] loaders = parent.GetComponentsInChildren<TriContourTerrainLoader>(true);
        if (loaders == null || loaders.Length == 0)
            return;

        HashSet<int> spawnedIds = new HashSet<int>();
        for (int i = 0; i < spawnedTerrains.Count; i++)
        {
            GameObject spawned = spawnedTerrains[i];
            if (spawned)
                spawnedIds.Add(spawned.GetInstanceID());
        }

        for (int i = 0; i < loaders.Length; i++)
        {
            TriContourTerrainLoader loader = loaders[i];
            if (!loader)
                continue;

            GameObject source = loader.gameObject;
            if (!source || spawnedIds.Contains(source.GetInstanceID()))
                continue;
            if (source == parent.gameObject)
                continue;
            if (source.GetComponent<TriVolumeTerrainAuthoring>() || source.GetComponent<TriVolumeTerrainLoader>())
                continue;

            hiddenSourceTerrains.Add(new SourceTerrainState
            {
                gameObject = source,
                wasActive = source.activeSelf,
            });

            source.SetActive(false);
        }
    }

    void RestoreHiddenSourceTerrains()
    {
        if (hiddenSourceTerrains.Count == 0)
            return;

        for (int i = hiddenSourceTerrains.Count - 1; i >= 0; i--)
        {
            SourceTerrainState state = hiddenSourceTerrains[i];
            if (!state.gameObject)
                continue;

            state.gameObject.SetActive(state.wasActive);
        }

        hiddenSourceTerrains.Clear();
    }

    bool UnloadTerrainById(string id)
    {
        if (string.IsNullOrEmpty(id) || !terrainById.TryGetValue(id, out GameObject instance) || !instance)
            return false;

        terrainById.Remove(id);
        spawnedTerrains.Remove(instance);
        if (Application.isPlaying)
            Destroy(instance);
        else
            DestroyImmediate(instance);
        return true;
    }

    GameObject CreateTerrainInstance(Transform parent)
    {
        if (!terrainPrefab)
        {
            Debug.LogWarning("[TriTerrainBatchManager] terrainPrefab is null.", this);
            return null;
        }

        return Instantiate(terrainPrefab, parent);
    }

    bool TrySpawnEntry(TriTerrainBatchEntry entry, string id, Transform parent)
    {
        bool initialActiveState = enableDistanceStreaming ? true : entry.activeOnLoad;
        return TrySpawnEntry(entry, id, parent, initialActiveState);
    }

    bool TrySpawnEntry(TriTerrainBatchEntry entry, string id, Transform parent, bool initialActiveState)
    {
        GameObject instance = CreateTerrainInstance(parent);
        if (!instance)
            return false;

        if (useEntryIdAsName)
            instance.name = id;

        Transform tr = instance.transform;
        tr.localPosition = entry.localPosition;
        tr.localRotation = Quaternion.Euler(entry.localEulerAngles);
        tr.localScale = entry.localScale == Vector3.zero ? Vector3.one : entry.localScale;

        TriContourTerrainLoader loader = instance.GetComponent<TriContourTerrainLoader>();
        if (!loader)
            loader = instance.AddComponent<TriContourTerrainLoader>();

        loader.applyOnAwake = false;
        loader.terrainAsset = entry.terrainAsset;
        if (entry.materialOverride)
            ApplyMaterialOverride(instance, entry.materialOverride);

        if (!loader.ApplyTerrain())
        {
            if (Application.isPlaying)
                Destroy(instance);
            else
                DestroyImmediate(instance);
            return false;
        }

        if (enableDistanceStreaming)
        {
            TriDestructionOrchestrator orchestrator = instance.GetComponent<TriDestructionOrchestrator>();
            if (orchestrator)
                orchestrator.EnsureRuntimeInitialized();
        }

        instance.SetActive(initialActiveState);
        spawnedTerrains.Add(instance);
        terrainById[id] = instance;
        return true;
    }

    static void ApplyMaterialOverride(GameObject instance, Material materialOverride)
    {
        if (!instance || !materialOverride)
            return;

        MeshRenderer mr = instance.GetComponent<MeshRenderer>();
        if (!mr)
            return;

        mr.sharedMaterial = materialOverride;
    }

    int LoadMatchingEntries(List<TriTerrainBatchEntry> entries, Transform parent, string requiredGroupTag, bool filterByGroup)
    {
        if (entries == null || entries.Count == 0)
            return 0;

        HideExistingSourceTerrains(parent);

        int loaded = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            TriTerrainBatchEntry entry = entries[i];
            if (entry == null || !entry.terrainAsset)
                continue;
            if (filterByGroup && !string.Equals(entry.groupTag, requiredGroupTag))
                continue;

            string id = BuildStableEntryId(entry, i);
            if (terrainById.ContainsKey(id))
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

    string BuildStableEntryId(TriTerrainBatchEntry entry, int index)
    {
        string id = entry != null ? entry.id : null;
        if (!string.IsNullOrWhiteSpace(id))
            return id.Trim();

        return $"terrain_{index}";
    }

    int FindEntryIndexById(string id)
    {
        if (!batchAsset || batchAsset.entries == null || string.IsNullOrEmpty(id))
            return -1;

        for (int i = 0; i < batchAsset.entries.Count; i++)
        {
            if (BuildStableEntryId(batchAsset.entries[i], i) == id)
                return i;
        }

        return -1;
    }
}
