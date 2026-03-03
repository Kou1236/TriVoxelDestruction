using System.Collections.Generic;
using UnityEngine;

public partial class TriTerrainBatchManager
{
    struct CachedEntryBounds
    {
        public TriContourTerrainAsset asset;
        public int vertexCount;
        public Bounds localBounds;
    }

    [Header("Streaming")]
    public bool enableDistanceStreaming = false;
    public bool streamingUseCameraFrustum = true;
    public Camera streamingCamera;
    public bool autoFindMainCamera = true;
    public Transform streamingTarget;
    public bool autoFindStreamingTargetByTag = true;
    public string streamingTargetTag = "Player";
    [Min(0.1f)] public float streamingLoadRadius = 30f;
    [Min(0.1f)] public float streamingUnloadRadius = 36f;
    [Min(0f)] public float streamingViewLoadPadding = 1.5f;
    [Min(0f)] public float streamingViewUnloadPadding = 3f;
    public bool streamingPreloadEntireBatchOnStartup = true;
    public bool streamingPrewarmOnStartup = true;
    [Min(0f)] public float streamingStartupPrewarmRadius = 18f;
    [Min(1)] public int streamingStartupPrewarmBudget = 3;
    [Min(0.02f)] public float streamingStartupDelay = 0.08f;
    [Min(0.02f)] public float streamingUpdateInterval = 0.2f;
    [Min(1)] public int streamingLoadBudgetPerUpdate = 2;

    readonly Dictionary<string, CachedEntryBounds> cachedEntryBounds = new Dictionary<string, CachedEntryBounds>(64);
    float nextStreamingUpdateAt;

    void Update()
    {
        if (!enableDistanceStreaming)
            return;

        if (Time.unscaledTime < nextStreamingUpdateAt)
            return;

        RefreshStreamingNow();
    }

    void ScheduleInitialStreamingRefresh()
    {
        if (!enableDistanceStreaming)
            return;

        if (batchAsset)
        {
            Transform parent = terrainRoot ? terrainRoot : transform;
            HideExistingSourceTerrains(parent);
        }

        if (streamingPreloadEntireBatchOnStartup)
            PreloadEntireBatchTerrains();
        else
            PrewarmNearbyTerrains();

        nextStreamingUpdateAt = Time.unscaledTime + Mathf.Max(0.02f, streamingStartupDelay);
    }

    void PreloadEntireBatchTerrains()
    {
        if (!enableDistanceStreaming || !batchAsset)
            return;

        List<TriTerrainBatchEntry> entries = batchAsset.entries;
        if (entries == null || entries.Count == 0)
            return;

        ValidatePrefabConfiguration();

        Transform parent = terrainRoot ? terrainRoot : transform;
        for (int i = 0; i < entries.Count; i++)
        {
            TriTerrainBatchEntry entry = entries[i];
            if (entry == null || !entry.terrainAsset)
                continue;

            string id = BuildStableEntryId(entry, i);
            if (terrainById.TryGetValue(id, out GameObject existing) && existing)
            {
                existing.SetActive(false);
                continue;
            }

            TrySpawnEntry(entry, id, parent, false);
        }
    }

    void PrewarmNearbyTerrains()
    {
        if (!enableDistanceStreaming || !streamingPrewarmOnStartup || !batchAsset)
            return;

        List<TriTerrainBatchEntry> entries = batchAsset.entries;
        if (entries == null || entries.Count == 0)
            return;

        if (!TryResolvePrewarmReferencePosition(out Vector3 referencePosition))
            return;

        float prewarmRadius = Mathf.Max(0f, streamingStartupPrewarmRadius);
        if (prewarmRadius <= 0f)
            return;

        ValidatePrefabConfiguration();

        Transform parent = terrainRoot ? terrainRoot : transform;
        float prewarmRadiusSqr = prewarmRadius * prewarmRadius;
        int budget = Mathf.Max(1, streamingStartupPrewarmBudget);
        int warmed = 0;

        for (int i = 0; i < entries.Count; i++)
        {
            if (warmed >= budget)
                break;

            TriTerrainBatchEntry entry = entries[i];
            if (entry == null || !entry.terrainAsset)
                continue;

            string id = BuildStableEntryId(entry, i);
            if (terrainById.TryGetValue(id, out GameObject existing) && existing)
            {
                if (!existing.activeSelf)
                {
                    existing.SetActive(true);
                    warmed++;
                }
                continue;
            }

            Bounds worldBounds = ComputeWorldBoundsForEntry(entry, id, parent);
            if (!IsWithinDistance(worldBounds, referencePosition, prewarmRadiusSqr))
                continue;

            if (TrySpawnEntry(entry, id, parent))
                warmed++;
        }
    }

    bool TryResolvePrewarmReferencePosition(out Vector3 referencePosition)
    {
        Transform target = ResolveStreamingTarget();
        if (target)
        {
            referencePosition = target.position;
            return true;
        }

        Camera viewCamera = ResolveStreamingCamera();
        if (viewCamera)
        {
            referencePosition = viewCamera.transform.position;
            return true;
        }

        referencePosition = Vector3.zero;
        return false;
    }

    public void RefreshStreamingNow()
    {
        if (!enableDistanceStreaming)
            return;

        nextStreamingUpdateAt = Time.unscaledTime + Mathf.Max(0.02f, streamingUpdateInterval);

        if (!batchAsset)
            return;

        List<TriTerrainBatchEntry> entries = batchAsset.entries;
        if (entries == null || entries.Count == 0)
            return;

        Camera viewCamera = ResolveStreamingCamera();
        bool useCamera = streamingUseCameraFrustum && viewCamera;
        Transform target = useCamera ? null : ResolveStreamingTarget();
        if (!useCamera && !target)
            return;

        ValidatePrefabConfiguration();

        Transform parent = terrainRoot ? terrainRoot : transform;
        HideExistingSourceTerrains(parent);

        float loadRadius = Mathf.Max(0.1f, streamingLoadRadius);
        float unloadRadius = Mathf.Max(loadRadius, streamingUnloadRadius);
        float loadRadiusSqr = loadRadius * loadRadius;
        float unloadRadiusSqr = unloadRadius * unloadRadius;
        Vector3 targetPosition = target ? target.position : Vector3.zero;
        int loadBudget = Mathf.Max(1, streamingLoadBudgetPerUpdate);
        int loadActions = 0;
        Plane[] frustumPlanes = useCamera ? GeometryUtility.CalculateFrustumPlanes(viewCamera) : null;

        for (int i = 0; i < entries.Count; i++)
        {
            TriTerrainBatchEntry entry = entries[i];
            if (entry == null || !entry.terrainAsset)
                continue;

            string id = BuildStableEntryId(entry, i);
            Bounds worldBounds = ComputeWorldBoundsForEntry(entry, id, parent);

            bool shouldLoad = useCamera
                ? IsBoundsVisibleToPlanes(worldBounds, frustumPlanes, streamingViewLoadPadding)
                : IsWithinDistance(worldBounds, targetPosition, loadRadiusSqr);
            bool shouldKeepLoaded = useCamera
                ? IsBoundsVisibleToPlanes(worldBounds, frustumPlanes, streamingViewUnloadPadding)
                : IsWithinDistance(worldBounds, targetPosition, unloadRadiusSqr);

            bool hasInstance = terrainById.TryGetValue(id, out GameObject instance) && instance;
            bool isActive = hasInstance && instance.activeSelf;

            if (!hasInstance && shouldLoad)
            {
                if (loadActions >= loadBudget)
                    continue;

                if (TrySpawnEntry(entry, id, parent))
                    loadActions++;
                continue;
            }

            if (!hasInstance)
                continue;

            if (!isActive && shouldLoad)
            {
                if (loadActions >= loadBudget)
                    continue;

                instance.SetActive(true);
                loadActions++;
            }
            else if (isActive && !shouldKeepLoaded)
            {
                instance.SetActive(false);
            }
        }
    }

    Transform ResolveStreamingTarget()
    {
        if (streamingTarget)
            return streamingTarget;

        if (!autoFindStreamingTargetByTag || string.IsNullOrEmpty(streamingTargetTag))
            return null;

        GameObject found = GameObject.FindGameObjectWithTag(streamingTargetTag);
        if (!found)
            return null;

        streamingTarget = found.transform;
        return streamingTarget;
    }

    Camera ResolveStreamingCamera()
    {
        if (streamingCamera)
            return streamingCamera;

        if (!autoFindMainCamera)
            return null;

        streamingCamera = Camera.main;
        return streamingCamera;
    }

    Bounds ComputeWorldBoundsForEntry(TriTerrainBatchEntry entry, string id, Transform parent)
    {
        Bounds localBounds = GetOrCacheLocalBounds(entry, id);
        Matrix4x4 localToWorld = parent.localToWorldMatrix * Matrix4x4.TRS(
            entry.localPosition,
            Quaternion.Euler(entry.localEulerAngles),
            entry.localScale == Vector3.zero ? Vector3.one : entry.localScale);
        return TransformBounds(localBounds, localToWorld);
    }

    Bounds GetOrCacheLocalBounds(TriTerrainBatchEntry entry, string id)
    {
        if (entry == null || !entry.terrainAsset || string.IsNullOrEmpty(id))
            return new Bounds(Vector3.zero, Vector3.zero);

        int vertexCount = entry.terrainAsset.vertices != null ? entry.terrainAsset.vertices.Length : 0;
        if (cachedEntryBounds.TryGetValue(id, out CachedEntryBounds cached))
        {
            if (cached.asset == entry.terrainAsset && cached.vertexCount == vertexCount)
                return cached.localBounds;
        }

        Bounds bounds = ComputeLocalBounds(entry.terrainAsset);
        cachedEntryBounds[id] = new CachedEntryBounds
        {
            asset = entry.terrainAsset,
            vertexCount = vertexCount,
            localBounds = bounds,
        };
        return bounds;
    }

    static Bounds ComputeLocalBounds(TriContourTerrainAsset asset)
    {
        if (!asset || asset.vertices == null || asset.vertices.Length == 0)
            return new Bounds(Vector3.zero, Vector3.zero);

        Bounds bounds = new Bounds(asset.vertices[0], Vector3.zero);
        for (int i = 1; i < asset.vertices.Length; i++)
            bounds.Encapsulate(asset.vertices[i]);

        if (bounds.size.z < 0.01f)
            bounds.Expand(new Vector3(0f, 0f, 0.01f));
        return bounds;
    }

    static Bounds TransformBounds(Bounds localBounds, Matrix4x4 localToWorld)
    {
        Vector3 center = localBounds.center;
        Vector3 extents = localBounds.extents;

        Vector3[] corners =
        {
            center + new Vector3(-extents.x, -extents.y, -extents.z),
            center + new Vector3(-extents.x, -extents.y,  extents.z),
            center + new Vector3(-extents.x,  extents.y, -extents.z),
            center + new Vector3(-extents.x,  extents.y,  extents.z),
            center + new Vector3( extents.x, -extents.y, -extents.z),
            center + new Vector3( extents.x, -extents.y,  extents.z),
            center + new Vector3( extents.x,  extents.y, -extents.z),
            center + new Vector3( extents.x,  extents.y,  extents.z),
        };

        Bounds worldBounds = new Bounds(localToWorld.MultiplyPoint3x4(corners[0]), Vector3.zero);
        for (int i = 1; i < corners.Length; i++)
            worldBounds.Encapsulate(localToWorld.MultiplyPoint3x4(corners[i]));

        return worldBounds;
    }

    static bool IsWithinDistance(Bounds worldBounds, Vector3 targetPosition, float distanceSqr)
    {
        return (worldBounds.ClosestPoint(targetPosition) - targetPosition).sqrMagnitude <= distanceSqr;
    }

    static bool IsBoundsVisibleToPlanes(Bounds worldBounds, Plane[] planes, float padding)
    {
        if (planes == null || planes.Length == 0)
            return false;

        if (padding > 0f)
            worldBounds.Expand(new Vector3(padding * 2f, padding * 2f, padding * 2f));

        return GeometryUtility.TestPlanesAABB(planes, worldBounds);
    }
}
