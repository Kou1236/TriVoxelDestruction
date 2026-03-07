using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(TriDestructionOrchestrator), typeof(TriVoxelMeshContext))]
public class TriSupportColliderSubscriber : MonoBehaviour
{
    const int HeavyRemovalCompactionSuppressThreshold = 96;
    const float HeavyRemovalCompactionSuppressWindow = 0.22f;
    const int MassiveCollapseDeferredFullRebuildThreshold = 320;
    const float MassiveCollapseDeferredFullRebuildDelay = 0.35f;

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
    private bool deferredFullRebuildPending;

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
        deferredFullRebuildPending = false;
        SyncServiceSettingsFromDetector();
    }

    void OnTrianglesRemoved(IReadOnlyList<int> removedTriangles)
    {
        float telemetryStartAt = Time.realtimeSinceStartup;
        string telemetrySource = "support-dirty-mark";
        try
        {
            if (removedTriangles == null || removedTriangles.Count == 0)
                return;

            SyncServiceSettingsFromDetector();

            bool forceImmediateCollapse =
                orchestrator != null &&
                orchestrator.ConsumeForceImmediateSupportRemovalForNextRemovedBatch();
            int immediateCollapseThreshold = ResolveSupportImmediateCollapseBatchThreshold();
            bool useImmediateCollapse =
                hasBuiltOnce &&
                (forceImmediateCollapse ||
                 (immediateCollapseThreshold > 0 && removedTriangles.Count <= immediateCollapseThreshold));
            bool preferCollapseHandoff =
                forceImmediateCollapse &&
                removedTriangles.Count > Mathf.Max(HeavyRemovalCompactionSuppressThreshold, immediateCollapseThreshold);
            if (useImmediateCollapse)
            {
                if (preferCollapseHandoff)
                {
                    telemetrySource = "support-collapse-handoff";
                    hasPendingSupportDirty = true;
                    pendingRemovedTriangleCount += removedTriangles.Count;
                    if (pendingRemovedTriangleCount >= MassiveCollapseDeferredFullRebuildThreshold)
                        deferredFullRebuildPending = true;
                    recentRemovedTrianglesInWindow += removedTriangles.Count;
                    if (recentRemovedTrianglesInWindow >= HeavyRemovalCompactionSuppressThreshold)
                        suppressCompactionUntil = Time.time + HeavyRemovalCompactionSuppressWindow;
                    for (int i = 0; i < removedTriangles.Count; i++)
                        supportService.MarkTriangleDirty(removedTriangles[i]);
                }
                else
                {
                    telemetrySource = "support-immediate";
                    bool forceSyncNow =
                        !forceImmediateCollapse ||
                        removedTriangles.Count <= Mathf.Max(HeavyRemovalCompactionSuppressThreshold, immediateCollapseThreshold);
                    supportService.RemoveTrianglesImmediate(removedTriangles, forceSyncNow);
                }
                hasPendingSupportDirty = supportService.HasPendingDirtyTriangles;
                if (!hasPendingSupportDirty)
                {
                    deferredRuntimeRebuildPending = false;
                    deferredRuntimeRebuildPendingSince = -1f;
                    nextSupportRebuildAt = 0f;
                    deferredFullRebuildPending = false;
                }
                return;
            }

            hasPendingSupportDirty = true;
            pendingRemovedTriangleCount += removedTriangles.Count;
            if (pendingRemovedTriangleCount >= MassiveCollapseDeferredFullRebuildThreshold)
                deferredFullRebuildPending = true;
            recentRemovedTrianglesInWindow += removedTriangles.Count;
            if (recentRemovedTrianglesInWindow >= HeavyRemovalCompactionSuppressThreshold)
                suppressCompactionUntil = Time.time + HeavyRemovalCompactionSuppressWindow;
            for (int i = 0; i < removedTriangles.Count; i++)
                supportService.MarkTriangleDirty(removedTriangles[i]);
        }
        finally
        {
            if (orchestrator)
            {
                float elapsedMs = (Time.realtimeSinceStartup - telemetryStartAt) * 1000f;
                orchestrator.ReportTrianglesRemovedSubscriberElapsed(telemetrySource, elapsedMs);
            }
        }
    }

    void OnRuntimeMeshApplied()
    {
        float telemetryStartAt = Time.realtimeSinceStartup;
        try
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
            float nextDelay = deferredFullRebuildPending
                ? Mathf.Max(MassiveCollapseDeferredFullRebuildDelay, ResolveSupportRebuildMaxDelay())
                : ResolveSupportRebuildMinInterval();
            nextSupportRebuildAt = Time.time + Mathf.Max(0f, nextDelay);
        }
        finally
        {
            if (orchestrator)
            {
                float elapsedMs = (Time.realtimeSinceStartup - telemetryStartAt) * 1000f;
                orchestrator.ReportRuntimeMeshAppliedSubscriberElapsed("support-runtime-apply", elapsedMs);
            }
        }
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
        if (!deferredFullRebuildPending && ShouldThrottleDeferredRebuildBudget())
        {
            int throttledBudget = Mathf.Clamp(
                orchestrator.supportDirtyProcessMinBudgetPerRebuild,
                1,
                settings.supportDirtyProcessBudgetPerRebuild);
            settings.supportDirtyProcessBudgetPerRebuild = throttledBudget;
        }
        supportService.ApplySettings(settings);
    }

    void RebuildSupportColliderNow()
    {
        if (!context || context.cells == null || context.vertices == null)
            return;

        SyncServiceSettingsFromDetector();
        if (deferredFullRebuildPending)
        {
            supportService.ForceFullRebuildImmediate(transform, context.cells, context.vertices, false);
            deferredFullRebuildPending = false;
        }
        else
        {
            supportService.Rebuild(transform, context.cells, context.vertices);
        }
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
            pendingRemovedTriangleCount = 0;
            deferredFullRebuildPending = false;
        }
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

    bool ShouldThrottleDeferredRebuildBudget()
    {
        if (!deferredRuntimeRebuildPending || pendingRemovedTriangleCount <= 0)
            return false;

        int threshold = Mathf.Max(HeavyRemovalCompactionSuppressThreshold, ResolveSupportImmediateCollapseBatchThreshold());
        return pendingRemovedTriangleCount >= threshold;
    }
}

