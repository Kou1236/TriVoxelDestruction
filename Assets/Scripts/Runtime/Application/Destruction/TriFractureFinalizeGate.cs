using UnityEngine;

namespace TriVoxel.Runtime.Application.Destruction
{
    public sealed class TriFractureFinalizeGate
    {
        public bool IsPending { get; private set; }
        public float PendingSince { get; private set; } = -1f;
        public float NextAllowedAt { get; private set; }

        public void MarkPending()
        {
            if (!IsPending)
                PendingSince = Time.time;

            IsPending = true;
        }

        public void ClearPending()
        {
            IsPending = false;
            PendingSince = -1f;
        }

        public bool HasExceededMaxDelay(float maxDelay)
        {
            if (!IsPending || PendingSince < 0f)
                return false;

            return (Time.time - PendingSince) >= Mathf.Max(0f, maxDelay);
        }

        public bool ShouldDelayByInterval(float minInterval, float maxDelay)
        {
            if (Mathf.Max(0f, minInterval) <= 0f)
                return false;

            return Time.time < NextAllowedAt && !HasExceededMaxDelay(maxDelay);
        }

        public void MarkFinalized(float minInterval)
        {
            NextAllowedAt = Time.time + Mathf.Max(0f, minInterval);
        }
    }
}
