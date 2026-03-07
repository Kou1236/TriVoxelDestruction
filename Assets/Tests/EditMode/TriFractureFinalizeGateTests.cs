using NUnit.Framework;
using TriVoxel.Runtime.Application.Destruction;
using UnityEngine;

namespace TriVoxel.Tests.EditMode
{
    public class TriFractureFinalizeGateTests
    {
        [Test]
        public void MarkPendingAndClearPending_TracksPendingState()
        {
            TriFractureFinalizeGate gate = new TriFractureFinalizeGate();

            gate.MarkPending();
            Assert.That(gate.IsPending, Is.True);
            Assert.That(gate.PendingSince, Is.GreaterThanOrEqualTo(0f));

            gate.ClearPending();
            Assert.That(gate.IsPending, Is.False);
            Assert.That(gate.PendingSince, Is.EqualTo(-1f));
        }

        [Test]
        public void MarkFinalized_SetsNextAllowedAt()
        {
            TriFractureFinalizeGate gate = new TriFractureFinalizeGate();

            gate.MarkFinalized(0.25f);

            Assert.That(gate.NextAllowedAt, Is.GreaterThanOrEqualTo(Time.time));
        }
    }
}
