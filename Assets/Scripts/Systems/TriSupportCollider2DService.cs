using System.Collections.Generic;
using UnityEngine;

public sealed class TriSupportCollider2DService
{
    private const float SyncTransformsMinInterval = 0.05f;

    private TriSupportCollider2DSettings settings = new TriSupportCollider2DSettings
    {
        generatePlayerSupportCollider = true,
        supportCompactionEnableFullRebuild = true,
        supportCompactionRebuildCooldown = 1.2f,
        supportDirtyProcessBudgetPerRebuild = 192,
        isolateSupportLayerForPlayerOnly = true,
        playerLayerName = "Player",
        supportLayerName = "PlayerSupport",
        supportAlsoCollideWithSupport = true,
        supportAlsoCollideWithProjectile = true,
        projectileLayerName = "Projectile",
        supportCompactionCollapsedThreshold = 256,
        playerLayerFallback = 8,
        supportLayerFallback = 9,
        projectileLayerFallback = 10
    };

    private Transform playerSupportRoot;
    private PolygonCollider2D playerSupportCollider2D;
    private CompositeCollider2D playerSupportComposite2D;
    private int[] supportPathByTriangle;
    private int[] supportTriangleByPath;
    private bool[] supportAliveSnapshot;
    private bool[] supportGeomValid;
    private Vector2[] supportGeomP0;
    private Vector2[] supportGeomP1;
    private Vector2[] supportGeomP2;
    private bool[] supportDirtyFlags;
    private readonly List<int> supportDirtyTriangles = new List<int>(256);
    private readonly List<Vector2> supportSwapPathBuffer = new List<Vector2>(8);
    private readonly Vector2[] supportCollapsedPathBuffer = new Vector2[3];
    private int supportCollapsedPathCount;
    private bool suppressCompactionFullRebuild;
    private bool supportCollisionMatrixConfigured;
    private bool cleanedLegacySupportObjects;
    private bool supportSyncPending;
    private bool supportRuntimeMutationSuspended;
    private float nextSupportSyncAt;
    private float nextCompactionFullRebuildAt;
    public bool HasPendingDirtyTriangles => supportDirtyTriangles != null && supportDirtyTriangles.Count > 0;

    public void ApplySettings(TriSupportCollider2DSettings value)
    {
        settings.generatePlayerSupportCollider = value.generatePlayerSupportCollider;
        settings.supportCompactionEnableFullRebuild = value.supportCompactionEnableFullRebuild;
        settings.supportCompactionRebuildCooldown = Mathf.Max(0f, value.supportCompactionRebuildCooldown);
        settings.supportDirtyProcessBudgetPerRebuild = Mathf.Max(1, value.supportDirtyProcessBudgetPerRebuild);
        settings.isolateSupportLayerForPlayerOnly = value.isolateSupportLayerForPlayerOnly;
        settings.playerLayerName = string.IsNullOrEmpty(value.playerLayerName) ? "Player" : value.playerLayerName;
        settings.supportLayerName = string.IsNullOrEmpty(value.supportLayerName) ? "PlayerSupport" : value.supportLayerName;
        settings.supportAlsoCollideWithSupport = value.supportAlsoCollideWithSupport;
        settings.supportAlsoCollideWithProjectile = value.supportAlsoCollideWithProjectile;
        settings.projectileLayerName = string.IsNullOrEmpty(value.projectileLayerName) ? "Projectile" : value.projectileLayerName;
        settings.supportCompactionCollapsedThreshold = Mathf.Max(0, value.supportCompactionCollapsedThreshold);
        settings.playerLayerFallback = Mathf.Clamp(value.playerLayerFallback, 0, 31);
        settings.supportLayerFallback = Mathf.Clamp(value.supportLayerFallback, 0, 31);
        settings.projectileLayerFallback = Mathf.Clamp(value.projectileLayerFallback, 0, 31);
        supportCollisionMatrixConfigured = false;
    }

    public void MarkTriangleDirty(int triangleId)
    {
        if (triangleId < 0 || supportDirtyFlags == null || triangleId >= supportDirtyFlags.Length)
            return;
        if (supportDirtyFlags[triangleId])
            return;

        supportDirtyFlags[triangleId] = true;
        supportDirtyTriangles.Add(triangleId);
    }

    public void Rebuild(Transform owner, TriangleCell[] cells, Vector3[] verts)
    {
        if (!settings.generatePlayerSupportCollider || owner == null || cells == null || verts == null)
            return;

        EnsurePlayerSupportRoot(owner);
        if (!playerSupportRoot || !playerSupportCollider2D)
            return;

        EnsureSupportGeometryCache(cells, verts);
        IncrementalUpdateSupportCollider(cells);

        if (!supportCollisionMatrixConfigured)
            ConfigureSupportLayerCollisions();
    }

    public void ForceFullRebuildImmediate(Transform owner, TriangleCell[] cells, Vector3[] verts, bool forceSyncNow = true)
    {
        if (!settings.generatePlayerSupportCollider || owner == null || cells == null || verts == null)
            return;

        EnsurePlayerSupportRoot(owner);
        if (!playerSupportRoot || !playerSupportCollider2D)
            return;

        EnsureSupportGeometryCache(cells, verts);
        FullRebuildSupportCollider(cells, forceSyncNow);

        if (!supportCollisionMatrixConfigured)
            ConfigureSupportLayerCollisions();
    }

    public void ClearImmediate()
    {
        if (!playerSupportCollider2D)
            return;

        playerSupportCollider2D.pathCount = 0;
        playerSupportCollider2D.enabled = false;
        if (playerSupportComposite2D)
            playerSupportComposite2D.enabled = false;

        if (supportPathByTriangle != null)
        {
            for (int i = 0; i < supportPathByTriangle.Length; i++)
                supportPathByTriangle[i] = -1;
        }
        if (supportTriangleByPath != null)
        {
            for (int i = 0; i < supportTriangleByPath.Length; i++)
                supportTriangleByPath[i] = -1;
        }

        if (supportAliveSnapshot != null)
        {
            for (int i = 0; i < supportAliveSnapshot.Length; i++)
                supportAliveSnapshot[i] = false;
        }

        supportCollapsedPathCount = 0;
        suppressCompactionFullRebuild = false;
        nextSupportSyncAt = 0f;
        supportSyncPending = false;
        nextCompactionFullRebuildAt = 0f;
        RequestSyncTransforms(true);
    }

    public void CollapseDirtyTrianglesImmediate()
    {
        if (!playerSupportCollider2D || supportDirtyTriangles == null || supportDirtyTriangles.Count == 0)
            return;
        if (supportPathByTriangle == null || supportAliveSnapshot == null || supportDirtyFlags == null)
            return;

        bool anyColliderChanged = false;
        for (int i = 0; i < supportDirtyTriangles.Count; i++)
        {
            int triId = supportDirtyTriangles[i];
            if (triId < 0 || triId >= supportPathByTriangle.Length)
                continue;
            if (!supportDirtyFlags[triId])
                continue;
            if (!supportAliveSnapshot[triId])
                continue;

            if (RemoveSupportPathImmediate(triId))
                anyColliderChanged = true;
        }

        if (anyColliderChanged)
            RequestSyncTransforms(true);
    }

    public int RemoveTrianglesImmediate(IReadOnlyList<int> triangleIds, bool forceSyncNow = true)
    {
        if (!playerSupportCollider2D || triangleIds == null || triangleIds.Count == 0)
            return 0;

        bool suspendCompositeRebuild = !forceSyncNow && triangleIds.Count > 1;
        if (suspendCompositeRebuild)
        {
            supportRuntimeMutationSuspended = true;
            SetSupportCompositeRuntimeEnabled(false);
        }

        int removedCount = 0;
        try
        {
            for (int i = 0; i < triangleIds.Count; i++)
            {
                int triId = triangleIds[i];
                if (RemoveSupportPathImmediate(triId))
                    removedCount++;
            }
        }
        finally
        {
            if (suspendCompositeRebuild)
            {
                supportRuntimeMutationSuspended = false;
                RestoreSupportColliderRuntimeEnabled();
            }
        }

        if (removedCount > 0)
            RequestSyncTransforms(forceSyncNow);

        return removedCount;
    }

    public void FlushPendingSyncIfDue()
    {
        if (!supportSyncPending)
            return;

        RequestSyncTransforms(false);
    }

    void EnsurePlayerSupportRoot(Transform owner)
    {
        if (playerSupportRoot)
            return;

        CleanupLegacySupportObjects(owner);

        Transform child = owner.Find("PlayerSupport2D");
        GameObject go;
        if (child)
        {
            go = child.gameObject;
        }
        else
        {
            go = new GameObject("PlayerSupport2D");
            go.transform.SetParent(owner, false);
        }

        for (int i = go.transform.childCount - 1; i >= 0; i--)
            Object.Destroy(go.transform.GetChild(i).gameObject);

        Rigidbody2D rb2D = go.GetComponent<Rigidbody2D>();
        if (!rb2D)
            rb2D = go.AddComponent<Rigidbody2D>();
        rb2D.bodyType = RigidbodyType2D.Static;
        rb2D.simulated = true;

        playerSupportCollider2D = go.GetComponent<PolygonCollider2D>();
        if (!playerSupportCollider2D)
            playerSupportCollider2D = go.AddComponent<PolygonCollider2D>();
        playerSupportCollider2D.usedByComposite = true;
        playerSupportCollider2D.isTrigger = false;
        playerSupportCollider2D.pathCount = 0;

        playerSupportComposite2D = go.GetComponent<CompositeCollider2D>();
        if (!playerSupportComposite2D)
            playerSupportComposite2D = go.AddComponent<CompositeCollider2D>();
        playerSupportComposite2D.geometryType = CompositeCollider2D.GeometryType.Polygons;
        playerSupportComposite2D.isTrigger = false;

        go.layer = ResolveSupportLayer();
        playerSupportRoot = go.transform;
        ConfigureSupportLayerCollisions();
    }

    void CleanupLegacySupportObjects(Transform owner)
    {
        if (cleanedLegacySupportObjects)
            return;

        Transform oldMeshSupport = owner.Find("PlayerSupportCollider");
        if (oldMeshSupport)
            Object.Destroy(oldMeshSupport.gameObject);

        Transform oldEdgeSupport = owner.Find("PlayerSupportEdges");
        if (oldEdgeSupport)
            Object.Destroy(oldEdgeSupport.gameObject);

        cleanedLegacySupportObjects = true;
    }

    void EnsureSupportGeometryCache(TriangleCell[] cells, Vector3[] verts)
    {
        int triCount = cells.Length;
        if (supportGeomValid != null && supportGeomValid.Length == triCount &&
            supportDirtyFlags != null && supportDirtyFlags.Length == triCount)
            return;

        supportGeomValid = new bool[triCount];
        supportGeomP0 = new Vector2[triCount];
        supportGeomP1 = new Vector2[triCount];
        supportGeomP2 = new Vector2[triCount];
        supportDirtyFlags = new bool[triCount];
        supportDirtyTriangles.Clear();
        supportCollapsedPathCount = 0;
        suppressCompactionFullRebuild = false;
        nextCompactionFullRebuildAt = Time.time + settings.supportCompactionRebuildCooldown;

        for (int i = 0; i < triCount; i++)
        {
            TriangleCell c = cells[i];
            if (c.v0 < 0 || c.v0 >= verts.Length || c.v1 < 0 || c.v1 >= verts.Length || c.v2 < 0 || c.v2 >= verts.Length)
                continue;

            Vector2 p0 = new Vector2(verts[c.v0].x, verts[c.v0].y);
            Vector2 p1 = new Vector2(verts[c.v1].x, verts[c.v1].y);
            Vector2 p2 = new Vector2(verts[c.v2].x, verts[c.v2].y);

            float area2 = SignedArea(p0, p1, p2);
            if (Mathf.Abs(area2) <= 0.000001f)
                continue;

            if (area2 < 0f)
            {
                Vector2 t = p1;
                p1 = p2;
                p2 = t;
            }

            supportGeomValid[i] = true;
            supportGeomP0[i] = p0;
            supportGeomP1[i] = p1;
            supportGeomP2[i] = p2;
        }
    }

    void FullRebuildSupportCollider(TriangleCell[] cells, bool forceSyncNow = false)
    {
        bool suspendCompositeLink = playerSupportCollider2D || playerSupportComposite2D;
        if (suspendCompositeLink)
        {
            supportRuntimeMutationSuspended = true;
            SetSupportCompositeRuntimeEnabled(false);
        }

        int triCount = cells.Length;
        try
        {
            if (supportPathByTriangle == null || supportPathByTriangle.Length != triCount)
                supportPathByTriangle = new int[triCount];
            if (supportTriangleByPath == null || supportTriangleByPath.Length != triCount)
                supportTriangleByPath = new int[triCount];
            if (supportAliveSnapshot == null || supportAliveSnapshot.Length != triCount)
                supportAliveSnapshot = new bool[triCount];
            if (supportDirtyFlags == null || supportDirtyFlags.Length != triCount)
                supportDirtyFlags = new bool[triCount];

            for (int i = 0; i < triCount; i++)
            {
                supportPathByTriangle[i] = -1;
                supportTriangleByPath[i] = -1;
                supportAliveSnapshot[i] = false;
                supportDirtyFlags[i] = false;
            }
            supportDirtyTriangles.Clear();
            supportCollapsedPathCount = 0;
            suppressCompactionFullRebuild = false;

            int activeCount = 0;
            for (int i = 0; i < triCount; i++)
            {
                if (!cells[i].alive || !supportGeomValid[i])
                    continue;
                activeCount++;
            }

            if (activeCount <= 0)
            {
                playerSupportCollider2D.pathCount = 0;
                return;
            }

            playerSupportCollider2D.pathCount = activeCount;

            int pathIndex = 0;
            Vector2[] triPath = new Vector2[3];
            for (int i = 0; i < triCount; i++)
            {
                if (!cells[i].alive || !supportGeomValid[i])
                    continue;

                triPath[0] = supportGeomP0[i];
                triPath[1] = supportGeomP1[i];
                triPath[2] = supportGeomP2[i];
                playerSupportCollider2D.SetPath(pathIndex, triPath);
                supportPathByTriangle[i] = pathIndex;
                supportTriangleByPath[pathIndex] = i;
                supportAliveSnapshot[i] = true;
                pathIndex++;
            }
        }
        finally
        {
            if (suspendCompositeLink)
            {
                supportRuntimeMutationSuspended = false;
                RestoreSupportColliderRuntimeEnabled();
            }
        }

        RequestSyncTransforms(forceSyncNow);
    }

    void IncrementalUpdateSupportCollider(TriangleCell[] cells)
    {
        if (supportPathByTriangle == null || supportAliveSnapshot == null || supportDirtyFlags == null ||
            supportPathByTriangle.Length != cells.Length || supportAliveSnapshot.Length != cells.Length || supportDirtyFlags.Length != cells.Length)
        {
            FullRebuildSupportCollider(cells);
            return;
        }

        if (supportDirtyTriangles.Count == 0)
            return;

        int dirtyCountAtStart = supportDirtyTriangles.Count;
        int compactionThreshold = Mathf.Max(0, settings.supportCompactionCollapsedThreshold);
        if (dirtyCountAtStart > settings.supportDirtyProcessBudgetPerRebuild)
            suppressCompactionFullRebuild = true;

        bool needFullRebuild = false;
        bool anyColliderChanged = false;
        int processedCount = 0;
        int processBudget = Mathf.Max(1, settings.supportDirtyProcessBudgetPerRebuild);
        bool suspendCompositeRebuild = supportDirtyTriangles.Count > 1 && (playerSupportCollider2D || playerSupportComposite2D);

        if (suspendCompositeRebuild)
        {
            supportRuntimeMutationSuspended = true;
            SetSupportCompositeRuntimeEnabled(false);
        }

        try
        {
            while (supportDirtyTriangles.Count > 0 && processedCount < processBudget)
            {
                int listLast = supportDirtyTriangles.Count - 1;
                int triId = supportDirtyTriangles[listLast];
                supportDirtyTriangles.RemoveAt(listLast);
                if (triId < 0 || triId >= cells.Length)
                    continue;

                supportDirtyFlags[triId] = false;

                bool nowActive = cells[triId].alive && supportGeomValid[triId];
                bool wasActive = supportAliveSnapshot[triId];

                if (!wasActive && nowActive)
                {
                    needFullRebuild = true;
                    break;
                }

                if (wasActive && !nowActive)
                {
                    if (CollapseSupportPathInPlace(triId))
                        anyColliderChanged = true;
                }

                processedCount++;
            }
        }
        finally
        {
            if (suspendCompositeRebuild)
            {
                supportRuntimeMutationSuspended = false;
                RestoreSupportColliderRuntimeEnabled();
            }
        }

        if (needFullRebuild)
        {
            for (int i = 0; i < supportDirtyTriangles.Count; i++)
            {
                int triId = supportDirtyTriangles[i];
                if (triId >= 0 && triId < supportDirtyFlags.Length)
                    supportDirtyFlags[triId] = false;
            }
            supportDirtyTriangles.Clear();
            FullRebuildSupportCollider(cells);
            return;
        }

        if (supportDirtyTriangles.Count > 0)
        {
            if (anyColliderChanged)
                RequestSyncTransforms(false);
            return;
        }

        if (settings.supportCompactionEnableFullRebuild &&
            !suppressCompactionFullRebuild &&
            compactionThreshold > 0 &&
            supportCollapsedPathCount >= compactionThreshold)
        {
            bool tinyIncrementalBurst = processedCount <= 8;
            // Avoid rebuilding after large collapse bursts; that creates a deferred single-frame spike.
            // Keep compaction rebuild only for tiny incremental updates.
            if (tinyIncrementalBurst && Time.time >= nextCompactionFullRebuildAt)
            {
                FullRebuildSupportCollider(cells);
                return;
            }
        }

        if (anyColliderChanged)
            RequestSyncTransforms(false);
    }

    bool RemoveSupportPathImmediate(int triId)
    {
        if (!playerSupportCollider2D || supportPathByTriangle == null || supportAliveSnapshot == null)
            return false;
        if (triId < 0 || triId >= supportPathByTriangle.Length)
            return false;

        int pathIndex = supportPathByTriangle[triId];
        if (pathIndex < 0)
        {
            supportAliveSnapshot[triId] = false;
            supportPathByTriangle[triId] = -1;
            return false;
        }

        int currentPathCount = playerSupportCollider2D.pathCount;
        if (pathIndex >= currentPathCount || currentPathCount <= 0)
        {
            supportAliveSnapshot[triId] = false;
            supportPathByTriangle[triId] = -1;
            return false;
        }

        int lastPathIndex = currentPathCount - 1;
        if (pathIndex != lastPathIndex)
        {
            supportSwapPathBuffer.Clear();
            playerSupportCollider2D.GetPath(lastPathIndex, supportSwapPathBuffer);
            if (supportSwapPathBuffer.Count > 0)
                playerSupportCollider2D.SetPath(pathIndex, supportSwapPathBuffer);

            int movedTriId = -1;
            if (supportTriangleByPath != null &&
                lastPathIndex >= 0 &&
                lastPathIndex < supportTriangleByPath.Length)
                movedTriId = supportTriangleByPath[lastPathIndex];
            if (movedTriId < 0 || movedTriId >= supportPathByTriangle.Length)
                movedTriId = FindTriangleByPathIndex(lastPathIndex, triId);
            if (movedTriId >= 0 && movedTriId < supportPathByTriangle.Length)
                supportPathByTriangle[movedTriId] = pathIndex;
            if (supportTriangleByPath != null &&
                pathIndex >= 0 &&
                pathIndex < supportTriangleByPath.Length)
                supportTriangleByPath[pathIndex] = movedTriId;
        }

        playerSupportCollider2D.pathCount = lastPathIndex;
        if (supportTriangleByPath != null &&
            lastPathIndex >= 0 &&
            lastPathIndex < supportTriangleByPath.Length)
            supportTriangleByPath[lastPathIndex] = -1;

        supportAliveSnapshot[triId] = false;
        supportPathByTriangle[triId] = -1;
        if (supportDirtyFlags != null && triId < supportDirtyFlags.Length)
            supportDirtyFlags[triId] = false;
        supportCollapsedPathCount++;

        if (!supportRuntimeMutationSuspended)
            ApplySupportColliderEnabledStateFromPathCount();
        return true;
    }

    bool CollapseSupportPathInPlace(int triId)
    {
        if (!playerSupportCollider2D || supportPathByTriangle == null || supportAliveSnapshot == null)
            return false;
        if (triId < 0 || triId >= supportPathByTriangle.Length)
            return false;

        int pathIndex = supportPathByTriangle[triId];
        if (pathIndex < 0)
        {
            supportAliveSnapshot[triId] = false;
            supportPathByTriangle[triId] = -1;
            return false;
        }

        int currentPathCount = playerSupportCollider2D.pathCount;
        if (pathIndex >= currentPathCount || currentPathCount <= 0)
        {
            supportAliveSnapshot[triId] = false;
            supportPathByTriangle[triId] = -1;
            return false;
        }

        Vector2 collapsedPoint = Vector2.zero;
        if (supportGeomValid != null &&
            triId >= 0 &&
            triId < supportGeomValid.Length &&
            supportGeomValid[triId])
            collapsedPoint = supportGeomP0[triId];

        supportCollapsedPathBuffer[0] = collapsedPoint;
        supportCollapsedPathBuffer[1] = collapsedPoint;
        supportCollapsedPathBuffer[2] = collapsedPoint;
        playerSupportCollider2D.SetPath(pathIndex, supportCollapsedPathBuffer);

        supportAliveSnapshot[triId] = false;
        supportPathByTriangle[triId] = -1;
        if (supportTriangleByPath != null &&
            pathIndex >= 0 &&
            pathIndex < supportTriangleByPath.Length)
            supportTriangleByPath[pathIndex] = -1;
        if (supportDirtyFlags != null && triId < supportDirtyFlags.Length)
            supportDirtyFlags[triId] = false;
        supportCollapsedPathCount++;
        return true;
    }

    int FindTriangleByPathIndex(int pathIndex, int exceptTriId)
    {
        if (supportPathByTriangle == null || pathIndex < 0)
            return -1;

        for (int i = 0; i < supportPathByTriangle.Length; i++)
        {
            if (i == exceptTriId)
                continue;
            if (supportPathByTriangle[i] == pathIndex)
                return i;
        }

        return -1;
    }

    void ConfigureSupportLayerCollisions()
    {
        if (!settings.isolateSupportLayerForPlayerOnly)
            return;

        int supportLayer = ResolveSupportLayer();
        int playerLayer = ResolvePlayerLayer();
        int projectileLayer = ResolveProjectileLayer();

        if (playerSupportRoot)
            playerSupportRoot.gameObject.layer = supportLayer;

        for (int layer = 0; layer < 32; layer++)
        {
            bool allow =
                layer == playerLayer ||
                (settings.supportAlsoCollideWithSupport && layer == supportLayer) ||
                (settings.supportAlsoCollideWithProjectile && layer == projectileLayer);
            Physics2D.IgnoreLayerCollision(supportLayer, layer, !allow);
        }

        supportCollisionMatrixConfigured = true;
    }

    int ResolvePlayerLayer()
    {
        return TriLayerUtil.ResolveLayerOrFallback(settings.playerLayerName, settings.playerLayerFallback);
    }

    int ResolveSupportLayer()
    {
        return TriLayerUtil.ResolveLayerOrFallback(settings.supportLayerName, settings.supportLayerFallback);
    }

    int ResolveProjectileLayer()
    {
        return TriLayerUtil.ResolveLayerOrFallback(settings.projectileLayerName, settings.projectileLayerFallback);
    }

    static float SignedArea(Vector2 a, Vector2 b, Vector2 c)
    {
        return (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
    }

    void RequestSyncTransforms(bool forceNow)
    {
        supportSyncPending = true;
        if (!forceNow && Time.time < nextSupportSyncAt)
            return;

        Physics2D.SyncTransforms();
        supportSyncPending = false;
        nextSupportSyncAt = Time.time + SyncTransformsMinInterval;
    }

    void SetSupportCompositeRuntimeEnabled(bool enabled)
    {
        if (playerSupportCollider2D)
            playerSupportCollider2D.usedByComposite = enabled;
        if (playerSupportComposite2D)
            playerSupportComposite2D.enabled = enabled;
    }

    void RestoreSupportColliderRuntimeEnabled()
    {
        ApplySupportColliderEnabledStateFromPathCount();
    }

    void ApplySupportColliderEnabledStateFromPathCount()
    {
        bool hasPath = playerSupportCollider2D && playerSupportCollider2D.pathCount > 0;
        if (playerSupportCollider2D)
            playerSupportCollider2D.enabled = hasPath;
        if (playerSupportComposite2D)
            playerSupportComposite2D.enabled = hasPath;
    }
}
