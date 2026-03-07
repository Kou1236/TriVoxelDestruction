using NUnit.Framework;
using TriVoxel.Runtime.Application.Destruction;

namespace TriVoxel.Tests.EditMode
{
    public class TriDetachedChunkSpawnPolicyTests
    {
        [Test]
        public void ShouldSpawnDetachedComponent_RejectsSingleTriangleComponent()
        {
            bool shouldSpawn = TriDetachedChunkSpawnPolicy.ShouldSpawnDetachedComponent(1, 0.5f);

            Assert.That(shouldSpawn, Is.False);
        }

        [Test]
        public void ShouldSpawnDetachedComponent_AllowsMeaningfulDetachedChunk()
        {
            bool shouldSpawn = TriDetachedChunkSpawnPolicy.ShouldSpawnDetachedComponent(2, 0.5f);

            Assert.That(shouldSpawn, Is.True);
        }
    }
}
