using UnityEngine;

namespace TriVoxel.Runtime.Application.Destruction
{
    public sealed class TriRuntimeMeshSyncState
    {
        bool deferredRuntimeApplyPending;
        bool deferredRuntimeApplyGeometryChanged;
        bool deferredRuntimeApplyForceMeshAppliedEvent;
        bool meshColliderRebindPending;
        float nextMeshColliderRebindAt;
        float meshColliderRebindPendingSince = -1f;

        public bool HasDeferredRuntimeApply => deferredRuntimeApplyPending;
        public bool HasPendingMeshColliderRebind => meshColliderRebindPending;

        public void DeferRuntimeApply(bool geometryChanged, bool forceRuntimeMeshAppliedEvent)
        {
            deferredRuntimeApplyPending = true;
            deferredRuntimeApplyGeometryChanged = deferredRuntimeApplyGeometryChanged || geometryChanged;
            deferredRuntimeApplyForceMeshAppliedEvent = deferredRuntimeApplyForceMeshAppliedEvent || forceRuntimeMeshAppliedEvent;
        }

        public bool TryConsumeDeferredRuntimeApply(out bool geometryChanged, out bool forceRuntimeMeshAppliedEvent)
        {
            geometryChanged = deferredRuntimeApplyGeometryChanged;
            forceRuntimeMeshAppliedEvent = deferredRuntimeApplyForceMeshAppliedEvent;
            if (!deferredRuntimeApplyPending)
                return false;

            deferredRuntimeApplyPending = false;
            deferredRuntimeApplyGeometryChanged = false;
            deferredRuntimeApplyForceMeshAppliedEvent = false;
            return true;
        }

        public void RequestMeshColliderRebind(float rebindInterval)
        {
            if (!meshColliderRebindPending)
                meshColliderRebindPendingSince = Time.time;
            meshColliderRebindPending = true;
            nextMeshColliderRebindAt = Time.time + Mathf.Max(0f, rebindInterval);
        }

        public bool ShouldFlushMeshColliderRebind(bool forceNow, float rebindInterval, float maxDelay)
        {
            if (!meshColliderRebindPending)
                return false;

            bool maxDelayExceeded = meshColliderRebindPendingSince >= 0f &&
                                    (Time.time - meshColliderRebindPendingSince) >= Mathf.Max(0f, maxDelay);
            if (forceNow)
                return true;

            return Time.time >= nextMeshColliderRebindAt || maxDelayExceeded;
        }

        public bool HasMeshColliderRebindExceededMaxDelay(float maxDelay)
        {
            if (!meshColliderRebindPending)
                return false;

            return meshColliderRebindPendingSince >= 0f &&
                   (Time.time - meshColliderRebindPendingSince) >= Mathf.Max(0f, maxDelay);
        }

        public void MarkMeshColliderRebound(float rebindInterval)
        {
            meshColliderRebindPending = false;
            meshColliderRebindPendingSince = -1f;
            nextMeshColliderRebindAt = Time.time + Mathf.Max(0f, rebindInterval);
        }

        public void ClearMeshColliderRebind()
        {
            meshColliderRebindPending = false;
            meshColliderRebindPendingSince = -1f;
            nextMeshColliderRebindAt = 0f;
        }
    }
}
