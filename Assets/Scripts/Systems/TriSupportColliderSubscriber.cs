using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(TriDestructionOrchestrator), typeof(TriVoxelMeshContext))]
public class TriSupportColliderSubscriber : MonoBehaviour
{
    const int HeavyRemovalCompactionSuppressThreshold = 96;
    const float HeavyRemovalCompactionSuppressWindow = 0.22f;

    private TriDestructionOrchestrator orchestrator;
    private TriVoxelMeshContext context;
    private readonly TriSupportCollider2DService supportService = new TriSupportCollider2DService();
    private bool hasBuiltOnce;
    private bool hasPendingSupportDirty;
    private bool deferredRuntimeRebuildPending;
    private float deferredRuntimeRebuildPendingSince = -1f;
    private float nextSupportRebuildAt;
    private int pendingRemovedTriangleCount;
    private int recentRemovedTrianglesInWindow;
    private float suppressCompactionUntil;

    void Awake()
    {
        orchestrator = GetComponent<TriDestructionOrchestrator>();
        context = GetComponent<TriVoxelMeshContext>();
    }

    void OnEnable()
    {
        if (!orchestrator)
            orchestrator = GetComponent<TriDestructionOrchestrator>();

        if (!orchestrator)
            return;

        orchestrator.Initialized += OnInitialized;
        orchestrator.TrianglesRemoved += OnTrianglesRemoved;
        orchestrator.RuntimeMeshApplied += OnRuntimeMeshApplied;
    }

    void OnDisable()
    {
        if (!orchestrator)
            return;

        orchestrator.Initialized -= OnInitialized;
        orchestrator.TrianglesRemoved -= OnTrianglesRemoved;
        orchestrator.RuntimeMeshApplied -= OnRuntimeMeshApplied;
    }

    void OnInitialized()
    {
        context = GetComponent<TriVoxelMeshContext>();
        hasBuiltOnce = false;
        hasPendingSupportDirty = true; // ensure first runtime mesh applies initial support collider
        deferredRuntimeRebuildPending = false;
        deferredRuntimeRebuildPendingSince = -1f;
        nextSupportRebuildAt = 0f;
        pendingRemovedTriangleCount = 0;
        recentRemovedTrianglesInWindow = 0;
        suppressCompactionUntil = 0f;
        SyncServiceSettingsFromDetector();
    }

    void OnTrianglesRemoved(IReadOnlyList<int> removedTriangles)
    {
        if (removedTriangles == null || removedTriangles.Count == 0)
            return;

        SyncServiceSettingsFromDetector();

        int immediateCollapseThreshold = ResolveSupportImmediateCollapseBatchThreshold();
        bool useImmediateCollapse = hasBuiltOnce &&
                                    immediateCollapseThreshold > 0 &&
                                    removedTriangles.Count <= immediateCollapseThreshold;
        if (useImmediateCollapse)
        {
            supportService.RemoveTrianglesImmediate(removedTriangles, true);
            hasPendingSupportDirty = supportService.HasPendingDirtyTriangles;
            if (!hasPendingSupportDirty)
            {
                deferredRuntimeRebuildPending = false;
                deferredRuntimeRebuildPendingSince = -1f;
                nextSupportRebuildAt = 0f;
            }
            return;
        }

        hasPendingSupportDirty = true;
        pendingRemovedTriangleCount += removedTriangles.Count;
        recentRemovedTrianglesInWindow += removedTriangles.Count;
        if (recentRemovedTrianglesInWindow >= HeavyRemovalCompactionSuppressThreshold)
            suppressCompactionUntil = Time.time + HeavyRemovalCompactionSuppressWindow;
        for (int i = 0; i < removedTriangles.Count; i++)
            supportService.MarkTriangleDirty(removedTriangles[i]);
    }

    void OnRuntimeMeshApplied()
    {
        if (!context)
            context = GetComponent<TriVoxelMeshContext>();
        if (!context || context.cells == null || context.vertices == null)
            return;

        SyncServiceSettingsFromDetector();
        bool shouldRebuild = !hasBuiltOnce || (orchestrator.updatePlayerSupportAfterFracture && hasPendingSupportDirty);
        if (!shouldRebuild)
            return;

        if (!hasBuiltOnce)
        {
            RebuildSupportColliderNow();
            return;
        }

        deferredRuntimeRebuildPending = true;
        if (deferredRuntimeRebuildPendingSince < 0f)
            deferredRuntimeRebuildPendingSince = Time.time;
        if (nextSupportRebuildAt <= 0f)
            nextSupportRebuildAt = Time.time + ResolveSupportRebuildMinInterval();
    }

    void Update()
    {
        if (Time.time >= suppressCompactionUntil)
            recentRemovedTrianglesInWindow = 0;

        supportService.FlushPendingSyncIfDue();

        if (!hasBuiltOnce)
        {
            OnRuntimeMeshApplied();
            return;
        }

        if (!deferredRuntimeRebuildPending)
            return;

        bool maxDelayExceeded = deferredRuntimeRebuildPendingSince >= 0f &&
                                (Time.time - deferredRuntimeRebuildPendingSince) >= ResolveSupportRebuildMaxDelay();
        if (Time.time < nextSupportRebuildAt && !maxDelayExceeded)
            return;
        bool forceRebuildByMaxDelay = maxDelayExceeded;
        if (!forceRebuildByMaxDelay && orchestrator && !orchestrator.TryStartSupportRebuildWithinFrameBudget())
            return;

        deferredRuntimeRebuildPending = false;
        float rebuildStartAt = Time.realtimeSinceStartup;
        RebuildSupportColliderNow();
        if (orchestrator)
            orchestrator.ReportSupportRebuildElapsed((Time.realtimeSinceStartup - rebuildStartAt) * 1000f);
    }

    void SyncServiceSettingsFromDetector()
    {
        if (!orchestrator)
            return;

        TriSupportCollider2DSettings settings = orchestrator.BuildSupportColliderSettings();
        if (ShouldSuppressCompactionRebuild())
            settings.supportCompactionEnableFullRebuild = false;
        supportService.ApplySettings(settings);
    }

    void RebuildSupportColliderNow()
    {
        if (!context || context.cells == null || context.vertices == null)
            return;

        SyncServiceSettingsFromDetector();
        supportService.Rebuild(transform, context.cells, context.vertices);
        hasBuiltOnce = true;
        hasPendingSupportDirty = supportService.HasPendingDirtyTriangles;
        deferredRuntimeRebuildPending = hasPendingSupportDirty;
        if (hasPendingSupportDirty)
        {
            if (deferredRuntimeRebuildPendingSince < 0f)
                deferredRuntimeRebuildPendingSince = Time.time;
            nextSupportRebuildAt = Time.time + ResolveSupportRebuildMinInterval();
        }
        else
        {
            deferredRuntimeRebuildPendingSince = -1f;
            nextSupportRebuildAt = 0f;
        }
        pendingRemovedTriangleCount = 0;
    }

    float ResolveSupportRebuildMinInterval()
    {
        if (!orchestrator)
            return 0.05f;

        return Mathf.Max(0f, orchestrator.supportRebuildMinInterval);
    }

    float ResolveSupportRebuildMaxDelay()
    {
        if (!orchestrator)
            return 0.2f;

        return Mathf.Max(0f, orchestrator.supportRebuildMaxDelay);
    }

    int ResolveSupportImmediateCollapseBatchThreshold()
    {
        if (!orchestrator)
            return 0;

        return Mathf.Max(0, orchestrator.supportImmediateCollapseBatchThreshold);
    }

    bool ShouldSuppressCompactionRebuild()
    {
        if (orchestrator && orchestrator.PendingStressHitCount > 0)
            return true;

        return Time.time < suppressCompactionUntil &&
               recentRemovedTrianglesInWindow >= HeavyRemovalCompactionSuppressThreshold;
    }
}
