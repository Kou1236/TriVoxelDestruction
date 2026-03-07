using System.Collections.Generic;
using TriVoxel.Runtime.Application.Destruction;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public partial class TriDestructionOrchestrator
    {
        readonly TriCollapseChunkRuntimeController collapseChunkRuntimeController = new TriCollapseChunkRuntimeController();
        bool collapseChunkSelfDestroyQueued;

        bool TrySpawnCollapseChunk(
            IReadOnlyList<int> removedTriangles,
            int fractureRemovedCount,
            Vector2 inheritedVelocity = default,
            float inheritedAngularVelocity = 0f,
            bool ignoreThresholds = false)
        {
            if (!spawnDetachedCollapseChunk)
                return false;
            if (!ignoreThresholds && fractureRemovedCount < Mathf.Max(1, collapseChunkMinTriangles))
                return false;
            if (removedTriangles == null || removedTriangles.Count == 0)
                return false;
            if (context == null || context.cells == null || context.vertices == null)
                return false;

            if (!TriCollapseChunkGeometryBuilder.TryBuild(transform, context, mesh, removedTriangles, out TriCollapseChunkGeometry geometry))
                return false;
            if (!ignoreThresholds && geometry.Area < Mathf.Max(0f, collapseChunkMinArea))
            {
                DestroyRuntimeObject(geometry.Mesh);
                return false;
            }

            MeshRenderer terrainRenderer = GetComponent<MeshRenderer>();
            if (!terrainRenderer)
            {
                DestroyRuntimeObject(geometry.Mesh);
                return false;
            }

            int supportLayer = TriLayerUtil.ResolveLayerOrFallback(supportLayerName, supportLayerFallback);
            TriCollapseChunkSpawnRequest spawnRequest = new TriCollapseChunkSpawnRequest(
                terrainRenderer,
                cam,
                tuning,
                gameplayPresentationConfig,
                tipCleanupMinCenterY,
                supportLayer,
                collapseChunkMassPerArea,
                collapseChunkAllowSpinAroundPlaneNormal,
                collapseChunkMaxActiveCount,
                ArmCollapseChunkPhysics);

            if (!collapseChunkRuntimeController.TrySpawn(
                    spawnRequest,
                    geometry,
                    out GameObject chunkRoot,
                    inheritedVelocity,
                    inheritedAngularVelocity))
                return false;

            CollapseChunkSpawned?.Invoke(new TriCollapseChunkSpawnedEvent(
                this,
                chunkRoot.name,
                fractureRemovedCount,
                geometry.Area,
                chunkRoot));
            return true;
        }

        int SplitDetachedChunkIntoIndependentBodies(out bool spawnedAny)
        {
            spawnedAny = false;
            if (!disableConnectivityCollapseResolve)
                return 0;
            if (context == null || context.cells == null || context.vertices == null || runtimeTriangles == null)
                return 0;

            TriangleCell[] cells = context.cells;
            int cellCount = cells.Length;
            if (cellCount <= 1)
                return 0;

            var components = new List<List<int>>(4);
            var componentAreas = new List<float>(4);
            int componentCount = TriDetachedChunkComponentResolver.BuildAliveComponents(
                cells,
                context.vertices,
                context.HasIntactEdgeBetween,
                components,
                componentAreas);
            if (componentCount <= 1)
                return 0;

            int keepIndex = TriDetachedChunkComponentResolver.FindKeepIndex(components, componentAreas);
            if (keepIndex < 0)
                return 0;

            Rigidbody2D parentBody = GetComponentInParent<Rigidbody2D>();
            Vector2 inheritedVelocity = parentBody ? parentBody.velocity : Vector2.zero;
            float inheritedAngularVelocity = parentBody ? parentBody.angularVelocity : 0f;
            bool allowSpawnDetachedComponents = spawnDetachedCollapseChunk;

            int removedCount = 0;
            for (int i = 0; i < components.Count; i++)
            {
                if (i == keepIndex)
                    continue;

                List<int> detachedComponent = components[i];
                if (detachedComponent == null || detachedComponent.Count == 0)
                    continue;

                float detachedArea = i < componentAreas.Count ? componentAreas[i] : 0f;
                bool shouldSpawnDetachedComponent =
                    allowSpawnDetachedComponents &&
                    TriDetachedChunkSpawnPolicy.ShouldSpawnDetachedComponent(detachedComponent.Count, detachedArea);

                bool spawnedChunk = false;
                if (shouldSpawnDetachedComponent)
                {
                    spawnedChunk = TrySpawnCollapseChunk(
                        detachedComponent,
                        detachedComponent.Count,
                        inheritedVelocity,
                        inheritedAngularVelocity,
                        true);
                    if (spawnedChunk)
                        spawnedAny = true;
                }

                if (shouldSpawnDetachedComponent && !spawnedChunk)
                    continue;

                for (int t = 0; t < detachedComponent.Count; t++)
                {
                    int triId = detachedComponent[t];
                    if (triId < 0 || triId >= cells.Length)
                        continue;

                    TriangleCell cell = cells[triId];
                    if (cell == null || !cell.alive)
                        continue;

                    TriTopologyMutationWriter.SetAlive(cell, false);
                    TriTipCleanupService.DegenerateTriangle(runtimeTriangles, triId, cell.v0);
                    if (TryRecordRemovedTriangle(triId))
                        removedCount++;
                }
            }

            if (removedCount > 0)
                context.indices = runtimeTriangles;

            return removedCount;
        }

        int RemoveFullyBrokenDamageTouchedTriangles()
        {
            if (context == null || context.cells == null || context.edges == null || runtimeTriangles == null)
                return 0;
            if (topologyBatchTracker.DamageTouchedTriangles == null || topologyBatchTracker.DamageTouchedTriangles.Count == 0)
                return 0;

            TriangleCell[] cells = context.cells;
            List<EdgeConnection> edges = context.edges;
            int removedCount = 0;

            for (int i = 0; i < topologyBatchTracker.DamageTouchedTriangles.Count; i++)
            {
                int triId = topologyBatchTracker.DamageTouchedTriangles[i];
                if (triId < 0 || triId >= cells.Length)
                    continue;

                TriangleCell cell = cells[triId];
                if (cell == null || !cell.alive)
                    continue;
                if (!AreAllIncidentEdgesBroken(cell, edges))
                    continue;

                TriTopologyMutationWriter.SetAlive(cell, false);
                TriTipCleanupService.DegenerateTriangle(runtimeTriangles, triId, cell.v0);
                if (TryRecordRemovedTriangle(triId))
                    removedCount++;
            }

            if (removedCount > 0)
                context.indices = runtimeTriangles;

            return removedCount;
        }

        static bool AreAllIncidentEdgesBroken(TriangleCell cell, List<EdgeConnection> edges)
        {
            if (cell == null || cell.incidentEdges == null || cell.incidentEdges.Count == 0 || edges == null)
                return false;

            for (int i = 0; i < cell.incidentEdges.Count; i++)
            {
                int edgeId = cell.incidentEdges[i];
                if (edgeId < 0 || edgeId >= edges.Count)
                    return false;

                EdgeConnection edge = edges[edgeId];
                if (edge == null || !edge.broken)
                    return false;
            }

            return true;
        }

        void UpdateCollapseChunkRuntime()
        {
            collapseChunkRuntimeController.TrimOverflow(collapseChunkMaxActiveCount);
            collapseChunkRuntimeController.UpdateRuntime(collapseChunkLifetime);
            TryDestroyDetachedChunkRootIfEmpty();
        }

        void TrimCollapseChunkOverflow()
        {
            collapseChunkRuntimeController.TrimOverflow(collapseChunkMaxActiveCount);
        }

        void DisposeCollapseChunkRuntime()
        {
            collapseChunkRuntimeController.DisposeRuntime(disableConnectivityCollapseResolve);
        }

        static void DestroyRuntimeObject(Object obj)
        {
            if (!obj)
                return;

            if (UnityEngine.Application.isPlaying)
                Object.Destroy(obj);
            else
                Object.DestroyImmediate(obj);
        }

        void ArmCollapseChunkPhysics(
            Rigidbody2D body,
            Collider2D chunkCollider,
            Vector2 inheritedVelocity,
            float inheritedAngularVelocity)
        {
            if (!body)
                return;

            StartCoroutine(ActivateCollapseChunkPhysicsNextFixedStep(
                body,
                chunkCollider,
                inheritedVelocity,
                inheritedAngularVelocity));
        }

        System.Collections.IEnumerator ActivateCollapseChunkPhysicsNextFixedStep(
            Rigidbody2D body,
            Collider2D chunkCollider,
            Vector2 inheritedVelocity,
            float inheritedAngularVelocity)
        {
            if (!body)
                yield break;

            Collider2D[] ignoredSupportColliders = null;
            if (chunkCollider)
            {
                ignoredSupportColliders = ResolveSupportCollidersForSpawnOverlap();
                SetIgnoreStaticSupportCollisions(chunkCollider, ignoredSupportColliders, true);
            }

            body.bodyType = RigidbodyType2D.Kinematic;
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;

            yield return new WaitForFixedUpdate();

            if (body)
            {
                body.bodyType = RigidbodyType2D.Dynamic;
                body.WakeUp();
                Vector2 velocity = inheritedVelocity;
                if (velocity.y > -0.15f)
                    velocity.y = -0.15f;
                body.velocity = velocity;
                body.angularVelocity = inheritedAngularVelocity;
            }

            if (chunkCollider && ignoredSupportColliders != null && ignoredSupportColliders.Length > 0)
            {
                float restoreDelay = Mathf.Max(0.12f, supportRebuildMaxDelay + supportRebuildMinInterval);
                if (restoreDelay > 0f)
                    yield return new WaitForSeconds(restoreDelay);
                SetIgnoreStaticSupportCollisions(chunkCollider, ignoredSupportColliders, false);
            }
        }

        Collider2D[] ResolveSupportCollidersForSpawnOverlap()
        {
            var colliders = new List<Collider2D>(8);
            AppendSupportRootColliders("PlayerSupport2D", colliders);
            AppendSupportRootColliders("Support2DCollider", colliders);
            return colliders.Count > 0 ? colliders.ToArray() : null;
        }

        void AppendSupportRootColliders(string rootName, List<Collider2D> colliders)
        {
            if (colliders == null || string.IsNullOrEmpty(rootName))
                return;

            Transform supportRoot = transform.Find(rootName);
            if (!supportRoot)
                return;

            Collider2D[] rootColliders = supportRoot.GetComponents<Collider2D>();
            if (rootColliders == null || rootColliders.Length == 0)
                return;

            for (int i = 0; i < rootColliders.Length; i++)
            {
                Collider2D collider = rootColliders[i];
                if (collider)
                    colliders.Add(collider);
            }
        }

        static void SetIgnoreStaticSupportCollisions(Collider2D chunkCollider, Collider2D[] supportColliders, bool ignore)
        {
            if (!chunkCollider || supportColliders == null)
                return;

            for (int i = 0; i < supportColliders.Length; i++)
            {
                Collider2D other = supportColliders[i];
                if (!other || other == chunkCollider)
                    continue;

                Physics2D.IgnoreCollision(chunkCollider, other, ignore);
            }
        }

        void TryDestroyDetachedChunkRootIfEmpty()
        {
            if (!disableConnectivityCollapseResolve)
                return;
            if (collapseChunkSelfDestroyQueued)
                return;
            if (context == null || context.cells == null)
                return;

            TriangleCell[] cells = context.cells;
            for (int i = 0; i < cells.Length; i++)
            {
                TriangleCell cell = cells[i];
                if (cell != null && cell.alive)
                    return;
            }

            collapseChunkSelfDestroyQueued = true;
            GameObject ownerRoot = transform.parent ? transform.parent.gameObject : gameObject;
            DestroyRuntimeObject(ownerRoot);
        }
    }
}
