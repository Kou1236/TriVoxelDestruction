using NUnit.Framework;
using TriVoxel.Runtime;
using TriVoxel.Runtime.Application.Destruction;
using UnityEngine;

namespace TriVoxel.Tests.EditMode
{
    public class TriCollapseChunkRuntimeControllerTests
    {
        [Test]
        public void TrySpawn_ArmsChunkFromKinematicStateAndForwardsInheritedMotion()
        {
            GameObject source = null;
            GameObject chunkRoot = null;
            TriDestructionConfig destructionConfig = null;
            TriGameplayPresentationConfig presentationConfig = null;
            try
            {
                source = new GameObject("CollapseChunkSource");
                MeshRenderer sourceRenderer = source.AddComponent<MeshRenderer>();

                destructionConfig = ScriptableObject.CreateInstance<TriDestructionConfig>();
                presentationConfig = ScriptableObject.CreateInstance<TriGameplayPresentationConfig>();

                Mesh mesh = new Mesh
                {
                    vertices = new[]
                    {
                        new Vector3(-0.5f, -0.5f, 0f),
                        new Vector3(0.5f, -0.5f, 0f),
                        new Vector3(0f, 0.5f, 0f),
                    },
                    triangles = new[] { 0, 1, 2 }
                };
                mesh.RecalculateBounds();
                mesh.RecalculateNormals();

                TriCollapseChunkGeometry geometry = new TriCollapseChunkGeometry(
                    mesh,
                    new Vector3(2f, 3f, 0f),
                    0.5f,
                    mesh.vertices,
                    mesh.triangles);

                bool armCalled = false;
                Vector2 capturedVelocity = Vector2.zero;
                float capturedAngularVelocity = 0f;
                RigidbodyType2D capturedBodyType = RigidbodyType2D.Dynamic;
                Vector2 capturedBodyVelocity = Vector2.one;
                float capturedBodyAngularVelocity = 1f;

                TriCollapseChunkSpawnRequest request = new TriCollapseChunkSpawnRequest(
                    sourceRenderer,
                    null,
                    destructionConfig,
                    presentationConfig,
                    0.05f,
                    0,
                    1f,
                    false,
                    4,
                    (body, collider, inheritedVelocity, inheritedAngularVelocity) =>
                    {
                        armCalled = true;
                        capturedVelocity = inheritedVelocity;
                        capturedAngularVelocity = inheritedAngularVelocity;
                        capturedBodyType = body.bodyType;
                        capturedBodyVelocity = body.velocity;
                        capturedBodyAngularVelocity = body.angularVelocity;
                        Assert.That(collider, Is.Not.Null);
                    });

                TriCollapseChunkRuntimeController controller = new TriCollapseChunkRuntimeController();
                bool spawned = controller.TrySpawn(
                    request,
                    geometry,
                    out chunkRoot,
                    new Vector2(1.25f, 2.5f),
                    37.5f);

                Assert.That(spawned, Is.True);
                Assert.That(chunkRoot, Is.Not.Null);
                Assert.That(armCalled, Is.True);
                Assert.That(capturedVelocity, Is.EqualTo(new Vector2(1.25f, 2.5f)));
                Assert.That(capturedAngularVelocity, Is.EqualTo(37.5f));
                Assert.That(capturedBodyType, Is.EqualTo(RigidbodyType2D.Kinematic));
                Assert.That(capturedBodyVelocity, Is.EqualTo(Vector2.zero));
                Assert.That(capturedBodyAngularVelocity, Is.EqualTo(0f));

                Rigidbody2D body = chunkRoot.GetComponent<Rigidbody2D>();
                Assert.That(body, Is.Not.Null);
                Assert.That(body.bodyType, Is.EqualTo(RigidbodyType2D.Kinematic));
                Assert.That(body.velocity, Is.EqualTo(Vector2.zero));
                Assert.That(body.angularVelocity, Is.EqualTo(0f));

                TriDestructionOrchestrator chunkOrchestrator = chunkRoot.GetComponentInChildren<TriDestructionOrchestrator>();
                Assert.That(chunkOrchestrator, Is.Not.Null);
                Assert.That(chunkOrchestrator.tipCleanupMinCenterY, Is.EqualTo(0.05f));
                Assert.That(chunkOrchestrator.spawnDetachedCollapseChunk, Is.True);
                Assert.That(chunkOrchestrator.collapseChunkLifetime, Is.EqualTo(0f));
                Assert.That(chunkOrchestrator.collapseChunkMaxActiveCount, Is.GreaterThanOrEqualTo(128));
                Assert.That(chunkOrchestrator.gameplayPresentationConfig, Is.Not.Null);
                Assert.That(chunkOrchestrator.gameplayPresentationConfig.spawnDetachedCollapseChunk, Is.True);
                Assert.That(chunkOrchestrator.gameplayPresentationConfig.collapseChunkLifetime, Is.EqualTo(0f));
                Assert.That(chunkOrchestrator.gameplayPresentationConfig.collapseChunkMaxActiveCount, Is.GreaterThanOrEqualTo(128));

                controller.UpdateRuntime(0.01f);
                controller.TrimOverflow(1);
                Assert.That(chunkRoot, Is.Not.Null);
                Assert.That(body, Is.Not.Null);
            }
            finally
            {
                if (chunkRoot)
                    Object.DestroyImmediate(chunkRoot);
                if (source)
                    Object.DestroyImmediate(source);
                if (destructionConfig)
                    Object.DestroyImmediate(destructionConfig);
                if (presentationConfig)
                    Object.DestroyImmediate(presentationConfig);
            }
        }
    }
}
