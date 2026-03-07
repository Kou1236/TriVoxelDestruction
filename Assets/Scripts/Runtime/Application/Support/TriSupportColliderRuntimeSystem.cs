using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime.Application.Support
{
    public sealed class TriSupportColliderRuntimeSystem
    {
        TriSupportCollider2DSettings settings = new TriSupportCollider2DSettings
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

        readonly TriSupportColliderRuntimeHandles runtimeHandles = new TriSupportColliderRuntimeHandles();
        readonly TriSupportColliderGeometryCache geometryCache = new TriSupportColliderGeometryCache();
        readonly TriSupportColliderMutationService mutationService = new TriSupportColliderMutationService();
        readonly TriSupportColliderSyncPolicy syncPolicy = new TriSupportColliderSyncPolicy();
        Transform lastOwner;
        TriangleCell[] lastCells;
        Vector3[] lastVerts;
        bool hasPendingDirtyTriangles;

        public bool HasPendingDirtyTriangles => hasPendingDirtyTriangles;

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
            runtimeHandles.ResetCollisionConfiguration();
        }

        public void MarkTriangleDirty(int triangleId)
        {
            hasPendingDirtyTriangles = true;
        }

        public void Rebuild(Transform owner, TriangleCell[] cells, Vector3[] verts)
        {
            if (!settings.generatePlayerSupportCollider || owner == null || cells == null || verts == null)
                return;
            if (!runtimeHandles.Ensure(owner, settings))
                return;

            CacheContext(owner, cells, verts);
            geometryCache.Ensure(cells, verts);
            mutationService.EnsureCapacity(cells.Length, settings.supportCompactionRebuildCooldown);
            mutationService.ForceFullRebuild(cells, runtimeHandles, geometryCache, settings, syncPolicy, false);
            hasPendingDirtyTriangles = false;
            runtimeHandles.EnsureCollisionConfiguration(settings);
        }

        public void ForceFullRebuildImmediate(Transform owner, TriangleCell[] cells, Vector3[] verts, bool forceSyncNow = true)
        {
            if (!settings.generatePlayerSupportCollider || owner == null || cells == null || verts == null)
                return;
            if (!runtimeHandles.Ensure(owner, settings))
                return;

            CacheContext(owner, cells, verts);
            geometryCache.Ensure(cells, verts);
            mutationService.EnsureCapacity(cells.Length, settings.supportCompactionRebuildCooldown);
            mutationService.ForceFullRebuild(cells, runtimeHandles, geometryCache, settings, syncPolicy, forceSyncNow);
            hasPendingDirtyTriangles = false;
            runtimeHandles.EnsureCollisionConfiguration(settings);
        }

        public void ClearImmediate()
        {
            mutationService.ClearImmediate(runtimeHandles, syncPolicy);
            hasPendingDirtyTriangles = false;
        }

        public void CollapseDirtyTrianglesImmediate()
        {
            if (hasPendingDirtyTriangles)
                RebuildCachedContext(true);
        }

        public int RemoveTrianglesImmediate(IReadOnlyList<int> triangleIds, bool forceSyncNow = true)
        {
            if (triangleIds == null || triangleIds.Count == 0)
                return 0;

            if (hasPendingDirtyTriangles)
                RebuildCachedContext(forceSyncNow);
            return triangleIds.Count;
        }

        public void FlushPendingSyncIfDue()
        {
            syncPolicy.FlushPendingIfDue();
        }

        void CacheContext(Transform owner, TriangleCell[] cells, Vector3[] verts)
        {
            lastOwner = owner;
            lastCells = cells;
            lastVerts = verts;
        }

        void RebuildCachedContext(bool forceSyncNow)
        {
            if (!lastOwner || lastCells == null || lastVerts == null)
                return;

            ForceFullRebuildImmediate(lastOwner, lastCells, lastVerts, forceSyncNow);
        }
    }
}
