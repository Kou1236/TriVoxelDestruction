using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace TriVoxel.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TriDestructionOrchestrator), typeof(TriVoxelMeshContext))]
    public sealed class TriRuntimeCollisionDiagnostics : MonoBehaviour
    {
        const int MaxColliderEntriesPerLog = 8;

        TriDestructionOrchestrator orchestrator;
        TriVoxelMeshContext context;
        PlayerMovement2D playerMovement;
        readonly List<int> lastRemovedTriangles = new List<int>(256);

        int currentSessionId;
        int fixedStepsRemaining;
        int fixedStepsLogged;
        int lastRemovedTriangleCount;
        int lastRemovedFrame = -1;
        int lastRuntimeMeshCommittedFrame = -1;
        bool lastForceImmediateSupportRemoval;
        int runtimeInitializedFrame = -1;
        float nextAutoAnomalyLogAt;

        void Awake()
        {
            ResolveReferences();
        }

        void OnEnable()
        {
            ResolveReferences();
            if (!orchestrator)
                return;

            orchestrator.RuntimeInitialized += OnRuntimeInitialized;
            orchestrator.TrianglesRemovedBatch += OnTrianglesRemovedBatch;
            orchestrator.RuntimeMeshCommitted += OnRuntimeMeshCommitted;
        }

        void OnDisable()
        {
            if (!orchestrator)
                return;

            orchestrator.RuntimeInitialized -= OnRuntimeInitialized;
            orchestrator.TrianglesRemovedBatch -= OnTrianglesRemovedBatch;
            orchestrator.RuntimeMeshCommitted -= OnRuntimeMeshCommitted;
        }

        void OnRuntimeInitialized(TriTerrainRuntimeInitializedEvent runtimeEvent)
        {
            context = runtimeEvent.Context ? runtimeEvent.Context : GetComponent<TriVoxelMeshContext>();
            fixedStepsRemaining = 0;
            fixedStepsLogged = 0;
            lastRemovedTriangleCount = 0;
            lastRemovedFrame = -1;
            lastRuntimeMeshCommittedFrame = -1;
            runtimeInitializedFrame = Time.frameCount;
            nextAutoAnomalyLogAt = 0f;
            lastRemovedTriangles.Clear();
            ResolvePlayerMovement(true);
        }

        void OnTrianglesRemovedBatch(TriTrianglesRemovedBatchEvent batchEvent)
        {
            if (!DiagnosticsEnabled)
                return;

            IReadOnlyList<int> removedTriangles = batchEvent.RemovedTriangles;
            if (removedTriangles == null || removedTriangles.Count == 0)
                return;
            if (Time.frameCount == runtimeInitializedFrame)
                return;
            if (!ShouldArm(removedTriangles.Count, batchEvent.ForceImmediateSupportRemoval))
                return;

            currentSessionId++;
            fixedStepsRemaining = Mathf.Max(1, orchestrator.collisionDiagnosticsFixedSteps);
            fixedStepsLogged = 0;
            lastRemovedTriangleCount = removedTriangles.Count;
            lastRemovedFrame = Time.frameCount;
            lastRuntimeMeshCommittedFrame = -1;
            lastForceImmediateSupportRemoval = batchEvent.ForceImmediateSupportRemoval;
            CacheRemovedTriangles(removedTriangles);

            LogSnapshot("removed-batch");
        }

        void OnRuntimeMeshCommitted(TriRuntimeMeshAppliedEvent runtimeEvent)
        {
            if (!DiagnosticsEnabled || currentSessionId <= 0)
                return;

            lastRuntimeMeshCommittedFrame = Time.frameCount;
            LogSnapshot("runtime-mesh-committed");
        }

        void FixedUpdate()
        {
            if (!DiagnosticsEnabled)
                return;

            if (fixedStepsRemaining > 0)
            {
                fixedStepsLogged++;
                LogSnapshot("fixed-step-" + fixedStepsLogged);
                fixedStepsRemaining--;
            }

            ResolvePlayerMovement(false);
            if (!playerMovement || !playerMovement.HasSupportGroundingAnomaly || Time.time < nextAutoAnomalyLogAt)
                return;

            nextAutoAnomalyLogAt = Time.time + 0.2f;
            LogSnapshot("auto-support-grounding-anomaly");
        }

        bool DiagnosticsEnabled =>
            orchestrator &&
            orchestrator.enableRuntimeCollisionDiagnostics &&
            (UnityEngine.Application.isEditor || Debug.isDebugBuild);

        bool ShouldArm(int removedTriangleCount, bool forceImmediateSupportRemoval)
        {
            if (forceImmediateSupportRemoval)
                return true;
            if (!orchestrator)
                return false;

            if (removedTriangleCount >= Mathf.Max(1, orchestrator.collisionDiagnosticsMinRemovedTriangles))
                return true;

            ResolvePlayerMovement(false);
            return removedTriangleCount > 0 && playerMovement && playerMovement.IsGrounded;
        }

        void LogSnapshot(string phase)
        {
            ResolveReferences();
            ResolvePlayerMovement(false);

            StringBuilder sb = new StringBuilder(1536);
            sb.Append("[TriRuntimeCollisionDiagnostics] session=").Append(currentSessionId)
              .Append(" phase=").Append(phase)
              .Append(" frame=").Append(Time.frameCount)
              .Append(" removedFrame=").Append(lastRemovedFrame)
              .Append(" runtimeMeshCommittedFrame=").Append(lastRuntimeMeshCommittedFrame)
              .Append(" removedTriangles=").Append(lastRemovedTriangleCount)
              .Append(" forceImmediateSupportRemoval=").Append(lastForceImmediateSupportRemoval)
              .Append(" removedStillAlive=").Append(CountRemovedTrianglesStillAlive())
              .Append(" terrain=").Append(name);

            AppendSupportState(sb);
            AppendTerrainColliderState(sb);
            AppendMeshColliderState(sb);
            AppendPlayerState(sb);

            Debug.LogWarning(sb.ToString(), this);
        }

        void AppendSupportState(StringBuilder sb)
        {
            Transform supportRoot = transform.Find("PlayerSupport2D");
            if (!supportRoot)
            {
                sb.Append(" supportRoot=<missing>");
                return;
            }

            PolygonCollider2D polygon = supportRoot.GetComponent<PolygonCollider2D>();
            CompositeCollider2D composite = supportRoot.GetComponent<CompositeCollider2D>();
            Rigidbody2D supportBody = supportRoot.GetComponent<Rigidbody2D>();
            sb.Append(" supportRoot=").Append(supportRoot.name);
            if (supportBody)
                sb.Append("/").Append(supportBody.bodyType);
            if (polygon)
            {
                sb.Append(" polygon(enabled=").Append(polygon.enabled)
                  .Append(",pathCount=").Append(polygon.pathCount)
                  .Append(",usedByComposite=").Append(polygon.usedByComposite)
                  .Append(",layer=").Append(polygon.gameObject.layer)
                  .Append(')');
            }
            else
            {
                sb.Append(" polygon=<missing>");
            }

            if (composite)
            {
                sb.Append(" composite(enabled=").Append(composite.enabled)
                  .Append(",pathCount=").Append(composite.pathCount)
                  .Append(",pointCount=").Append(composite.pointCount)
                  .Append(')');
            }
            else
            {
                sb.Append(" composite=<missing>");
            }
        }

        void AppendTerrainColliderState(StringBuilder sb)
        {
            Transform supportRoot = transform.Find("PlayerSupport2D");
            Collider2D[] colliders = GetComponentsInChildren<Collider2D>(true);
            List<Collider2D> terrainColliders = new List<Collider2D>(colliders.Length);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider2D collider = colliders[i];
                if (!collider)
                    continue;
                if (supportRoot && (collider.transform == supportRoot || collider.transform.IsChildOf(supportRoot)))
                    continue;
                terrainColliders.Add(collider);
            }

            sb.Append(" terrain2DColliders=").Append(terrainColliders.Count).Append('[');
            for (int i = 0; i < terrainColliders.Count && i < MaxColliderEntriesPerLog; i++)
            {
                if (i > 0)
                    sb.Append("; ");
                AppendColliderSummary(sb, terrainColliders[i]);
            }
            sb.Append(']');
        }

        void AppendMeshColliderState(StringBuilder sb)
        {
            MeshCollider meshCollider = GetComponent<MeshCollider>();
            if (!meshCollider)
            {
                sb.Append(" meshCollider=<missing>");
                return;
            }

            int triangleCount = meshCollider.sharedMesh ? meshCollider.sharedMesh.triangles.Length / 3 : 0;
            sb.Append(" meshCollider(enabled=").Append(meshCollider.enabled)
              .Append(",sharedMeshTriangles=").Append(triangleCount)
              .Append(')');
        }

        void AppendPlayerState(StringBuilder sb)
        {
            if (!playerMovement)
            {
                sb.Append(" player=<missing>");
                return;
            }

            sb.Append(' ').Append(playerMovement.BuildGroundingDebugSnapshot(4));
        }

        int CountRemovedTrianglesStillAlive()
        {
            if (!context || context.cells == null || lastRemovedTriangles.Count <= 0)
                return -1;
            int stillAliveCount = 0;
            for (int i = 0; i < lastRemovedTriangles.Count; i++)
            {
                int triId = lastRemovedTriangles[i];
                if (triId < 0 || triId >= context.cells.Length)
                    continue;
                TriangleCell cell = context.cells[triId];
                if (cell != null && cell.alive)
                    stillAliveCount++;
            }
            return stillAliveCount;
        }

        void CacheRemovedTriangles(IReadOnlyList<int> removedTriangles)
        {
            lastRemovedTriangles.Clear();
            if (removedTriangles == null)
                return;

            int maxTracked = Mathf.Min(removedTriangles.Count, 256);
            for (int i = 0; i < maxTracked; i++)
                lastRemovedTriangles.Add(removedTriangles[i]);
        }

        void ResolveReferences()
        {
            if (!orchestrator)
                orchestrator = GetComponent<TriDestructionOrchestrator>();
            if (!context)
                context = GetComponent<TriVoxelMeshContext>();
        }

        void ResolvePlayerMovement(bool forceRefresh)
        {
            if (!forceRefresh && playerMovement)
                return;

            playerMovement = null;
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject)
                playerMovement = playerObject.GetComponent<PlayerMovement2D>();
            if (!playerMovement)
                playerMovement = FindObjectOfType<PlayerMovement2D>();
        }

        static void AppendColliderSummary(StringBuilder sb, Collider2D collider)
        {
            if (!collider)
            {
                sb.Append("<null>");
                return;
            }

            Rigidbody2D attachedBody = collider.attachedRigidbody;
            sb.Append(collider.name)
              .Append('/')
              .Append(collider.GetType().Name)
              .Append("@L").Append(collider.gameObject.layer)
              .Append("(enabled=").Append(collider.enabled)
              .Append(",trigger=").Append(collider.isTrigger);
            if (attachedBody)
                sb.Append(",body=").Append(attachedBody.bodyType);
            if (collider is PolygonCollider2D polygon)
                sb.Append(",pathCount=").Append(polygon.pathCount);
            if (collider is CompositeCollider2D composite)
                sb.Append(",pathCount=").Append(composite.pathCount).Append(",pointCount=").Append(composite.pointCount);
            sb.Append(')');
        }
    }
}
