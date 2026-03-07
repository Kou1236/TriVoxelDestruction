using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime.Application.Support
{
    public sealed class TriSupportColliderMutationService
    {
        readonly TriSupportColliderContourBuilder contourBuilder = new TriSupportColliderContourBuilder();
        int[] pathByTriangle;
        int[] triangleByPath;
        bool[] aliveSnapshot;
        bool[] dirtyFlags;
        readonly List<int> dirtyTriangles = new List<int>(256);
        readonly List<Vector2> swapPathBuffer = new List<Vector2>(8);
        readonly Vector2[] collapsedPathBuffer = new Vector2[3];
        int collapsedPathCount;
        bool suppressCompactionFullRebuild;
        bool runtimeMutationSuspended;
        float nextCompactionFullRebuildAt;

        public bool HasPendingDirtyTriangles => dirtyTriangles.Count > 0;

        public void EnsureCapacity(int triangleCount, float compactionRebuildCooldown)
        {
            if (triangleCount <= 0)
                return;
            if (pathByTriangle != null &&
                pathByTriangle.Length == triangleCount &&
                triangleByPath != null &&
                triangleByPath.Length == triangleCount &&
                aliveSnapshot != null &&
                aliveSnapshot.Length == triangleCount &&
                dirtyFlags != null &&
                dirtyFlags.Length == triangleCount)
                return;

            pathByTriangle = new int[triangleCount];
            triangleByPath = new int[triangleCount];
            aliveSnapshot = new bool[triangleCount];
            dirtyFlags = new bool[triangleCount];
            for (int i = 0; i < triangleCount; i++)
            {
                pathByTriangle[i] = -1;
                triangleByPath[i] = -1;
            }
            dirtyTriangles.Clear();
            collapsedPathCount = 0;
            suppressCompactionFullRebuild = false;
            nextCompactionFullRebuildAt = Time.time + Mathf.Max(0f, compactionRebuildCooldown);
        }

        public void MarkTriangleDirty(int triangleId)
        {
            if (triangleId < 0 || dirtyFlags == null || triangleId >= dirtyFlags.Length)
                return;
            if (dirtyFlags[triangleId])
                return;

            dirtyFlags[triangleId] = true;
            dirtyTriangles.Add(triangleId);
        }

        public void ClearImmediate(TriSupportColliderRuntimeHandles handles, TriSupportColliderSyncPolicy syncPolicy)
        {
            PolygonCollider2D polygon = handles.PolygonCollider;
            if (!polygon)
                return;

            polygon.pathCount = 0;
            polygon.enabled = false;
            if (handles.CompositeCollider)
                handles.CompositeCollider.enabled = false;

            if (pathByTriangle != null)
            {
                for (int i = 0; i < pathByTriangle.Length; i++)
                    pathByTriangle[i] = -1;
            }
            if (triangleByPath != null)
            {
                for (int i = 0; i < triangleByPath.Length; i++)
                    triangleByPath[i] = -1;
            }
            if (aliveSnapshot != null)
            {
                for (int i = 0; i < aliveSnapshot.Length; i++)
                    aliveSnapshot[i] = false;
            }
            if (dirtyFlags != null)
            {
                for (int i = 0; i < dirtyFlags.Length; i++)
                    dirtyFlags[i] = false;
            }

            dirtyTriangles.Clear();
            collapsedPathCount = 0;
            suppressCompactionFullRebuild = false;
            runtimeMutationSuspended = false;
            nextCompactionFullRebuildAt = 0f;
            syncPolicy.Reset();
            syncPolicy.RequestSync(true);
        }

        public void CollapseDirtyTrianglesImmediate(
            TriSupportColliderRuntimeHandles handles,
            TriSupportColliderSyncPolicy syncPolicy)
        {
            PolygonCollider2D polygon = handles.PolygonCollider;
            if (!polygon || dirtyTriangles.Count == 0 || pathByTriangle == null || aliveSnapshot == null || dirtyFlags == null)
                return;

            bool anyColliderChanged = false;
            for (int i = 0; i < dirtyTriangles.Count; i++)
            {
                int triId = dirtyTriangles[i];
                if (triId < 0 || triId >= pathByTriangle.Length)
                    continue;
                if (!dirtyFlags[triId] || !aliveSnapshot[triId])
                    continue;

                if (RemoveSupportPathImmediate(triId, handles, true))
                    anyColliderChanged = true;
            }

            if (anyColliderChanged)
                syncPolicy.RequestSync(true);
        }

        public int RemoveTrianglesImmediate(
            IReadOnlyList<int> triangleIds,
            TriSupportColliderRuntimeHandles handles,
            TriSupportColliderSyncPolicy syncPolicy,
            bool forceSyncNow = true)
        {
            PolygonCollider2D polygon = handles.PolygonCollider;
            if (!polygon || triangleIds == null || triangleIds.Count == 0)
                return 0;

            bool suspendCompositeRebuild = !forceSyncNow && triangleIds.Count > 1;
            if (suspendCompositeRebuild)
            {
                runtimeMutationSuspended = true;
                handles.SetCompositeRuntimeEnabled(false);
            }

            int removedCount = 0;
            try
            {
                for (int i = 0; i < triangleIds.Count; i++)
                {
                    if (RemoveSupportPathImmediate(triangleIds[i], handles, false))
                        removedCount++;
                }
            }
            finally
            {
                if (suspendCompositeRebuild)
                {
                    runtimeMutationSuspended = false;
                    handles.ApplyEnabledStateFromPathCount();
                }
            }

            if (removedCount > 0)
                syncPolicy.RequestSync(forceSyncNow);

            return removedCount;
        }

        public void ForceFullRebuild(
            TriangleCell[] cells,
            TriSupportColliderRuntimeHandles handles,
            TriSupportColliderGeometryCache geometryCache,
            TriSupportCollider2DSettings settings,
            TriSupportColliderSyncPolicy syncPolicy,
            bool forceSyncNow = false)
        {
            if (cells == null)
                return;

            FullRebuildSupportCollider(cells, handles, geometryCache, settings, syncPolicy, forceSyncNow);
        }

        public void Rebuild(
            TriangleCell[] cells,
            TriSupportColliderRuntimeHandles handles,
            TriSupportColliderGeometryCache geometryCache,
            TriSupportCollider2DSettings settings,
            TriSupportColliderSyncPolicy syncPolicy)
        {
            if (cells == null)
                return;
            if (pathByTriangle == null || aliveSnapshot == null || dirtyFlags == null ||
                pathByTriangle.Length != cells.Length || aliveSnapshot.Length != cells.Length || dirtyFlags.Length != cells.Length)
            {
                FullRebuildSupportCollider(cells, handles, geometryCache, settings, syncPolicy, false);
                return;
            }

            if (RequiresInitialFullRebuild(cells, geometryCache))
            {
                FullRebuildSupportCollider(cells, handles, geometryCache, settings, syncPolicy, false);
                return;
            }

            if (dirtyTriangles.Count == 0)
                return;

            PolygonCollider2D polygon = handles.PolygonCollider;
            if (!polygon)
                return;

            int dirtyCountAtStart = dirtyTriangles.Count;
            int compactionThreshold = Mathf.Max(0, settings.supportCompactionCollapsedThreshold);
            if (dirtyCountAtStart > settings.supportDirtyProcessBudgetPerRebuild)
                suppressCompactionFullRebuild = true;

            bool needFullRebuild = false;
            bool anyColliderChanged = false;
            int processedCount = 0;
            int processBudget = Mathf.Max(1, settings.supportDirtyProcessBudgetPerRebuild);
            bool suspendCompositeRebuild = dirtyTriangles.Count > 1 && (polygon || handles.CompositeCollider);

            if (suspendCompositeRebuild)
            {
                runtimeMutationSuspended = true;
                handles.SetCompositeRuntimeEnabled(false);
            }

            try
            {
                while (dirtyTriangles.Count > 0 && processedCount < processBudget)
                {
                    int listLast = dirtyTriangles.Count - 1;
                    int triId = dirtyTriangles[listLast];
                    dirtyTriangles.RemoveAt(listLast);
                    if (triId < 0 || triId >= cells.Length)
                        continue;

                    dirtyFlags[triId] = false;

                    bool nowActive = cells[triId].alive && geometryCache.IsValid(triId);
                    bool wasActive = aliveSnapshot[triId];

                    if (!wasActive && nowActive)
                    {
                        needFullRebuild = true;
                        break;
                    }

                    if (wasActive && !nowActive && CollapseSupportPathInPlace(triId, polygon, geometryCache))
                        anyColliderChanged = true;

                    processedCount++;
                }
            }
            finally
            {
                if (suspendCompositeRebuild)
                {
                    runtimeMutationSuspended = false;
                    handles.ApplyEnabledStateFromPathCount();
                }
            }

            if (needFullRebuild)
            {
                ClearRemainingDirtyFlags();
                dirtyTriangles.Clear();
                FullRebuildSupportCollider(cells, handles, geometryCache, settings, syncPolicy, false);
                return;
            }

            if (dirtyTriangles.Count > 0)
            {
                if (anyColliderChanged)
                    syncPolicy.RequestSync(false);
                return;
            }

            if (settings.supportCompactionEnableFullRebuild &&
                !suppressCompactionFullRebuild &&
                compactionThreshold > 0 &&
                collapsedPathCount >= compactionThreshold)
            {
                bool tinyIncrementalBurst = processedCount <= 8;
                if (tinyIncrementalBurst && Time.time >= nextCompactionFullRebuildAt)
                {
                    FullRebuildSupportCollider(cells, handles, geometryCache, settings, syncPolicy, false);
                    return;
                }
            }

            if (anyColliderChanged)
                syncPolicy.RequestSync(false);
        }

        bool RequiresInitialFullRebuild(TriangleCell[] cells, TriSupportColliderGeometryCache geometryCache)
        {
            if (cells == null || geometryCache == null)
                return false;
            if (aliveSnapshot == null || pathByTriangle == null)
                return true;

            for (int i = 0; i < aliveSnapshot.Length; i++)
            {
                if (aliveSnapshot[i] || pathByTriangle[i] >= 0)
                    return false;
            }

            for (int i = 0; i < cells.Length; i++)
            {
                TriangleCell cell = cells[i];
                if (cell != null && cell.alive && geometryCache.IsValid(i))
                    return true;
            }

            return false;
        }

        void FullRebuildSupportCollider(
            TriangleCell[] cells,
            TriSupportColliderRuntimeHandles handles,
            TriSupportColliderGeometryCache geometryCache,
            TriSupportCollider2DSettings settings,
            TriSupportColliderSyncPolicy syncPolicy,
            bool forceSyncNow)
        {
            PolygonCollider2D polygon = handles.PolygonCollider;
            if (!polygon)
                return;

            bool suspendCompositeLink = polygon || handles.CompositeCollider;
            if (suspendCompositeLink)
            {
                runtimeMutationSuspended = true;
                handles.SetCompositeRuntimeEnabled(false);
            }

            int triCount = cells.Length;
            EnsureCapacity(triCount, settings.supportCompactionRebuildCooldown);
            try
            {
                for (int i = 0; i < triCount; i++)
                {
                    pathByTriangle[i] = -1;
                    triangleByPath[i] = -1;
                    aliveSnapshot[i] = false;
                    dirtyFlags[i] = false;
                }
                dirtyTriangles.Clear();
                collapsedPathCount = 0;
                suppressCompactionFullRebuild = false;

                int activeCount = 0;
                for (int i = 0; i < triCount; i++)
                {
                    bool isActive = cells[i].alive && geometryCache.IsValid(i);
                    aliveSnapshot[i] = isActive;
                    if (!isActive)
                        continue;
                    activeCount++;
                }

                if (activeCount <= 0)
                {
                    polygon.pathCount = 0;
                    handles.ApplyEnabledStateFromPathCount();
                    return;
                }

                contourBuilder.BuildPaths(polygon, cells, geometryCache);
            }
            finally
            {
                if (suspendCompositeLink)
                {
                    runtimeMutationSuspended = false;
                    handles.ApplyEnabledStateFromPathCount();
                }
            }

            syncPolicy.RequestSync(forceSyncNow);
        }

        void ClearRemainingDirtyFlags()
        {
            if (dirtyFlags == null)
                return;

            for (int i = 0; i < dirtyTriangles.Count; i++)
            {
                int triId = dirtyTriangles[i];
                if (triId >= 0 && triId < dirtyFlags.Length)
                    dirtyFlags[triId] = false;
            }
        }

        bool RemoveSupportPathImmediate(int triId, TriSupportColliderRuntimeHandles handles, bool applyEnabledStateImmediately)
        {
            PolygonCollider2D polygon = handles.PolygonCollider;
            if (!polygon || pathByTriangle == null || aliveSnapshot == null)
                return false;
            if (triId < 0 || triId >= pathByTriangle.Length)
                return false;

            int pathIndex = pathByTriangle[triId];
            if (pathIndex < 0)
            {
                aliveSnapshot[triId] = false;
                pathByTriangle[triId] = -1;
                return false;
            }

            int currentPathCount = polygon.pathCount;
            if (pathIndex >= currentPathCount || currentPathCount <= 0)
            {
                aliveSnapshot[triId] = false;
                pathByTriangle[triId] = -1;
                return false;
            }

            int lastPathIndex = currentPathCount - 1;
            if (pathIndex != lastPathIndex)
            {
                swapPathBuffer.Clear();
                polygon.GetPath(lastPathIndex, swapPathBuffer);
                if (swapPathBuffer.Count > 0)
                    polygon.SetPath(pathIndex, swapPathBuffer);

                int movedTriId = -1;
                if (triangleByPath != null && lastPathIndex >= 0 && lastPathIndex < triangleByPath.Length)
                    movedTriId = triangleByPath[lastPathIndex];
                if (movedTriId < 0 || movedTriId >= pathByTriangle.Length)
                    movedTriId = FindTriangleByPathIndex(lastPathIndex, triId);
                if (movedTriId >= 0 && movedTriId < pathByTriangle.Length)
                    pathByTriangle[movedTriId] = pathIndex;
                if (triangleByPath != null && pathIndex >= 0 && pathIndex < triangleByPath.Length)
                    triangleByPath[pathIndex] = movedTriId;
            }

            polygon.pathCount = lastPathIndex;
            if (triangleByPath != null && lastPathIndex >= 0 && lastPathIndex < triangleByPath.Length)
                triangleByPath[lastPathIndex] = -1;

            aliveSnapshot[triId] = false;
            pathByTriangle[triId] = -1;
            if (dirtyFlags != null && triId < dirtyFlags.Length)
                dirtyFlags[triId] = false;
            collapsedPathCount++;

            if (applyEnabledStateImmediately && !runtimeMutationSuspended)
                handles.ApplyEnabledStateFromPathCount();
            return true;
        }

        bool CollapseSupportPathInPlace(int triId, PolygonCollider2D polygon, TriSupportColliderGeometryCache geometryCache)
        {
            if (!polygon || pathByTriangle == null || aliveSnapshot == null)
                return false;
            if (triId < 0 || triId >= pathByTriangle.Length)
                return false;

            int pathIndex = pathByTriangle[triId];
            if (pathIndex < 0)
            {
                aliveSnapshot[triId] = false;
                pathByTriangle[triId] = -1;
                return false;
            }

            int currentPathCount = polygon.pathCount;
            if (pathIndex >= currentPathCount || currentPathCount <= 0)
            {
                aliveSnapshot[triId] = false;
                pathByTriangle[triId] = -1;
                return false;
            }

            Vector2 collapsedPoint = geometryCache.GetCollapsedPoint(triId);
            collapsedPathBuffer[0] = collapsedPoint;
            collapsedPathBuffer[1] = collapsedPoint;
            collapsedPathBuffer[2] = collapsedPoint;
            polygon.SetPath(pathIndex, collapsedPathBuffer);

            aliveSnapshot[triId] = false;
            pathByTriangle[triId] = -1;
            if (triangleByPath != null && pathIndex >= 0 && pathIndex < triangleByPath.Length)
                triangleByPath[pathIndex] = -1;
            if (dirtyFlags != null && triId < dirtyFlags.Length)
                dirtyFlags[triId] = false;
            collapsedPathCount++;
            return true;
        }

        int FindTriangleByPathIndex(int pathIndex, int exceptTriId)
        {
            if (pathByTriangle == null || pathIndex < 0)
                return -1;

            for (int i = 0; i < pathByTriangle.Length; i++)
            {
                if (i == exceptTriId)
                    continue;
                if (pathByTriangle[i] == pathIndex)
                    return i;
            }

            return -1;
        }
    }
}
