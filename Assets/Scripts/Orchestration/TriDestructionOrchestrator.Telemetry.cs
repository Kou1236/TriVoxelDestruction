using UnityEngine;

namespace TriVoxel.Runtime
{
    public partial class TriDestructionOrchestrator
    {
        int finalizeTelemetrySequence;
        bool finalizeTelemetryActive;
        int currentFinalizeTelemetrySequence;
        int currentFinalizeFrame;
        float currentFinalizeStartedAt;
        TriFractureSystem.FractureResolvePath currentFinalizeFracturePath;
        int currentFinalizeFractureRemovedCount;
        int currentFinalizeTipRemovedCount;
        int currentFinalizeSplitRemovedCount;
        bool currentFinalizeGeometryChanged;
        bool currentFinalizeApplyDeferred;
        bool currentFinalizeCollapseChunkSpawned;
        bool currentFinalizeSplitChunkSpawned;
        float currentFinalizeFractureMs;
        float currentFinalizeCollapseChunkMs;
        float currentFinalizeTipCleanupMs;
        float currentFinalizeSplitChunkMs;
        float currentFinalizePublishRemovedMs;
        float currentFinalizeRemovedEventMs;
        float currentFinalizeSupportRemovedMs;
        string currentFinalizeSupportRemovedSource;
        float currentFinalizeMeshApplyMs;
        float currentFinalizeRuntimeMeshAppliedEventMs;
        float currentFinalizeOutlineRebuildMs;
        float currentFinalizeSupportRuntimeEventMs;
        float currentFinalizeMeshColliderRebindMs;

        public string LastFinalizeTelemetrySummary { get; private set; } = string.Empty;
        public string LastSupportRebuildTelemetrySummary { get; private set; } = string.Empty;

        void BeginFinalizeTelemetry()
        {
            finalizeTelemetryActive = true;
            currentFinalizeTelemetrySequence = ++finalizeTelemetrySequence;
            currentFinalizeFrame = Time.frameCount;
            currentFinalizeStartedAt = Time.realtimeSinceStartup;
            currentFinalizeFracturePath = TriFractureSystem.FractureResolvePath.None;
            currentFinalizeFractureRemovedCount = 0;
            currentFinalizeTipRemovedCount = 0;
            currentFinalizeSplitRemovedCount = 0;
            currentFinalizeGeometryChanged = false;
            currentFinalizeApplyDeferred = false;
            currentFinalizeCollapseChunkSpawned = false;
            currentFinalizeSplitChunkSpawned = false;
            currentFinalizeFractureMs = 0f;
            currentFinalizeCollapseChunkMs = 0f;
            currentFinalizeTipCleanupMs = 0f;
            currentFinalizeSplitChunkMs = 0f;
            currentFinalizePublishRemovedMs = 0f;
            currentFinalizeRemovedEventMs = 0f;
            currentFinalizeSupportRemovedMs = 0f;
            currentFinalizeSupportRemovedSource = "none";
            currentFinalizeMeshApplyMs = 0f;
            currentFinalizeRuntimeMeshAppliedEventMs = 0f;
            currentFinalizeOutlineRebuildMs = 0f;
            currentFinalizeSupportRuntimeEventMs = 0f;
            currentFinalizeMeshColliderRebindMs = 0f;
            LastFinalizeTelemetrySummary = string.Empty;
        }

        void RecordFinalizeFractureStage(float elapsedMs, int fractureRemovedCount)
        {
            if (!finalizeTelemetryActive)
                return;

            currentFinalizeFractureMs += Mathf.Max(0f, elapsedMs);
            currentFinalizeFractureRemovedCount = Mathf.Max(0, fractureRemovedCount);
            if (fractureSystem)
                currentFinalizeFracturePath = fractureSystem.LastResolvePath;
        }

        void RecordFinalizeCollapseChunkStage(float elapsedMs, bool spawned)
        {
            if (!finalizeTelemetryActive)
                return;

            currentFinalizeCollapseChunkMs += Mathf.Max(0f, elapsedMs);
            currentFinalizeCollapseChunkSpawned |= spawned;
        }

        void RecordFinalizeTipCleanupStage(float elapsedMs, int tipRemovedCount)
        {
            if (!finalizeTelemetryActive)
                return;

            currentFinalizeTipCleanupMs += Mathf.Max(0f, elapsedMs);
            currentFinalizeTipRemovedCount = Mathf.Max(0, tipRemovedCount);
        }

        void RecordFinalizeSplitStage(float elapsedMs, int splitRemovedCount, bool spawnedAny)
        {
            if (!finalizeTelemetryActive)
                return;

            currentFinalizeSplitChunkMs += Mathf.Max(0f, elapsedMs);
            currentFinalizeSplitRemovedCount = Mathf.Max(0, splitRemovedCount);
            currentFinalizeSplitChunkSpawned |= spawnedAny;
        }

        void RecordFinalizeGeometryResult(bool geometryChanged)
        {
            if (!finalizeTelemetryActive)
                return;

            currentFinalizeGeometryChanged = geometryChanged;
        }

        void RecordFinalizeMeshApplyDeferred()
        {
            if (!finalizeTelemetryActive)
                return;

            currentFinalizeApplyDeferred = true;
        }

        void RecordFinalizePublishRemovedElapsed(float elapsedMs)
        {
            if (!finalizeTelemetryActive)
                return;

            currentFinalizePublishRemovedMs += Mathf.Max(0f, elapsedMs);
        }

        void RecordFinalizeRemovedEventElapsed(float elapsedMs)
        {
            if (!finalizeTelemetryActive)
                return;

            currentFinalizeRemovedEventMs += Mathf.Max(0f, elapsedMs);
        }

        public void ReportTrianglesRemovedSubscriberElapsed(string source, float elapsedMs)
        {
            if (!finalizeTelemetryActive)
                return;

            float safeElapsed = Mathf.Max(0f, elapsedMs);
            currentFinalizeRemovedEventMs += safeElapsed;
            if (string.Equals(source, "support-immediate", System.StringComparison.Ordinal) ||
                string.Equals(source, "support-dirty-mark", System.StringComparison.Ordinal) ||
                string.Equals(source, "support-full-rebuild", System.StringComparison.Ordinal) ||
                string.Equals(source, "support-collapse-handoff", System.StringComparison.Ordinal))
            {
                currentFinalizeSupportRemovedMs += safeElapsed;
                currentFinalizeSupportRemovedSource = source;
            }
        }

        void RecordFinalizeMeshApplyElapsed(float elapsedMs)
        {
            if (!finalizeTelemetryActive)
                return;

            currentFinalizeMeshApplyMs += Mathf.Max(0f, elapsedMs);
        }

        void RecordFinalizeRuntimeMeshAppliedEventElapsed(float elapsedMs)
        {
            if (!finalizeTelemetryActive)
                return;

            currentFinalizeRuntimeMeshAppliedEventMs += Mathf.Max(0f, elapsedMs);
        }

        public void ReportRuntimeMeshAppliedSubscriberElapsed(string source, float elapsedMs)
        {
            if (!finalizeTelemetryActive)
                return;

            float safeElapsed = Mathf.Max(0f, elapsedMs);
            if (string.Equals(source, "outline-rebuild", System.StringComparison.Ordinal))
            {
                currentFinalizeOutlineRebuildMs += safeElapsed;
                return;
            }

            if (string.Equals(source, "support-runtime-apply", System.StringComparison.Ordinal))
            {
                currentFinalizeSupportRuntimeEventMs += safeElapsed;
            }
        }

        void RecordFinalizeMeshColliderRebindElapsed(float elapsedMs)
        {
            if (!finalizeTelemetryActive)
                return;

            currentFinalizeMeshColliderRebindMs += Mathf.Max(0f, elapsedMs);
        }

        void CompleteFinalizeTelemetry()
        {
            if (!finalizeTelemetryActive)
                return;

            if (fractureSystem)
                currentFinalizeFracturePath = fractureSystem.LastResolvePath;

            float totalMs = Mathf.Max(0f, (Time.realtimeSinceStartup - currentFinalizeStartedAt) * 1000f);
            LastFinalizeTelemetrySummary =
                $"Finalize#{currentFinalizeTelemetrySequence} frame={currentFinalizeFrame} " +
                $"fracturePath={ResolveFracturePathLabel(currentFinalizeFracturePath)} " +
                $"fractureRemoved={currentFinalizeFractureRemovedCount} tipRemoved={currentFinalizeTipRemovedCount} splitRemoved={currentFinalizeSplitRemovedCount} " +
                $"geometryChanged={currentFinalizeGeometryChanged} applyDeferred={currentFinalizeApplyDeferred} " +
                $"collapseChunk={currentFinalizeCollapseChunkSpawned} splitChunk={currentFinalizeSplitChunkSpawned} " +
                $"fractureMs={currentFinalizeFractureMs:F3} collapseChunkMs={currentFinalizeCollapseChunkMs:F3} tipCleanupMs={currentFinalizeTipCleanupMs:F3} splitChunkMs={currentFinalizeSplitChunkMs:F3} " +
                $"publishRemovedMs={currentFinalizePublishRemovedMs:F3} removedEventMs={currentFinalizeRemovedEventMs:F3} supportRemovedMs={currentFinalizeSupportRemovedMs:F3} supportRemovedSource={currentFinalizeSupportRemovedSource} " +
                $"meshApplyMs={currentFinalizeMeshApplyMs:F3} runtimeMeshAppliedMs={currentFinalizeRuntimeMeshAppliedEventMs:F3} " +
                $"outlineRebuildMs={currentFinalizeOutlineRebuildMs:F3} supportRuntimeEventMs={currentFinalizeSupportRuntimeEventMs:F3} meshColliderRebindMs={currentFinalizeMeshColliderRebindMs:F3} totalMs={totalMs:F3}";

            finalizeTelemetryActive = false;
            if (UnityEngine.Application.isEditor || Debug.isDebugBuild)
                Debug.Log($"[TriDestructionOrchestrator] {LastFinalizeTelemetrySummary}", this);
        }

        static string ResolveFracturePathLabel(TriFractureSystem.FractureResolvePath path)
        {
            switch (path)
            {
                case TriFractureSystem.FractureResolvePath.DirtyComponent:
                    return "dirty-component";
                case TriFractureSystem.FractureResolvePath.Localized:
                    return "localized";
                case TriFractureSystem.FractureResolvePath.FullJobs:
                    return "full/jobs";
                case TriFractureSystem.FractureResolvePath.FullGlobal:
                    return "full/global";
                default:
                    return "none";
            }
        }

        void RecordSupportRebuildTelemetry(float elapsedMs)
        {
            float safeElapsed = Mathf.Max(0f, elapsedMs);
            LastSupportRebuildTelemetrySummary =
                $"SupportRebuild frame={Time.frameCount} elapsedMs={safeElapsed:F3}";
            if (UnityEngine.Application.isEditor || Debug.isDebugBuild)
                Debug.Log($"[TriDestructionOrchestrator] {LastSupportRebuildTelemetrySummary}", this);
        }
    }
}
