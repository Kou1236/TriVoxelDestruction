using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime.Application.Destruction
{
    public sealed class TriDeferredTipCleanupState
    {
        readonly List<int> pendingSeeds = new List<int>(96);
        readonly List<int> sampleBuffer = new List<int>(160);

        public bool IsPending { get; private set; }
        public float EarliestAt { get; private set; }
        public float LastCompletedAt { get; private set; } = -1000f;
        public IReadOnlyList<int> PendingSeeds => pendingSeeds;

        public bool ShouldCoalesce(float minInterval)
        {
            return Mathf.Max(0f, minInterval) > 0f &&
                   (Time.time - LastCompletedAt) < Mathf.Max(0f, minInterval);
        }

        public void Schedule(IReadOnlyList<int> seeds, int seedSampleMax, int maxPendingSeedCount, float delaySeconds)
        {
            if (seeds == null || seeds.Count == 0)
                return;

            BuildSeedSample(seeds, Mathf.Max(1, seedSampleMax), sampleBuffer);
            if (sampleBuffer.Count == 0)
                return;

            int capacityLeft = Mathf.Max(1, maxPendingSeedCount) - pendingSeeds.Count;
            if (capacityLeft > 0)
            {
                int copyCount = Mathf.Min(capacityLeft, sampleBuffer.Count);
                for (int i = 0; i < copyCount; i++)
                    pendingSeeds.Add(sampleBuffer[i]);
            }

            IsPending = pendingSeeds.Count > 0;
            if (IsPending)
            {
                EarliestAt = Mathf.Max(
                    EarliestAt,
                    Time.time + Mathf.Max(0f, delaySeconds));
            }
        }

        public void ClearPending()
        {
            IsPending = false;
            EarliestAt = 0f;
            pendingSeeds.Clear();
        }

        public void MarkCompletedNow()
        {
            LastCompletedAt = Time.time;
            ClearPending();
        }

        static void BuildSeedSample(IReadOnlyList<int> source, int maxCount, List<int> output)
        {
            output.Clear();
            if (source == null || source.Count == 0 || maxCount <= 0)
                return;

            if (source.Count <= maxCount)
            {
                for (int i = 0; i < source.Count; i++)
                    output.Add(source[i]);
                return;
            }

            int stride = Mathf.Max(1, source.Count / maxCount);
            for (int i = 0; i < source.Count && output.Count < maxCount; i += stride)
                output.Add(source[i]);

            int last = source[source.Count - 1];
            if (output.Count < maxCount && (output.Count == 0 || output[output.Count - 1] != last))
                output.Add(last);
        }
    }
}
