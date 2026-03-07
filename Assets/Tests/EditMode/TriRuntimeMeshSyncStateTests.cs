using NUnit.Framework;
using TriVoxel.Runtime.Application.Destruction;

namespace TriVoxel.Tests.EditMode
{
    public class TriRuntimeMeshSyncStateTests
    {
        [Test]
        public void DeferredRuntimeApplyCoalescesFlagsAndClearsOnConsume()
        {
            TriRuntimeMeshSyncState state = new TriRuntimeMeshSyncState();

            state.DeferRuntimeApply(true, false);
            state.DeferRuntimeApply(false, true);

            Assert.That(state.HasDeferredRuntimeApply, Is.True);
            Assert.That(state.TryConsumeDeferredRuntimeApply(out bool geometryChanged, out bool forcedEvent), Is.True);
            Assert.That(geometryChanged, Is.True);
            Assert.That(forcedEvent, Is.True);
            Assert.That(state.HasDeferredRuntimeApply, Is.False);
        }
    }
}
