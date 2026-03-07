using System.Collections;
using NUnit.Framework;
using TriVoxel.Runtime;
using UnityEngine;
using UnityEngine.TestTools;

namespace TriVoxel.Tests.PlayMode
{
    public class TriRuntimePlayModeTests
    {
        [UnityTest]
        public IEnumerator Explosion_RemovesSingleTriangleAndPublishesRemovalBatch()
        {
            GameObject terrain = null;
            TriDestructionConfig config = null;
            TriGameplayPresentationConfig presentation = null;
            try
            {
                terrain = CreateRuntimeTerrain(
                    "SingleTriangleTerrain",
                    new[]
                    {
                        new Vector3(0f, 0f, 0f),
                        new Vector3(1f, 0f, 0f),
                        new Vector3(0f, 1f, 0f),
                    },
                    new[] { 0, 1, 2 },
                    disableAnchorRules: true,
                    spawnDetachedCollapseChunk: false,
                    out config,
                    out presentation);

                TriDestructionOrchestrator orchestrator = terrain.GetComponent<TriDestructionOrchestrator>();
                TriVoxelMeshContext context = terrain.GetComponent<TriVoxelMeshContext>();
                bool removalEventRaised = false;
                int removedCount = 0;
                orchestrator.TrianglesRemovedBatch += evt =>
                {
                    removalEventRaised = true;
                    removedCount = evt.RemovedTriangles != null ? evt.RemovedTriangles.Count : 0;
                };

                orchestrator.EnsureRuntimeInitialized();
                yield return null;

                orchestrator.ApplyExplosionAtPoint(terrain.transform.TransformPoint(new Vector3(0.25f, 0.25f, 0f)), 2f, 2.5f);
                yield return null;

                Assert.That(removalEventRaised, Is.True);
                Assert.That(removedCount, Is.EqualTo(1));
                Assert.That(context.cells[0].alive, Is.False);

                int[] runtimeTriangles = terrain.GetComponent<MeshFilter>().mesh.triangles;
                Assert.That(runtimeTriangles[0], Is.EqualTo(runtimeTriangles[1]));
                Assert.That(runtimeTriangles[1], Is.EqualTo(runtimeTriangles[2]));
            }
            finally
            {
                DestroyImmediateSafe(terrain);
                DestroyImmediateSafe(config);
                DestroyImmediateSafe(presentation);
            }
        }

        [UnityTest]
        public IEnumerator Explosion_SpawnsCollapseChunkForDetachedUpperSection()
        {
            GameObject terrain = null;
            TriDestructionConfig config = null;
            TriGameplayPresentationConfig presentation = null;
            try
            {
                terrain = CreateRuntimeTerrain(
                    "CollapseTerrain",
                    new[]
                    {
                        new Vector3(0f, 0f, 0f),
                        new Vector3(1f, 0f, 0f),
                        new Vector3(0f, 1f, 0f),
                        new Vector3(1f, 1f, 0f),
                        new Vector3(0f, 2f, 0f),
                        new Vector3(1f, 2f, 0f),
                    },
                    new[]
                    {
                        0, 1, 2,
                        2, 1, 3,
                        2, 3, 4,
                        4, 3, 5,
                    },
                    disableAnchorRules: false,
                    spawnDetachedCollapseChunk: true,
                    out config,
                    out presentation);

                TriDestructionOrchestrator orchestrator = terrain.GetComponent<TriDestructionOrchestrator>();
                GameObject spawnedChunk = null;
                int spawnedTriangleCount = 0;
                orchestrator.CollapseChunkSpawned += evt =>
                {
                    spawnedChunk = evt.ChunkRoot;
                    spawnedTriangleCount = evt.RemovedTriangleCount;
                };

                orchestrator.EnsureRuntimeInitialized();
                yield return null;

                orchestrator.ApplyExplosionAtPoint(terrain.transform.TransformPoint(new Vector3(0.5f, 1.5f, 0f)), 2f, 3f);
                yield return null;
                yield return new WaitForFixedUpdate();

                Assert.That(spawnedChunk, Is.Not.Null);
                Assert.That(spawnedTriangleCount, Is.GreaterThanOrEqualTo(1));
                Assert.That(spawnedChunk.name, Does.StartWith("TriCollapseChunk_"));
            }
            finally
            {
                DestroyImmediateSafe(terrain);
                DestroyImmediateSafe(config);
                DestroyImmediateSafe(presentation);
            }
        }

        [UnityTest]
        public IEnumerator DistanceStreaming_TogglesTerrainInstanceByTargetDistance()
        {
            GameObject managerObject = null;
            GameObject terrainRoot = null;
            GameObject terrainPrefab = null;
            GameObject targetObject = null;
            TriTerrainBatchAsset batchAsset = null;
            TriContourTerrainAsset terrainAsset = null;
            try
            {
                terrainAsset = CreateContourTerrainAsset(
                    new[]
                    {
                        new Vector3(0f, 0f, 0f),
                        new Vector3(1f, 0f, 0f),
                        new Vector3(0f, 1f, 0f),
                    },
                    new[] { 0, 1, 2 });
                terrainPrefab = CreateTerrainPrefab("TerrainPrefab");
                terrainRoot = new GameObject("TerrainRoot");
                targetObject = new GameObject("StreamingTarget");
                managerObject = new GameObject("BatchManager");
                batchAsset = ScriptableObject.CreateInstance<TriTerrainBatchAsset>();
                batchAsset.entries.Add(new TriTerrainBatchEntry
                {
                    id = "zone_0",
                    TerrainAssetObject = terrainAsset,
                    localPosition = Vector3.zero,
                    localEulerAngles = Vector3.zero,
                    localScale = Vector3.one,
                    activeOnLoad = true,
                });

                TriTerrainBatchManager manager = managerObject.AddComponent<TriTerrainBatchManager>();
                manager.batchAsset = batchAsset;
                manager.terrainPrefab = terrainPrefab;
                manager.terrainRoot = terrainRoot.transform;
                manager.loadOnAwake = false;
                manager.enableDistanceStreaming = true;
                manager.streamingUseCameraFrustum = false;
                manager.autoFindStreamingTargetByTag = false;
                manager.streamingTarget = targetObject.transform;
                manager.streamingLoadRadius = 4f;
                manager.streamingUnloadRadius = 6f;

                targetObject.transform.position = Vector3.zero;
                manager.RefreshStreamingNow();
                yield return null;

                Assert.That(manager.SpawnedCount, Is.EqualTo(1));
                Assert.That(manager.TryGetTerrain("zone_0", out GameObject streamedTerrain), Is.True);
                Assert.That(streamedTerrain, Is.Not.Null);
                Assert.That(streamedTerrain.activeSelf, Is.True);

                targetObject.transform.position = new Vector3(20f, 0f, 0f);
                manager.RefreshStreamingNow();
                yield return null;

                Assert.That(streamedTerrain.activeSelf, Is.False);

                targetObject.transform.position = Vector3.zero;
                manager.RefreshStreamingNow();
                yield return null;

                Assert.That(streamedTerrain.activeSelf, Is.True);
            }
            finally
            {
                DestroyImmediateSafe(managerObject);
                DestroyImmediateSafe(terrainRoot);
                DestroyImmediateSafe(terrainPrefab);
                DestroyImmediateSafe(targetObject);
                DestroyImmediateSafe(batchAsset);
                DestroyImmediateSafe(terrainAsset);
            }
        }

        static GameObject CreateRuntimeTerrain(
            string name,
            Vector3[] vertices,
            int[] triangles,
            bool disableAnchorRules,
            bool spawnDetachedCollapseChunk,
            out TriDestructionConfig config,
            out TriGameplayPresentationConfig presentation)
        {
            GameObject terrain = new GameObject(name);
            MeshFilter meshFilter = terrain.AddComponent<MeshFilter>();
            terrain.AddComponent<MeshRenderer>();
            MeshCollider meshCollider = terrain.AddComponent<MeshCollider>();

            Mesh runtimeMesh = new Mesh
            {
                name = $"{name}_Mesh"
            };
            runtimeMesh.vertices = vertices;
            runtimeMesh.triangles = triangles;
            runtimeMesh.RecalculateBounds();
            runtimeMesh.RecalculateNormals();
            meshFilter.sharedMesh = runtimeMesh;
            meshCollider.sharedMesh = runtimeMesh;

            config = ScriptableObject.CreateInstance<TriDestructionConfig>();
            config.useStressPropagation = false;
            config.clickDamage = 2.5f;
            config.initialEdgeStrength = 1f;

            presentation = ScriptableObject.CreateInstance<TriGameplayPresentationConfig>();
            presentation.generatePlayerSupportCollider = false;
            presentation.updatePlayerSupportAfterFracture = false;
            presentation.updateRuntimeMeshColliderAfterFracture = false;
            presentation.enableInkEdgeOutline = false;
            presentation.inkEdgeOutlineShader = Shader.Find("Sprites/Default");
            presentation.showDigPreview = false;
            presentation.showExplosionPreview = false;
            presentation.enableCameraShake = false;
            presentation.spawnDetachedCollapseChunk = spawnDetachedCollapseChunk;
            presentation.collapseChunkMinTriangles = 1;
            presentation.collapseChunkMinArea = 0f;
            presentation.enableFrameBudgetScheduler = false;

            TriDestructionOrchestrator orchestrator = terrain.AddComponent<TriDestructionOrchestrator>();
            orchestrator.tuning = config;
            orchestrator.gameplayPresentationConfig = presentation;
            orchestrator.disableAnchorRules = disableAnchorRules;
            orchestrator.tipCleanupMinCenterY = 100f;

            return terrain;
        }

        static TriContourTerrainAsset CreateContourTerrainAsset(Vector3[] vertices, int[] triangles)
        {
            TriContourTerrainAsset asset = ScriptableObject.CreateInstance<TriContourTerrainAsset>();
            asset.vertices = vertices;
            asset.triangles = triangles;
            asset.uv = new Vector2[vertices.Length];
            return asset;
        }

        static GameObject CreateTerrainPrefab(string name)
        {
            GameObject prefab = new GameObject(name);
            prefab.AddComponent<MeshFilter>();
            prefab.AddComponent<MeshRenderer>();
            prefab.AddComponent<MeshCollider>();
            TriContourTerrainLoader loader = prefab.AddComponent<TriContourTerrainLoader>();
            loader.applyOnAwake = false;
            return prefab;
        }

        static void DestroyImmediateSafe(Object obj)
        {
            if (!obj)
                return;

            Object.DestroyImmediate(obj);
        }
    }
}
