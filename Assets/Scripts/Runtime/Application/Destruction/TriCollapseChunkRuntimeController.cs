using System;
using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime.Application.Destruction
{
    public readonly struct TriCollapseChunkSpawnRequest
    {
        public TriCollapseChunkSpawnRequest(
            MeshRenderer sourceRenderer,
            Camera runtimeCamera,
            TriDestructionConfig destructionConfig,
            TriGameplayPresentationConfig sourcePresentationConfig,
            float sourceTipCleanupMinCenterY,
            int supportLayer,
            float massPerArea,
            bool allowSpinAroundPlaneNormal,
            int maxActiveCount,
            Action<Rigidbody2D, Collider2D, Vector2, float> armPhysics)
        {
            SourceRenderer = sourceRenderer;
            RuntimeCamera = runtimeCamera;
            DestructionConfig = destructionConfig;
            SourcePresentationConfig = sourcePresentationConfig;
            SourceTipCleanupMinCenterY = Mathf.Max(0f, sourceTipCleanupMinCenterY);
            SupportLayer = supportLayer;
            MassPerArea = Mathf.Max(0.01f, massPerArea);
            AllowSpinAroundPlaneNormal = allowSpinAroundPlaneNormal;
            MaxActiveCount = Mathf.Max(1, maxActiveCount);
            ArmPhysics = armPhysics;
        }

        public MeshRenderer SourceRenderer { get; }
        public Camera RuntimeCamera { get; }
        public TriDestructionConfig DestructionConfig { get; }
        public TriGameplayPresentationConfig SourcePresentationConfig { get; }
        public float SourceTipCleanupMinCenterY { get; }
        public int SupportLayer { get; }
        public float MassPerArea { get; }
        public bool AllowSpinAroundPlaneNormal { get; }
        public int MaxActiveCount { get; }
        public Action<Rigidbody2D, Collider2D, Vector2, float> ArmPhysics { get; }
    }

    public sealed class TriCollapseChunkRuntimeController
    {
        const float DetachedChunkRuntimeLifetime = 0f;
        const int DetachedChunkRuntimeMaxActiveCount = 128;

        struct RuntimeState
        {
            public GameObject root;
            public float spawnedAt;
        }

        readonly List<RuntimeState> runtimeStates = new List<RuntimeState>(8);
        readonly List<Vector2[]> colliderPathBuffer = new List<Vector2[]>(32);

        public bool TrySpawn(
            TriCollapseChunkSpawnRequest request,
            TriCollapseChunkGeometry geometry,
            out GameObject chunkRoot,
            Vector2 inheritedVelocity = default,
            float inheritedAngularVelocity = 0f)
        {
            chunkRoot = null;
            if (!request.SourceRenderer || geometry.Mesh == null)
            {
                DestroyRuntimeObject(geometry.Mesh);
                return false;
            }

            chunkRoot = new GameObject($"TriCollapseChunk_{Time.frameCount}");
            chunkRoot.layer = request.SupportLayer;
            chunkRoot.transform.SetPositionAndRotation(geometry.WorldCenter, Quaternion.identity);
            chunkRoot.transform.localScale = Vector3.one;

            Rigidbody2D body = chunkRoot.AddComponent<Rigidbody2D>();
            if (!body)
            {
                CleanupFailedSpawn(chunkRoot, geometry.Mesh, null);
                chunkRoot = null;
                return false;
            }

            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 1f;
            body.mass = Mathf.Max(0.05f, geometry.Area * request.MassPerArea);
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.freezeRotation = !request.AllowSpinAroundPlaneNormal;
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;

            GameObject chunkTerrain = new GameObject("RuntimeTerrain");
            chunkTerrain.layer = request.SupportLayer;
            chunkTerrain.transform.SetParent(chunkRoot.transform, false);
            chunkTerrain.transform.localPosition = Vector3.zero;
            chunkTerrain.transform.localRotation = Quaternion.identity;
            chunkTerrain.transform.localScale = Vector3.one;
            chunkTerrain.SetActive(false);

            MeshFilter meshFilter = chunkTerrain.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = geometry.Mesh;

            MeshRenderer meshRenderer = chunkTerrain.AddComponent<MeshRenderer>();
            CopyRendererState(request.SourceRenderer, meshRenderer);

            TriGameplayPresentationConfig runtimePresentationConfig = BuildRuntimePresentationConfig(request.SourcePresentationConfig);
            TriDestructionOrchestrator chunkOrchestrator = chunkTerrain.AddComponent<TriDestructionOrchestrator>();
            if (!chunkOrchestrator)
            {
                CleanupFailedSpawn(chunkRoot, geometry.Mesh, runtimePresentationConfig);
                chunkRoot = null;
                return false;
            }

            chunkOrchestrator.cam = request.RuntimeCamera;
            chunkOrchestrator.tuning = request.DestructionConfig;
            chunkOrchestrator.gameplayPresentationConfig = runtimePresentationConfig;
            chunkOrchestrator.disableConnectivityCollapseResolve = true;
            chunkOrchestrator.disableAnchorRules = true;
            chunkOrchestrator.spawnDetachedCollapseChunk = true;
            chunkOrchestrator.collapseChunkLifetime = DetachedChunkRuntimeLifetime;
            chunkOrchestrator.collapseChunkMaxActiveCount = DetachedChunkRuntimeMaxActiveCount;
            // Detached chunks rebuild their mesh around a local-space center, so
            // tip cleanup thresholds intended for rooted terrain become too aggressive.
            chunkOrchestrator.tipCleanupMinCenterY = 100000f;
            if (!runtimePresentationConfig)
            {
                chunkOrchestrator.generatePlayerSupportCollider = false;
                chunkOrchestrator.updatePlayerSupportAfterFracture = false;
                chunkOrchestrator.updateRuntimeMeshColliderAfterFracture = false;
                chunkOrchestrator.spawnDetachedCollapseChunk = true;
            }

            TriFractureSystem chunkFracture = chunkTerrain.GetComponent<TriFractureSystem>();
            if (chunkFracture)
                chunkFracture.tuning = request.DestructionConfig;
            chunkTerrain.SetActive(true);
            chunkOrchestrator.EnsureRuntimeInitialized();
            chunkOrchestrator.tipCleanupMinCenterY = request.SourceTipCleanupMinCenterY;

            GameObject supportColliderRoot = new GameObject("Support2DCollider");
            supportColliderRoot.layer = request.SupportLayer;
            supportColliderRoot.transform.SetParent(chunkTerrain.transform, false);
            supportColliderRoot.transform.localPosition = Vector3.zero;
            supportColliderRoot.transform.localRotation = Quaternion.identity;
            supportColliderRoot.transform.localScale = Vector3.one;

            PolygonCollider2D polygonCollider = supportColliderRoot.AddComponent<PolygonCollider2D>();
            if (!ApplyColliderPaths(polygonCollider, geometry.LocalVertices, geometry.LocalTriangles))
            {
                CleanupFailedSpawn(chunkRoot, geometry.Mesh, runtimePresentationConfig);
                chunkRoot = null;
                return false;
            }

            supportColliderRoot.AddComponent<TriCollapseChunkColliderSync>();
            request.ArmPhysics?.Invoke(body, polygonCollider, inheritedVelocity, inheritedAngularVelocity);

            TriCollapseChunkAssetOwner assetOwner = chunkRoot.GetComponent<TriCollapseChunkAssetOwner>();
            if (!assetOwner)
                assetOwner = chunkRoot.AddComponent<TriCollapseChunkAssetOwner>();
            if (assetOwner)
            {
                assetOwner.runtimeMesh = geometry.Mesh;
                assetOwner.runtimePresentationConfig = runtimePresentationConfig;
            }

            runtimeStates.Add(new RuntimeState
            {
                root = chunkRoot,
                spawnedAt = Time.time
            });
            TrimOverflow(request.MaxActiveCount);
            return true;
        }

        public void UpdateRuntime(float lifetimeSeconds)
        {
            _ = lifetimeSeconds;
            // Detached chunks should remain in the hierarchy until their own
            // topology is fully removed. Lifetime-based cleanup caused chunks to
            // disappear independently of gameplay state, so runtime expiry is disabled.
        }

        public void TrimOverflow(int maxCount)
        {
            _ = maxCount;
            // Overflow trimming is disabled for the same reason as lifetime cleanup:
            // active detached chunks must not be destroyed just because newer ones spawned.
        }

        public void DisposeRuntime(bool preserveSpawnedSiblings)
        {
            if (preserveSpawnedSiblings)
            {
                runtimeStates.Clear();
                return;
            }

            for (int i = 0; i < runtimeStates.Count; i++)
                DestroyState(runtimeStates[i]);
            runtimeStates.Clear();
        }

        bool ApplyColliderPaths(PolygonCollider2D polygonCollider, Vector3[] localVertices, int[] localTriangles)
        {
            if (!polygonCollider)
                return false;
            if (!TriCollapseChunkGeometryBuilder.TryBuildColliderPaths(localVertices, localTriangles, colliderPathBuffer))
                return false;

            polygonCollider.pathCount = colliderPathBuffer.Count;
            for (int i = 0; i < colliderPathBuffer.Count; i++)
                polygonCollider.SetPath(i, colliderPathBuffer[i]);
            return true;
        }

        static void CopyRendererState(MeshRenderer source, MeshRenderer destination)
        {
            if (!source || !destination)
                return;

            destination.sharedMaterials = source.sharedMaterials;
            destination.shadowCastingMode = source.shadowCastingMode;
            destination.receiveShadows = source.receiveShadows;
            destination.lightProbeUsage = source.lightProbeUsage;
            destination.reflectionProbeUsage = source.reflectionProbeUsage;
        }

        static TriGameplayPresentationConfig BuildRuntimePresentationConfig(TriGameplayPresentationConfig source)
        {
            if (!source)
                return null;

            TriGameplayPresentationConfig runtimeConfig = ScriptableObject.Instantiate(source);
            if (!runtimeConfig)
                return null;

            runtimeConfig.name = $"{source.name}_CollapseChunkRuntime";
            runtimeConfig.generatePlayerSupportCollider = false;
            runtimeConfig.updatePlayerSupportAfterFracture = false;
            runtimeConfig.updateRuntimeMeshColliderAfterFracture = false;
            runtimeConfig.supportAlsoCollideWithSupport = true;
            runtimeConfig.spawnDetachedCollapseChunk = true;
            runtimeConfig.collapseChunkLifetime = DetachedChunkRuntimeLifetime;
            runtimeConfig.collapseChunkMaxActiveCount = DetachedChunkRuntimeMaxActiveCount;
            return runtimeConfig;
        }

        static void DestroyState(RuntimeState state)
        {
            if (state.root)
                DestroyRuntimeObject(state.root);
        }

        static void CleanupFailedSpawn(GameObject root, Mesh runtimeMesh, TriGameplayPresentationConfig runtimePresentationConfig)
        {
            DestroyRuntimeObject(root);
            DestroyRuntimeObject(runtimeMesh);
            DestroyRuntimeObject(runtimePresentationConfig);
        }

        static void DestroyRuntimeObject(UnityEngine.Object obj)
        {
            if (!obj)
                return;

            if (UnityEngine.Application.isPlaying)
                UnityEngine.Object.Destroy(obj);
            else
                UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
