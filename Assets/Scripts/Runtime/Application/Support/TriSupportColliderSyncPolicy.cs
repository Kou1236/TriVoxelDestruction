using UnityEngine;

namespace TriVoxel.Runtime.Application.Support
{
    public sealed class TriSupportColliderSyncPolicy
    {
        const float SyncTransformsMinInterval = 0.05f;

        bool pending;
        float nextSyncAt;

        public void Reset()
        {
            pending = false;
            nextSyncAt = 0f;
        }

        public void RequestSync(bool forceNow)
        {
            pending = true;
            if (!forceNow && Time.time < nextSyncAt)
                return;

            Physics2D.SyncTransforms();
            pending = false;
            nextSyncAt = Time.time + SyncTransformsMinInterval;
        }

        public void FlushPendingIfDue()
        {
            if (!pending)
                return;

            RequestSync(false);
        }
    }
}
