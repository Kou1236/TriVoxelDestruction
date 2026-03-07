using NUnit.Framework;
using TriVoxel.Runtime.Application.Destruction;

namespace TriVoxel.Tests.EditMode
{
    public class TriTopologyBatchTrackerTests
    {
        [Test]
        public void DeduplicatesAndClearsPerBatch()
        {
            TriTopologyBatchTracker tracker = new TriTopologyBatchTracker();
            tracker.ResetForTopology(4, 3);

            Assert.That(tracker.TryRecordDamageTouchedTriangle(1, 4), Is.True);
            Assert.That(tracker.TryRecordDamageTouchedTriangle(1, 4), Is.False);
            Assert.That(tracker.TryRecordDamageBrokenEdge(2, 3), Is.True);
            tracker.MarkDamageBatchEdgeBroken();

            Assert.That(tracker.DamageTouchedTriangleCount, Is.EqualTo(1));
            Assert.That(tracker.DamageBrokenEdgeCount, Is.EqualTo(1));
            Assert.That(tracker.DamageBatchEdgeBroken, Is.True);

            tracker.BeginDamageBatch(4, 3);

            Assert.That(tracker.DamageTouchedTriangleCount, Is.Zero);
            Assert.That(tracker.DamageBrokenEdgeCount, Is.Zero);
            Assert.That(tracker.DamageBatchEdgeBroken, Is.False);

            Assert.That(tracker.TryRecordRemovedTriangle(2, 4), Is.True);
            Assert.That(tracker.TryRecordRemovedTriangle(2, 4), Is.False);
            Assert.That(tracker.RemovedTriangleCount, Is.EqualTo(1));

            tracker.BeginRemovedBatch(4);

            Assert.That(tracker.RemovedTriangleCount, Is.Zero);
            Assert.That(tracker.TryRecordRemovedTriangle(2, 4), Is.True);
        }
    }
}
