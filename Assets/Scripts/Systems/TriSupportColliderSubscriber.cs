using System.Collections.Generic;
using UnityEngine;
using TriVoxel.Runtime.Application.Support;

namespace TriVoxel.Runtime
{
    [RequireComponent(typeof(TriDestructionOrchestrator), typeof(TriVoxelMeshContext))]
    public class TriSupportColliderSubscriber : MonoBehaviour
    {
        const int HeavyRemovalCompactionSuppressThreshold = 96;
        const float HeavyRemovalCompactionSuppressWindow = 0.22f;
        const int MassiveCollapseDeferredFullRebuildThreshold = 320;
        const float MassiveCollapseDeferredFullRebuildDelay = 0.35f;

        private TriDestructionOrchestrator orchestrator;
        private TriVoxelMeshContext context;
        private readonly TriSupportColliderRuntimeSystem supportRuntimeSystem = new TriSupportColliderRuntimeSystem();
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

            orchestrator.RuntimeInitialized += OnRuntimeInitialized;
            orchestrator.TrianglesRemovedBatch += OnTrianglesRemovedBatch;
            orchestrator.RuntimeMeshCommitted += OnRuntimeMeshCommitted;
        }

        void OnDisable()
        {
            if (!orchestrator)
                return;

            orchestrator.RuntimeInitialized -= OnRuntimeInitialized;
            orchestrator.TrianglesRemovedBatch -= OnTrianglesRemovedBatch;
            orchestrator.RuntimeMeshCommitted -= OnRuntimeMeshCommitted;
        }

        void OnRuntimeInitialized(TriTerrainRuntimeInitializedEvent runtimeEvent)
        {
            context = runtimeEvent.Context ? runtimeEvent.Context : GetComponent<TriVoxelMeshContext>();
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

        void OnTrianglesRemovedBatch(TriTrianglesRemovedBatchEvent batchEvent)
        {
            float telemetryStartAt = Time.realtimeSinceStartup;
            string telemetrySource = "support-dirty-mark";
            try
            {
                IReadOnlyList<int> removedTriangles = batchEvent.RemovedTriangles;
                if (removedTriangles == null || removedTriangles.Count == 0)
                    return;

                SyncServiceSettingsFromDetector();
                MarkRemovedTrianglesDirty(removedTriangles);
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

        void MarkRemovedTrianglesDirty(IReadOnlyList<int> removedTriangles)
        {
            hasPendingSupportDirty = true;
            pendingRemovedTriangleCount += removedTriangles.Count;
            if (pendingRemovedTriangleCount >= MassiveCollapseDeferredFullRebuildThreshold)
                deferredFullRebuildPending = true;
            recentRemovedTrianglesInWindow += removedTriangles.Count;
            if (recentRemovedTrianglesInWindow >= HeavyRemovalCompactionSuppressThreshold)
                suppressCompactionUntil = Time.time + HeavyRemovalCompactionSuppressWindow;
            for (int i = 0; i < removedTriangles.Count; i++)
                supportRuntimeSystem.MarkTriangleDirty(removedTriangles[i]);
        }

        void CollapseDirtySupportPathsNow()
        {
            if (!hasBuiltOnce)
                return;

            supportRuntimeSystem.CollapseDirtyTrianglesImmediate();
            hasPendingSupportDirty = supportRuntimeSystem.HasPendingDirtyTriangles;
        }

        void OnRuntimeMeshCommitted(TriRuntimeMeshAppliedEvent runtimeEvent)
        {
            float telemetryStartAt = Time.realtimeSinceStartup;
            string telemetrySource = "support-runtime-apply";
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

                telemetrySource = "support-runtime-full-rebuild";
                RebuildSupportColliderImmediately();
            }
            finally
            {
                if (orchestrator)
                {
                    float elapsedMs = (Time.realtimeSinceStartup - telemetryStartAt) * 1000f;
                    orchestrator.ReportRuntimeMeshAppliedSubscriberElapsed(telemetrySource, elapsedMs);
                }
            }
        }

        void Update()
        {
            if (Time.time >= suppressCompactionUntil)
                recentRemovedTrianglesInWindow = 0;

            supportRuntimeSystem.FlushPendingSyncIfDue();

            if (!hasBuiltOnce)
            {
                OnRuntimeMeshCommitted(default);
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
            supportRuntimeSystem.ApplySettings(settings);
        }

        void RebuildSupportColliderNow()
        {
            if (!context || context.cells == null || context.vertices == null)
                return;

            SyncServiceSettingsFromDetector();
            if (deferredFullRebuildPending)
            {
                supportRuntimeSystem.ForceFullRebuildImmediate(transform, context.cells, context.vertices, false);
                deferredFullRebuildPending = false;
            }
            else
            {
                supportRuntimeSystem.Rebuild(transform, context.cells, context.vertices);
            }
            hasBuiltOnce = true;
            hasPendingSupportDirty = supportRuntimeSystem.HasPendingDirtyTriangles;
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

        void RebuildSupportColliderImmediately()
        {
            if (!context || context.cells == null || context.vertices == null)
                return;

            SyncServiceSettingsFromDetector();
            supportRuntimeSystem.ForceFullRebuildImmediate(transform, context.cells, context.vertices, true);
            hasBuiltOnce = true;
            hasPendingSupportDirty = false;
            deferredRuntimeRebuildPending = false;
            deferredRuntimeRebuildPendingSince = -1f;
            nextSupportRebuildAt = 0f;
            pendingRemovedTriangleCount = 0;
            recentRemovedTrianglesInWindow = 0;
            suppressCompactionUntil = 0f;
            deferredFullRebuildPending = false;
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

        int ResolveSupportImmediateFullRebuildThreshold(int immediateCollapseThreshold)
        {
            if (!orchestrator)
                return Mathf.Max(immediateCollapseThreshold + 1, 24);

            return Mathf.Max(
                immediateCollapseThreshold + 1,
                Mathf.Max(24, orchestrator.supportDirtyProcessMinBudgetPerRebuild));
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

}
