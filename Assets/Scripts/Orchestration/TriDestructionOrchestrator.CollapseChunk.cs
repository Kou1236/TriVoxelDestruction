using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class TriDestructionOrchestrator
{
    struct CollapseChunkRuntimeState
    {
        public GameObject root;
        public Mesh runtimeMesh;
        public TriGameplayPresentationConfig runtimePresentationConfig;
        public float spawnedAt;
    }

    readonly List<CollapseChunkRuntimeState> collapseChunkRuntimeStates = new List<CollapseChunkRuntimeState>(8);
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

        if (!BuildCollapseChunkGeometry(
                removedTriangles,
                out Mesh chunkMesh,
                out Vector3 worldCenter,
                out float chunkArea,
                out Vector3[] localVertices,
                out int[] localTriangles))
            return false;
        if (!ignoreThresholds && chunkArea < Mathf.Max(0f, collapseChunkMinArea))
        {
            DestroyRuntimeObject(chunkMesh);
            return false;
        }

        MeshRenderer terrainRenderer = GetComponent<MeshRenderer>();
        if (!terrainRenderer)
        {
            DestroyRuntimeObject(chunkMesh);
            return false;
        }

        int supportLayer = TriLayerUtil.ResolveLayerOrFallback(supportLayerName, supportLayerFallback);
        GameObject chunkRoot = new GameObject($"TriCollapseChunk_{Time.frameCount}");
        chunkRoot.layer = supportLayer;
        chunkRoot.transform.SetPositionAndRotation(worldCenter, Quaternion.identity);
        chunkRoot.transform.localScale = Vector3.one;

        Rigidbody2D body = chunkRoot.AddComponent<Rigidbody2D>();
        if (!body)
        {
            DestroyRuntimeObject(chunkRoot);
            DestroyRuntimeObject(chunkMesh);
            return false;
        }
        body.bodyType = RigidbodyType2D.Dynamic;
        body.gravityScale = 1f;
        body.mass = Mathf.Max(0.05f, chunkArea * Mathf.Max(0.01f, collapseChunkMassPerArea));
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        body.freezeRotation = !collapseChunkAllowSpinAroundPlaneNormal;
        body.velocity = inheritedVelocity;
        if (Mathf.Abs(inheritedAngularVelocity) > 0.0001f)
            body.angularVelocity = inheritedAngularVelocity;

        GameObject chunkTerrain = new GameObject("RuntimeTerrain");
        chunkTerrain.layer = supportLayer;
        chunkTerrain.transform.SetParent(chunkRoot.transform, false);
        chunkTerrain.transform.localPosition = Vector3.zero;
        chunkTerrain.transform.localRotation = Quaternion.identity;
        chunkTerrain.transform.localScale = Vector3.one;
        chunkTerrain.SetActive(false);

        MeshFilter meshFilter = chunkTerrain.AddComponent<MeshFilter>();
        meshFilter.sharedMesh = chunkMesh;

        MeshRenderer meshRenderer = chunkTerrain.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterials = terrainRenderer.sharedMaterials;
        meshRenderer.shadowCastingMode = terrainRenderer.shadowCastingMode;
        meshRenderer.receiveShadows = terrainRenderer.receiveShadows;
        meshRenderer.lightProbeUsage = terrainRenderer.lightProbeUsage;
        meshRenderer.reflectionProbeUsage = terrainRenderer.reflectionProbeUsage;

        TriGameplayPresentationConfig runtimePresentationConfig = BuildCollapseChunkPresentationConfig();
        var chunkOrchestrator = chunkTerrain.AddComponent<TriDestructionOrchestrator>();
        if (!chunkOrchestrator)
        {
            Debug.LogWarning("[TriDestructionOrchestrator] Failed to add TriDestructionOrchestrator for collapse chunk.", this);
            DestroyRuntimeObject(chunkRoot);
            DestroyRuntimeObject(chunkMesh);
            if (runtimePresentationConfig)
                DestroyRuntimeObject(runtimePresentationConfig);
            return false;
        }
        chunkOrchestrator.cam = cam;
        chunkOrchestrator.tuning = tuning;
        chunkOrchestrator.gameplayPresentationConfig = runtimePresentationConfig;
        chunkOrchestrator.disableConnectivityCollapseResolve = true;
        chunkOrchestrator.disableAnchorRules = true;
        if (!runtimePresentationConfig)
        {
            chunkOrchestrator.generatePlayerSupportCollider = false;
            chunkOrchestrator.updatePlayerSupportAfterFracture = false;
            chunkOrchestrator.updateRuntimeMeshColliderAfterFracture = false;
            chunkOrchestrator.spawnDetachedCollapseChunk = true;
        }

        TriFractureSystem chunkFracture = chunkTerrain.GetComponent<TriFractureSystem>();
        if (chunkFracture)
            chunkFracture.tuning = tuning;
        chunkTerrain.SetActive(true);

        GameObject supportColliderRoot = new GameObject("Support2DCollider");
        supportColliderRoot.layer = supportLayer;
        supportColliderRoot.transform.SetParent(chunkTerrain.transform, false);
        supportColliderRoot.transform.localPosition = Vector3.zero;
        supportColliderRoot.transform.localRotation = Quaternion.identity;
        supportColliderRoot.transform.localScale = Vector3.one;

        PolygonCollider2D polygonCollider = supportColliderRoot.AddComponent<PolygonCollider2D>();
        if (!BuildChunkPolygonCollider(polygonCollider, localVertices, localTriangles))
        {
            DestroyRuntimeObject(chunkRoot);
            DestroyRuntimeObject(chunkMesh);
            if (runtimePresentationConfig)
                DestroyRuntimeObject(runtimePresentationConfig);
            return false;
        }

        supportColliderRoot.AddComponent<TriCollapseChunkColliderSync>();
        ArmCollapseChunkPhysics(body, polygonCollider);

        TriCollapseChunkAssetOwner assetOwner = chunkRoot.GetComponent<TriCollapseChunkAssetOwner>();
        if (!assetOwner)
            assetOwner = chunkRoot.AddComponent<TriCollapseChunkAssetOwner>();
        if (assetOwner)
        {
            assetOwner.runtimeMesh = chunkMesh;
            assetOwner.runtimePresentationConfig = runtimePresentationConfig;
        }

        collapseChunkRuntimeStates.Add(new CollapseChunkRuntimeState
        {
            root = chunkRoot,
            runtimeMesh = chunkMesh,
            runtimePresentationConfig = runtimePresentationConfig,
            spawnedAt = Time.time
        });
        return true;
    }

    int SplitDetachedChunkIntoIndependentBodies(out bool spawnedAny)
    {
        spawnedAny = false;
        if (!disableConnectivityCollapseResolve)
            return 0;
        if (!spawnDetachedCollapseChunk)
            return 0;
        if (context == null || context.cells == null || context.vertices == null || runtimeTriangles == null)
            return 0;

        TriangleCell[] cells = context.cells;
        int cellCount = cells.Length;
        if (cellCount <= 1)
            return 0;

        var visited = new bool[cellCount];
        var queue = new Queue<int>(128);
        var components = new List<List<int>>(4);
        var componentAreas = new List<float>(4);
        Vector3[] verts = context.vertices;

        for (int i = 0; i < cellCount; i++)
        {
            TriangleCell seed = cells[i];
            if (seed == null || !seed.alive || visited[i])
                continue;

            var component = new List<int>(64);
            float area = 0f;
            visited[i] = true;
            queue.Enqueue(i);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                if (current < 0 || current >= cellCount)
                    continue;

                TriangleCell c = cells[current];
                if (c == null || !c.alive)
                    continue;

                component.Add(current);
                area += Mathf.Abs((verts[c.v1].x - verts[c.v0].x) * (verts[c.v2].y - verts[c.v0].y) -
                                  (verts[c.v2].x - verts[c.v0].x) * (verts[c.v1].y - verts[c.v0].y)) * 0.5f;

                if (c.neighbors == null)
                    continue;

                for (int n = 0; n < c.neighbors.Count; n++)
                {
                    int nei = c.neighbors[n];
                    if (nei < 0 || nei >= cellCount || visited[nei])
                        continue;

                    TriangleCell neiCell = cells[nei];
                    if (neiCell == null || !neiCell.alive)
                        continue;
                    if (!context.HasIntactEdgeBetween(current, nei))
                        continue;

                    visited[nei] = true;
                    queue.Enqueue(nei);
                }
            }

            if (component.Count > 0)
            {
                components.Add(component);
                componentAreas.Add(area);
            }
        }

        if (components.Count <= 1)
            return 0;

        int keepIndex = 0;
        float keepArea = componentAreas[0];
        int keepCount = components[0].Count;
        for (int i = 1; i < components.Count; i++)
        {
            float area = componentAreas[i];
            int count = components[i].Count;
            if (area > keepArea + 0.0001f || (Mathf.Abs(area - keepArea) <= 0.0001f && count > keepCount))
            {
                keepIndex = i;
                keepArea = area;
                keepCount = count;
            }
        }

        Rigidbody2D parentBody = GetComponentInParent<Rigidbody2D>();
        Vector2 inheritedVelocity = parentBody ? parentBody.velocity : Vector2.zero;
        float inheritedAngularVelocity = parentBody ? parentBody.angularVelocity : 0f;

        int removedCount = 0;
        for (int i = 0; i < components.Count; i++)
        {
            if (i == keepIndex)
                continue;

            List<int> detachedComponent = components[i];
            if (detachedComponent == null || detachedComponent.Count == 0)
                continue;

            if (!TrySpawnCollapseChunk(
                    detachedComponent,
                    detachedComponent.Count,
                    inheritedVelocity,
                    inheritedAngularVelocity,
                    true))
                continue;

            spawnedAny = true;
            for (int t = 0; t < detachedComponent.Count; t++)
            {
                int triId = detachedComponent[t];
                if (triId < 0 || triId >= cells.Length)
                    continue;

                TriangleCell c = cells[triId];
                if (c == null || !c.alive)
                    continue;

                c.alive = false;
                TriTipCleanupService.DegenerateTriangle(runtimeTriangles, triId, c.v0);
                if (TryRecordRemovedTriangle(triId))
                    removedCount++;
            }
        }

        if (removedCount > 0)
            context.indices = runtimeTriangles;

        return removedCount;
    }

    TriGameplayPresentationConfig BuildCollapseChunkPresentationConfig()
    {
        if (!gameplayPresentationConfig)
            return null;

        TriGameplayPresentationConfig runtimeConfig = ScriptableObject.Instantiate(gameplayPresentationConfig);
        if (!runtimeConfig)
            return null;
        runtimeConfig.name = $"{gameplayPresentationConfig.name}_CollapseChunkRuntime";
        runtimeConfig.generatePlayerSupportCollider = false;
        runtimeConfig.updatePlayerSupportAfterFracture = false;
        runtimeConfig.updateRuntimeMeshColliderAfterFracture = false;
        runtimeConfig.supportAlsoCollideWithSupport = true;
        runtimeConfig.spawnDetachedCollapseChunk = true;
        return runtimeConfig;
    }

    static bool BuildChunkPolygonCollider(PolygonCollider2D polygonCollider, Vector3[] localVertices, int[] localTriangles)
    {
        if (!polygonCollider || localVertices == null || localTriangles == null)
            return false;

        int triCount = localTriangles.Length / 3;
        if (triCount <= 0)
            return false;

        int validCount = 0;
        for (int i = 0; i < triCount; i++)
        {
            int triBase = i * 3;
            Vector2 p0 = ToV2(localVertices[localTriangles[triBase + 0]]);
            Vector2 p1 = ToV2(localVertices[localTriangles[triBase + 1]]);
            Vector2 p2 = ToV2(localVertices[localTriangles[triBase + 2]]);
            float signedArea = (p1.x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (p1.y - p0.y);
            if (Mathf.Abs(signedArea) > 0.000001f)
                validCount++;
        }

        if (validCount <= 0)
            return false;

        polygonCollider.pathCount = validCount;
        int pathIndex = 0;
        for (int i = 0; i < triCount; i++)
        {
            int triBase = i * 3;
            Vector2 p0 = ToV2(localVertices[localTriangles[triBase + 0]]);
            Vector2 p1 = ToV2(localVertices[localTriangles[triBase + 1]]);
            Vector2 p2 = ToV2(localVertices[localTriangles[triBase + 2]]);
            float signedArea = (p1.x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (p1.y - p0.y);
            if (Mathf.Abs(signedArea) <= 0.000001f)
                continue;

            if (signedArea < 0f)
            {
                Vector2 temp = p1;
                p1 = p2;
                p2 = temp;
            }

            polygonCollider.SetPath(pathIndex, new[] { p0, p1, p2 });
            pathIndex++;
        }

        return pathIndex > 0;
    }

    static Vector2 ToV2(Vector3 v)
    {
        return new Vector2(v.x, v.y);
    }

    bool BuildCollapseChunkGeometry(
        IReadOnlyList<int> removedTriangles,
        out Mesh chunkMesh,
        out Vector3 worldCenter,
        out float chunkArea,
        out Vector3[] localVertices,
        out int[] localTriangles)
    {
        chunkMesh = null;
        worldCenter = Vector3.zero;
        chunkArea = 0f;
        localVertices = null;
        localTriangles = null;

        TriangleCell[] cells = context.cells;
        Vector3[] sourceVertices = context.vertices;
        Vector2[] sourceUv = mesh != null ? mesh.uv : null;
        bool hasUv = sourceUv != null && sourceUv.Length == sourceVertices.Length;

        var vertexRemap = new Dictionary<int, int>(Mathf.Max(64, removedTriangles.Count / 2));
        var worldVertexBuffer = new List<Vector3>(Mathf.Max(64, removedTriangles.Count));
        List<Vector2> uvBuffer = hasUv ? new List<Vector2>(Mathf.Max(64, removedTriangles.Count)) : null;
        var triangleBuffer = new List<int>(Mathf.Max(96, removedTriangles.Count * 3));

        for (int i = 0; i < removedTriangles.Count; i++)
        {
            int triId = removedTriangles[i];
            if (triId < 0 || triId >= cells.Length)
                continue;

            TriangleCell cell = cells[triId];
            if (cell == null)
                continue;

            if (!TryMapWorldVertex(cell.v0, sourceVertices, sourceUv, hasUv, vertexRemap, worldVertexBuffer, uvBuffer, out int a))
                continue;
            if (!TryMapWorldVertex(cell.v1, sourceVertices, sourceUv, hasUv, vertexRemap, worldVertexBuffer, uvBuffer, out int b))
                continue;
            if (!TryMapWorldVertex(cell.v2, sourceVertices, sourceUv, hasUv, vertexRemap, worldVertexBuffer, uvBuffer, out int c))
                continue;

            Vector3 wa = worldVertexBuffer[a];
            Vector3 wb = worldVertexBuffer[b];
            Vector3 wc = worldVertexBuffer[c];
            chunkArea += Vector3.Cross(wb - wa, wc - wa).magnitude * 0.5f;

            triangleBuffer.Add(a);
            triangleBuffer.Add(b);
            triangleBuffer.Add(c);
        }

        if (triangleBuffer.Count <= 0 || worldVertexBuffer.Count < 3)
            return false;

        for (int i = 0; i < worldVertexBuffer.Count; i++)
            worldCenter += worldVertexBuffer[i];
        worldCenter /= worldVertexBuffer.Count;

        localVertices = new Vector3[worldVertexBuffer.Count];
        for (int i = 0; i < worldVertexBuffer.Count; i++)
            localVertices[i] = worldVertexBuffer[i] - worldCenter;
        localTriangles = triangleBuffer.ToArray();

        chunkMesh = new Mesh
        {
            name = $"TriCollapseChunkMesh_{Time.frameCount}"
        };
        if (localVertices.Length > 65535)
            chunkMesh.indexFormat = IndexFormat.UInt32;

        chunkMesh.vertices = localVertices;
        chunkMesh.triangles = localTriangles;
        if (hasUv && uvBuffer != null && uvBuffer.Count == localVertices.Length)
            chunkMesh.SetUVs(0, uvBuffer);
        chunkMesh.RecalculateNormals();
        chunkMesh.RecalculateBounds();
        return true;
    }

    bool TryMapWorldVertex(
        int sourceVertexId,
        Vector3[] sourceVertices,
        Vector2[] sourceUv,
        bool hasUv,
        Dictionary<int, int> remap,
        List<Vector3> worldVertexBuffer,
        List<Vector2> uvBuffer,
        out int mappedId)
    {
        mappedId = -1;
        if (sourceVertexId < 0 || sourceVertexId >= sourceVertices.Length)
            return false;

        if (remap.TryGetValue(sourceVertexId, out mappedId))
            return true;

        mappedId = worldVertexBuffer.Count;
        remap[sourceVertexId] = mappedId;
        worldVertexBuffer.Add(transform.TransformPoint(sourceVertices[sourceVertexId]));
        if (hasUv && uvBuffer != null)
            uvBuffer.Add(sourceUv[sourceVertexId]);
        return true;
    }

    void UpdateCollapseChunkRuntime()
    {
        if (collapseChunkRuntimeStates.Count <= 0)
        {
            TryDestroyDetachedChunkRootIfEmpty();
            return;
        }

        for (int i = collapseChunkRuntimeStates.Count - 1; i >= 0; i--)
        {
            CollapseChunkRuntimeState state = collapseChunkRuntimeStates[i];
            if (!state.root)
            {
                DestroyCollapseChunkStateAssets(state);
                collapseChunkRuntimeStates.RemoveAt(i);
            }
        }

        TryDestroyDetachedChunkRootIfEmpty();
    }

    void TrimCollapseChunkOverflow()
    {
        int maxCount = Mathf.Max(1, collapseChunkMaxActiveCount);
        while (collapseChunkRuntimeStates.Count > maxCount)
        {
            CollapseChunkRuntimeState oldest = collapseChunkRuntimeStates[0];
            DestroyCollapseChunkState(oldest);
            collapseChunkRuntimeStates.RemoveAt(0);
        }
    }

    void DisposeCollapseChunkRuntime()
    {
        // Detached chunks can split into independent siblings.
        // When this chunk is destroyed, do not cascade-delete spawned siblings.
        if (disableConnectivityCollapseResolve)
        {
            collapseChunkRuntimeStates.Clear();
            return;
        }

        for (int i = 0; i < collapseChunkRuntimeStates.Count; i++)
            DestroyCollapseChunkState(collapseChunkRuntimeStates[i]);

        collapseChunkRuntimeStates.Clear();
    }

    void DestroyCollapseChunkState(CollapseChunkRuntimeState state)
    {
        if (state.root)
            DestroyRuntimeObject(state.root);
        DestroyCollapseChunkStateAssets(state);
    }

    void DestroyCollapseChunkStateAssets(CollapseChunkRuntimeState state)
    {
        if (state.runtimeMesh)
            DestroyRuntimeObject(state.runtimeMesh);
        if (state.runtimePresentationConfig)
            DestroyRuntimeObject(state.runtimePresentationConfig);
    }

    static void DestroyRuntimeObject(Object obj)
    {
        if (!obj)
            return;

        if (Application.isPlaying)
            Object.Destroy(obj);
        else
            Object.DestroyImmediate(obj);
    }

    void ArmCollapseChunkPhysics(Rigidbody2D body, Collider2D chunkCollider)
    {
        if (!body)
            return;

        StartCoroutine(ActivateCollapseChunkPhysicsNextFixedStep(body, chunkCollider));
    }

    System.Collections.IEnumerator ActivateCollapseChunkPhysicsNextFixedStep(Rigidbody2D body, Collider2D chunkCollider)
    {
        if (!body)
            yield break;

        Collider2D[] ignoredStaticSupportColliders = null;
        if (!disableConnectivityCollapseResolve && chunkCollider)
        {
            ignoredStaticSupportColliders = ResolveStaticSupportColliders();
            SetIgnoreStaticSupportCollisions(chunkCollider, ignoredStaticSupportColliders, true);
        }

        Vector2 inheritedVelocity = body.velocity;
        float inheritedAngularVelocity = body.angularVelocity;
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

        if (chunkCollider && ignoredStaticSupportColliders != null && ignoredStaticSupportColliders.Length > 0)
        {
            float restoreDelay = Mathf.Max(0.12f, supportRebuildMaxDelay + supportRebuildMinInterval);
            if (restoreDelay > 0f)
                yield return new WaitForSeconds(restoreDelay);
            SetIgnoreStaticSupportCollisions(chunkCollider, ignoredStaticSupportColliders, false);
        }
    }

    Collider2D[] ResolveStaticSupportColliders()
    {
        Transform supportRoot = transform.Find("PlayerSupport2D");
        if (!supportRoot)
            return null;

        return supportRoot.GetComponents<Collider2D>();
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
            TriangleCell c = cells[i];
            if (c != null && c.alive)
                return;
        }

        collapseChunkSelfDestroyQueued = true;
        GameObject ownerRoot = transform.parent ? transform.parent.gameObject : gameObject;
        DestroyRuntimeObject(ownerRoot);
    }
}
