using System.Collections.Generic;
using NUnit.Framework;
using TriVoxel.Runtime.Application.Destruction;

namespace TriVoxel.Tests.EditMode
{
    public class TriDeferredTipCleanupStateTests
    {
        [Test]
        public void Schedule_CapturesSeedSampleAndMarksPending()
        {
            TriDeferredTipCleanupState state = new TriDeferredTipCleanupState();
            List<int> seeds = new List<int> { 1, 2, 3, 4, 5 };

            state.Schedule(seeds, 3, 4, 0.1f);

            Assert.That(state.IsPending, Is.True);
            Assert.That(state.PendingSeeds.Count, Is.GreaterThan(0));
            Assert.That(state.PendingSeeds.Count, Is.LessThanOrEqualTo(4));
        }

        [Test]
        public void MarkCompletedNow_ClearsPendingSeeds()
        {
            TriDeferredTipCleanupState state = new TriDeferredTipCleanupState();
            state.Schedule(new List<int> { 0, 1, 2 }, 3, 6, 0f);

            state.MarkCompletedNow();

            Assert.That(state.IsPending, Is.False);
            Assert.That(state.PendingSeeds.Count, Is.EqualTo(0));
        }
    }
}
