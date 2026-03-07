using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public partial class TriFractureSystem
    {
        public enum FractureResolvePath
        {
            None,
            DirtyComponent,
            Localized,
            FullJobs,
            FullGlobal
        }

        int fractureResolveSequence;
        int currentResolveSequence;
        int currentResolveChangedTriangleCount;
        int currentResolveBrokenEdgeCount;
        int currentResolveDirtyComponentCount;
        int currentResolveDirtyTriangleBudget;
        int currentResolveLocalSeedCount;
        int currentResolveLocalVisitedCount;
        string currentResolveFallbackSummary;
        int totalResolveCount;
        int dirtyComponentResolveCount;
        int localizedResolveCount;
        int fullJobsResolveCount;
        int fullGlobalResolveCount;
        int resolveFallbackCount;

        public FractureResolvePath LastResolvePath { get; private set; }
        public string LastResolveTelemetrySummary { get; private set; } = string.Empty;
        public string ResolveTelemetryTotalsSummary { get; private set; } = string.Empty;

        void BeginResolveTelemetry(IReadOnlyList<int> changedTriangles, IReadOnlyList<int> brokenEdges)
        {
            currentResolveSequence = ++fractureResolveSequence;
            currentResolveChangedTriangleCount = changedTriangles != null ? changedTriangles.Count : 0;
            currentResolveBrokenEdgeCount = brokenEdges != null ? brokenEdges.Count : 0;
            currentResolveDirtyComponentCount = 0;
            currentResolveDirtyTriangleBudget = 0;
            currentResolveLocalSeedCount = 0;
            currentResolveLocalVisitedCount = 0;
            currentResolveFallbackSummary = null;
            LastResolvePath = FractureResolvePath.None;
            LastResolveTelemetrySummary = string.Empty;
        }

        void RecordDirtyComponentTelemetry(int componentCount, int triangleBudget)
        {
            if (componentCount > currentResolveDirtyComponentCount)
                currentResolveDirtyComponentCount = componentCount;
            if (triangleBudget > currentResolveDirtyTriangleBudget)
                currentResolveDirtyTriangleBudget = triangleBudget;
        }

        void RecordLocalizedTelemetry(int seedCount, int visitedTriangleCount)
        {
            if (seedCount > currentResolveLocalSeedCount)
                currentResolveLocalSeedCount = seedCount;
            if (visitedTriangleCount > currentResolveLocalVisitedCount)
                currentResolveLocalVisitedCount = visitedTriangleCount;
        }

        void AppendResolveFallback(string reason)
        {
            if (string.IsNullOrEmpty(reason))
                return;

            if (string.IsNullOrEmpty(currentResolveFallbackSummary))
            {
                currentResolveFallbackSummary = reason;
                return;
            }

            if (currentResolveFallbackSummary.Contains(reason))
                return;

            currentResolveFallbackSummary += " | " + reason;
        }

        void CompleteResolveTelemetry(FractureResolvePath path)
        {
            LastResolvePath = path;
            totalResolveCount++;
            switch (path)
            {
                case FractureResolvePath.DirtyComponent:
                    dirtyComponentResolveCount++;
                    break;
                case FractureResolvePath.Localized:
                    localizedResolveCount++;
                    break;
                case FractureResolvePath.FullJobs:
                    fullJobsResolveCount++;
                    break;
                case FractureResolvePath.FullGlobal:
                    fullGlobalResolveCount++;
                    break;
            }

            int removedCount = lastRemovedTriangles != null ? lastRemovedTriangles.Count : 0;
            string fallback = string.IsNullOrEmpty(currentResolveFallbackSummary) ? "none" : currentResolveFallbackSummary;
            if (!string.IsNullOrEmpty(currentResolveFallbackSummary))
                resolveFallbackCount++;

            string pathLabel = ResolvePathLabel(path);
            ResolveTelemetryTotalsSummary =
                $"totals total={totalResolveCount} dirtyComponent={dirtyComponentResolveCount} localized={localizedResolveCount} fullJobs={fullJobsResolveCount} fullGlobal={fullGlobalResolveCount} fallbackResolves={resolveFallbackCount}";
            LastResolveTelemetrySummary =
                $"Resolve#{currentResolveSequence} path={pathLabel} removed={removedCount} changed={currentResolveChangedTriangleCount} brokenEdges={currentResolveBrokenEdgeCount} dirtyComponents={currentResolveDirtyComponentCount} dirtyTriangles={currentResolveDirtyTriangleBudget} localSeeds={currentResolveLocalSeedCount} localVisited={currentResolveLocalVisitedCount} fallback={fallback} {ResolveTelemetryTotalsSummary}";

            if (UnityEngine.Application.isEditor || Debug.isDebugBuild)
                Debug.Log($"[TriFractureSystem] {LastResolveTelemetrySummary}", this);
        }

        static string ResolvePathLabel(FractureResolvePath path)
        {
            switch (path)
            {
                case FractureResolvePath.DirtyComponent:
                    return "dirty-component";
                case FractureResolvePath.Localized:
                    return "localized";
                case FractureResolvePath.FullJobs:
                    return "full/jobs";
                case FractureResolvePath.FullGlobal:
                    return "full/global";
                default:
                    return "none";
            }
        }
    }
}
