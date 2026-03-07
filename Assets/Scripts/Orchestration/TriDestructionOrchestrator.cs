using UnityEngine;
using System;
using System.Collections.Generic;
using TriVoxel.Runtime.Application.Config;
using TriVoxel.Runtime.Application.Destruction;
using TriVoxel.Runtime.Application.Presentation;

namespace TriVoxel.Runtime
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshCollider))]
    [RequireComponent(typeof(TriVoxelMeshContext))]
    [RequireComponent(typeof(TriFractureSystem))]
    public partial class TriDestructionOrchestrator : MonoBehaviour
    {
        const int LargeFractureTipCleanupThreshold = 128;
        const int DefaultMassiveCollapseTipCleanupDeferThreshold = 512;
        const int LocalizedTipCleanupSeedMax = 96;
        const int LargeFractureTipCleanupSeedSampleMax = 160;
        const int LocalizedTipCleanupDamageSeedMax = 48;
        const int LocalizedTipCleanupNeighborDepth = 2;
        const int DeferredTipCleanupSeedMax = 96;
        const int DefaultDeferredTipCleanupIterations = 1;
        const float DeferredTipCleanupQuietDelay = 0.12f;

        public Camera cam;
        public TriDestructionConfig tuning;
        [Header("Gameplay Presentation Config")]
        public TriGameplayPresentationConfig gameplayPresentationConfig;
        [Header("Scale Normalization")]
        bool useTerrainRelativeThresholds = true;
        float thresholdReferenceHeight = 10f;

        [Header("Input")]
        [HideInInspector] public bool enableLeftClickDig = true;
        [Header("Dig")]
        public Transform digReference;
        [HideInInspector] public bool autoFindDigReferenceByTag = true;
        [HideInInspector] public string digReferenceTag = "Player";
        [HideInInspector] public float digRange = 2.5f;
        [HideInInspector, Min(0.01f)] public float digHoldInterval = 0.08f;
        [HideInInspector, Range(1f, 180f)] public float digConeAngle = 90f;
        [HideInInspector] public bool digUseConeSelection = true;
        [HideInInspector] public bool showDigPreview = true;
        [HideInInspector] public bool allowDigPreviewToggle = true;
        [HideInInspector] public KeyCode digPreviewToggleKey = KeyCode.G;
        [HideInInspector] public Color digPreviewColor = new Color(1f, 0.9f, 0.2f, 1f);
        [HideInInspector, Min(0.001f)] public float digPreviewLineWidth = 0.06f;
        [HideInInspector] public float digPreviewDepthOffset = -0.015f;

        float clickDamage = 0.4f;
        [Header("Tip Cleanup")]
        [Min(0f)] public float tipCleanupMinCenterY = 0.05f;
        int startupTipCleanupIterations = 2;
        int runtimeTipCleanupIterations = 3;
        [Header("Stress Propagation")]
        bool useStressPropagation = true;
        int stressSourceCount = 3;
        int stressMaxHops = 10;
        float stressFalloffPerHop = 0.72f;
        float stressDelayPerHop = 0.05f;
        float stressMinDamage = 0.03f;
        int stressMaxQueuedHits = 20000;
        int stressApplyBudgetPerFrame = 256;

        [Header("Player Support 2D")]
        [HideInInspector] public bool generatePlayerSupportCollider = true;
        [HideInInspector] public bool updatePlayerSupportAfterFracture = true;
        [HideInInspector, Min(0f)] public float supportRebuildMinInterval = 0.05f;
        [HideInInspector, Min(0f)] public float supportRebuildMaxDelay = 0.2f;
        [HideInInspector] public bool supportCompactionEnableFullRebuild = true;
        [HideInInspector, Min(0f)] public float supportCompactionRebuildCooldown = 1.2f;
        [HideInInspector, Min(1)] public int supportDirtyProcessBudgetPerRebuild = 192;
        [HideInInspector] public bool supportAdaptiveDirtyBudget = true;
        [HideInInspector, Min(1)] public int supportDirtyProcessMinBudgetPerRebuild = 24;
        [HideInInspector, Min(0)] public int supportImmediateCollapseBatchThreshold = 10;
        [HideInInspector] public bool isolateSupportLayerForPlayerOnly = true;
        [HideInInspector] public string playerLayerName = "Player";
        [HideInInspector] public string supportLayerName = "PlayerSupport";
        [HideInInspector] public bool supportAlsoCollideWithSupport = true;
        [HideInInspector] public bool supportAlsoCollideWithProjectile = true;
        [HideInInspector] public string projectileLayerName = "Projectile";
        [HideInInspector, Min(0)] public int supportCompactionCollapsedThreshold = 256;
        [HideInInspector, Range(0, 31)] public int playerLayerFallback = 8;
        [HideInInspector, Range(0, 31)] public int supportLayerFallback = 9;
        [HideInInspector, Range(0, 31)] public int projectileLayerFallback = 10;
        [Header("Runtime Collision Diagnostics")]
        [HideInInspector] public bool enableRuntimeCollisionDiagnostics = true;
        [HideInInspector, Min(1)] public int collisionDiagnosticsMinRemovedTriangles = 8;
        [HideInInspector, Min(1)] public int collisionDiagnosticsFixedSteps = 4;

        [Header("Runtime Mesh Sync")]
        [HideInInspector] public bool updateRuntimeMeshColliderAfterFracture = true;
        [HideInInspector] public bool meshColliderCoalesceRebind = true;
        [HideInInspector, Min(0f)] public float meshColliderRebindInterval = 0.05f;
        [HideInInspector, Min(0f)] public float meshColliderRebindMaxDelay = 0.2f;
        [HideInInspector] public bool recalculateMeshBoundsEachApply = false;
        [HideInInspector] public bool meshColliderForceNullBeforeRebind = false;
        [Header("Ink Edge Outline")]
        [HideInInspector] public bool enableInkEdgeOutline = true;
        [HideInInspector, Min(0.001f)] public float inkEdgeOutlineWidth = 0.06f;
        [HideInInspector] public float inkEdgeOutlineDepthOffset = -0.002f;
        [HideInInspector] public Color inkEdgeOutlineColor = new Color(0.09f, 0.09f, 0.09f, 0.95f);
        [HideInInspector, Range(0.05f, 1f)] public float inkEdgeOutlineInnerFeather = 0.45f;
        [HideInInspector, Range(0f, 1f)] public float inkEdgeOutlineNoiseAmount = 0f;
        [HideInInspector, Min(1f)] public float inkEdgeOutlineNoiseFrequency = 12f;
        [HideInInspector, Min(0f)] public float inkEdgeOutlineAlphaClip = 0.12f;

        [Header("Collapse Smoothing")]
        [HideInInspector, Min(1)] public int massiveCollapseTipCleanupDeferThreshold = DefaultMassiveCollapseTipCleanupDeferThreshold;
        [HideInInspector, Min(1)] public int deferredTipCleanupIterations = DefaultDeferredTipCleanupIterations;
        [HideInInspector, Min(0f)] public float tipCleanupMinInterval = 0.06f;
        [HideInInspector, Min(1)] public int tipCleanupCoalesceFractureRemovedThreshold = 24;

        [Header("Collapse Chunk Drop")]
        [HideInInspector] public bool spawnDetachedCollapseChunk = true;
        [HideInInspector] public bool disableConnectivityCollapseResolve = false;
        [HideInInspector] public bool disableAnchorRules = false;
        [HideInInspector, Min(1)] public int collapseChunkMinTriangles = 96;
        [HideInInspector, Min(0f)] public float collapseChunkMinArea = 0.25f;
        [HideInInspector, Min(0.001f)] public float collapseChunkColliderThickness = 0.12f;
        [HideInInspector, Min(0.01f)] public float collapseChunkMassPerArea = 1.2f;
        [HideInInspector, Min(0f)] public float collapseChunkLifetime = 10f;
        [HideInInspector, Min(1)] public int collapseChunkMaxActiveCount = 6;
        [HideInInspector] public bool collapseChunkAllowSpinAroundPlaneNormal = false;

        [Header("Frame Budget Scheduler")]
        [HideInInspector] public bool enableFrameBudgetScheduler = true;
        [HideInInspector, Min(0.1f)] public float frameBudgetMs = 2f;
        [HideInInspector, Min(0f)] public float fractureResolveEstimatedMs = 0.9f;
        [HideInInspector, Min(0f)] public float meshApplyEstimatedMs = 0.7f;
        [HideInInspector, Min(0f)] public float meshColliderRebindEstimatedMs = 0.8f;
        [HideInInspector, Min(0f)] public float fractureFinalizeMinInterval = 0.04f;
        [HideInInspector, Min(0f)] public float fractureFinalizeMaxDelay = 0.15f;
        [HideInInspector, Min(0f)] public float tipCleanupEstimatedMs = 0.6f;
        [HideInInspector, Min(0f)] public float supportRebuildEstimatedMs = 0.8f;

        [Header("Explosion Preview")]
        [HideInInspector] public bool showExplosionPreview = true;
        [HideInInspector] public Color explosionPreviewColor = new Color(1f, 0.35f, 0.2f, 0.32f);
        [HideInInspector] public float explosionPreviewDepthOffset = -0.01f;

        [Header("Camera Shake")]
        [HideInInspector] public bool enableCameraShake = true;
        [HideInInspector, Min(0f)] public float cameraShakeFrequency = 30f;
        [HideInInspector, Min(0f)] public float digShakeAmplitude = 0.04f;
        [HideInInspector, Min(0f)] public float digShakeDuration = 0.08f;
        [HideInInspector, Min(0f)] public float explosionShakeBaseAmplitude = 0.11f;
        [HideInInspector, Min(0f)] public float explosionShakeDuration = 0.2f;
        [HideInInspector, Min(0f)] public float explosionShakeRadiusFactor = 0.02f;
        [HideInInspector, Min(0f)] public float explosionShakeDamageFactor = 0.025f;
        [HideInInspector, Min(0f)] public float explosionShakeMaxAmplitude = 0.35f;

        private float explosionDamageMultiplier = 1f;
        private TriGameplayPresentationSnapshot presentationSnapshot;

        private TriVoxelMeshContext context;
        private TriFractureSystem fractureSystem;
        private Mesh mesh;
        private int[] runtimeTriangles;
        private readonly TriStressPropagationService stressService = new TriStressPropagationService();
        private readonly TriTopologyBatchTracker topologyBatchTracker = new TriTopologyBatchTracker();
        private readonly TriRuntimeMeshSyncState meshSyncState = new TriRuntimeMeshSyncState();
        private readonly TriDeferredTipCleanupState tipCleanupState = new TriDeferredTipCleanupState();
        private readonly TriFractureFinalizeGate fractureFinalizeGate = new TriFractureFinalizeGate();
        private readonly TriDigPreviewPresenter digPreviewPresenter = new TriDigPreviewPresenter();
        private readonly TriExplosionPreviewPresenter explosionPreviewPresenter = new TriExplosionPreviewPresenter();
        private bool forceImmediateSupportRemovalForNextRemovedBatch;
        private int currentDigTriangleId = -1;
        private float nextDigReferenceSearchAt;
        private float nextDigTickAt;
        private readonly List<int> explosionCandidateTriangles = new List<int>(512);
        private float terrainHeightForThresholds = 1f;
        private bool runtimeInitialized;
        public event Action Initialized;
        public event Action<TriTerrainRuntimeInitializedEvent> RuntimeInitialized;
        public event Action<IReadOnlyList<int>> TrianglesRemoved;
        public event Action<TriTrianglesRemovedBatchEvent> TrianglesRemovedBatch;
        public event Action RuntimeMeshApplied;
        public event Action<TriRuntimeMeshAppliedEvent> RuntimeMeshCommitted;
        public event Action<TriCollapseChunkSpawnedEvent> CollapseChunkSpawned;

        public int PendingStressHitCount => stressService.PendingHitCount;
        public TriGameplayPresentationSnapshot PresentationSnapshot => presentationSnapshot;

        void Start()
        {
            EnsureRuntimeInitialized();
        }

        public void EnsureRuntimeInitialized()
        {
            if (runtimeInitialized)
                return;

            if (!cam) cam = Camera.main;
            tuning = TriConfigProvider.Resolve(tuning);
            ApplyGameplayPresentationConfig();

            ApplyTuning();

            context = GetComponent<TriVoxelMeshContext>();
            context.tuning = tuning;
            context.InitializeFromMesh();
            if (disableAnchorRules && context.cells != null)
            {
                for (int i = 0; i < context.cells.Length; i++)
                {
                    TriangleCell c = context.cells[i];
                    if (c != null)
                        TriTopologyMutationWriter.SetAnchored(c, false);
                }
            }
            terrainHeightForThresholds = TriScaleNormalizationUtil.ComputeYRange(context.vertices);
            topologyBatchTracker.ResetForTopology(
                context.cells != null ? context.cells.Length : 0,
                context.edges != null ? context.edges.Count : 0);

            fractureSystem = GetComponent<TriFractureSystem>();
            fractureSystem.ApplyExternalTuning(tuning);

            mesh = context.mesh;
            runtimeTriangles = mesh.triangles;
            EnsureSupportSubscriber();
            EnsureInkEdgeOutlineSubscriber();
            EnsureRuntimeCollisionDiagnostics();
            RuntimeInitialized?.Invoke(new TriTerrainRuntimeInitializedEvent(
                this,
                context,
                tuning,
                gameplayPresentationConfig,
                presentationSnapshot));
            Initialized?.Invoke();

            BeginRemovedTriangleBatch();
            int startupTipRemovedCount = RemoveProtrudingTips(startupTipCleanupIterations);
            ApplyRuntimeTriangles(startupTipRemovedCount > 0, true, true);
            FlushPendingMeshColliderRebind(true);
            RemoveLegacyDebugHud();
            digPreviewPresenter.SetEnabled(showDigPreview);
            digPreviewPresenter.Prime(transform);
            explosionPreviewPresenter.Prime(transform);
            runtimeInitialized = true;
        }

        void ApplyTuning()
        {
            if (!tuning) return;

            clickDamage = tuning.clickDamage;
            useTerrainRelativeThresholds = tuning.useTerrainRelativeThresholds;
            thresholdReferenceHeight = Mathf.Max(0.1f, tuning.thresholdReferenceHeight);
            explosionDamageMultiplier = Mathf.Max(0f, tuning.explosionDamageMultiplier);
            useStressPropagation = tuning.useStressPropagation;
            stressSourceCount = Mathf.Max(1, tuning.stressSourceCount);
            stressMaxHops = Mathf.Max(0, tuning.stressMaxHops);
            stressFalloffPerHop = Mathf.Clamp01(tuning.stressFalloffPerHop);
            stressDelayPerHop = Mathf.Max(0f, tuning.stressDelayPerHop);
            stressMinDamage = Mathf.Max(0f, tuning.stressMinDamage);
            stressMaxQueuedHits = Mathf.Max(1, tuning.stressMaxQueuedHits);
            stressApplyBudgetPerFrame = Mathf.Max(1, tuning.stressApplyBudgetPerFrame);

            SyncStressSettings();

            int tipIterations = Mathf.Max(1, tuning.protrudingTipIterations);
            startupTipCleanupIterations = tipIterations;
            runtimeTipCleanupIterations = tipIterations;
        }

        void ApplyGameplayPresentationConfig()
        {
            presentationSnapshot = TriGameplayPresentationSnapshot.From(gameplayPresentationConfig);

            TriDigInteractionSettings digInteraction = presentationSnapshot.DigInteraction;
            enableLeftClickDig = digInteraction.EnableLeftClickDig;
            autoFindDigReferenceByTag = digInteraction.AutoFindDigReferenceByTag;
            digReferenceTag = digInteraction.DigReferenceTag;
            digRange = digInteraction.DigRange;
            digHoldInterval = digInteraction.DigHoldInterval;
            digConeAngle = digInteraction.DigConeAngle;
            digUseConeSelection = digInteraction.DigUseConeSelection;

            TriDigPreviewSettings digPreview = presentationSnapshot.DigPreview;
            showDigPreview = digPreview.ShowDigPreview;
            allowDigPreviewToggle = digPreview.AllowDigPreviewToggle;
            digPreviewToggleKey = digPreview.DigPreviewToggleKey;
            digPreviewColor = digPreview.DigPreviewColor;
            digPreviewLineWidth = digPreview.DigPreviewLineWidth;
            digPreviewDepthOffset = digPreview.DigPreviewDepthOffset;

            TriExplosionPreviewSettings explosionPreview = presentationSnapshot.ExplosionPreview;
            showExplosionPreview = explosionPreview.ShowExplosionPreview;
            explosionPreviewColor = explosionPreview.ExplosionPreviewColor;
            explosionPreviewDepthOffset = explosionPreview.ExplosionPreviewDepthOffset;

            TriCameraShakeSettings cameraShake = presentationSnapshot.CameraShake;
            enableCameraShake = cameraShake.EnableCameraShake;
            cameraShakeFrequency = cameraShake.CameraShakeFrequency;
            digShakeAmplitude = cameraShake.DigShakeAmplitude;
            digShakeDuration = cameraShake.DigShakeDuration;
            explosionShakeBaseAmplitude = cameraShake.ExplosionShakeBaseAmplitude;
            explosionShakeDuration = cameraShake.ExplosionShakeDuration;
            explosionShakeRadiusFactor = cameraShake.ExplosionShakeRadiusFactor;
            explosionShakeDamageFactor = cameraShake.ExplosionShakeDamageFactor;
            explosionShakeMaxAmplitude = cameraShake.ExplosionShakeMaxAmplitude;

            TriSupportRuntimeSettings support = presentationSnapshot.Support;
            generatePlayerSupportCollider = support.GeneratePlayerSupportCollider;
            updatePlayerSupportAfterFracture = support.UpdatePlayerSupportAfterFracture;
            supportRebuildMinInterval = support.SupportRebuildMinInterval;
            supportRebuildMaxDelay = support.SupportRebuildMaxDelay;
            supportCompactionEnableFullRebuild = support.SupportCompactionEnableFullRebuild;
            supportCompactionRebuildCooldown = support.SupportCompactionRebuildCooldown;
            supportDirtyProcessBudgetPerRebuild = support.SupportDirtyProcessBudgetPerRebuild;
            supportAdaptiveDirtyBudget = support.SupportAdaptiveDirtyBudget;
            supportDirtyProcessMinBudgetPerRebuild = support.SupportDirtyProcessMinBudgetPerRebuild;
            supportImmediateCollapseBatchThreshold = support.SupportImmediateCollapseBatchThreshold;
            isolateSupportLayerForPlayerOnly = support.IsolateSupportLayerForPlayerOnly;
            playerLayerName = support.PlayerLayerName;
            supportLayerName = support.SupportLayerName;
            supportAlsoCollideWithSupport = support.SupportAlsoCollideWithSupport;
            supportAlsoCollideWithProjectile = support.SupportAlsoCollideWithProjectile;
            projectileLayerName = support.ProjectileLayerName;
            supportCompactionCollapsedThreshold = support.SupportCompactionCollapsedThreshold;
            playerLayerFallback = support.PlayerLayerFallback;
            supportLayerFallback = support.SupportLayerFallback;
            projectileLayerFallback = support.ProjectileLayerFallback;

            TriMeshSyncSettings meshSync = presentationSnapshot.MeshSync;
            updateRuntimeMeshColliderAfterFracture = meshSync.UpdateRuntimeMeshColliderAfterFracture;
            meshColliderCoalesceRebind = meshSync.MeshColliderCoalesceRebind;
            meshColliderRebindInterval = meshSync.MeshColliderRebindInterval;
            meshColliderRebindMaxDelay = meshSync.MeshColliderRebindMaxDelay;
            recalculateMeshBoundsEachApply = meshSync.RecalculateMeshBoundsEachApply;
            meshColliderForceNullBeforeRebind = meshSync.MeshColliderForceNullBeforeRebind;

            TriOutlineSettings outline = presentationSnapshot.Outline;
            enableInkEdgeOutline = outline.EnableInkEdgeOutline;
            inkEdgeOutlineWidth = outline.InkEdgeOutlineWidth;
            inkEdgeOutlineDepthOffset = outline.InkEdgeOutlineDepthOffset;
            inkEdgeOutlineColor = outline.InkEdgeOutlineColor;
            inkEdgeOutlineInnerFeather = outline.InkEdgeOutlineInnerFeather;
            inkEdgeOutlineNoiseAmount = outline.InkEdgeOutlineNoiseAmount;
            inkEdgeOutlineNoiseFrequency = outline.InkEdgeOutlineNoiseFrequency;
            inkEdgeOutlineAlphaClip = outline.InkEdgeOutlineAlphaClip;

            TriCollapseSettings collapse = presentationSnapshot.Collapse;
            massiveCollapseTipCleanupDeferThreshold = collapse.MassiveCollapseTipCleanupDeferThreshold;
            deferredTipCleanupIterations = collapse.DeferredTipCleanupIterations;
            tipCleanupMinInterval = collapse.TipCleanupMinInterval;
            tipCleanupCoalesceFractureRemovedThreshold = collapse.TipCleanupCoalesceFractureRemovedThreshold;
            spawnDetachedCollapseChunk = collapse.SpawnDetachedCollapseChunk;
            collapseChunkMinTriangles = collapse.CollapseChunkMinTriangles;
            collapseChunkMinArea = collapse.CollapseChunkMinArea;
            collapseChunkColliderThickness = collapse.CollapseChunkColliderThickness;
            collapseChunkMassPerArea = collapse.CollapseChunkMassPerArea;
            collapseChunkLifetime = collapse.CollapseChunkLifetime;
            collapseChunkMaxActiveCount = collapse.CollapseChunkMaxActiveCount;
            collapseChunkAllowSpinAroundPlaneNormal = collapse.CollapseChunkAllowSpinAroundPlaneNormal;

            TriFrameBudgetSettings frameBudget = presentationSnapshot.FrameBudget;
            enableFrameBudgetScheduler = frameBudget.EnableFrameBudgetScheduler;
            frameBudgetMs = frameBudget.FrameBudgetMs;
            fractureResolveEstimatedMs = frameBudget.FractureResolveEstimatedMs;
            meshApplyEstimatedMs = frameBudget.MeshApplyEstimatedMs;
            meshColliderRebindEstimatedMs = frameBudget.MeshColliderRebindEstimatedMs;
            fractureFinalizeMinInterval = frameBudget.FractureFinalizeMinInterval;
            fractureFinalizeMaxDelay = frameBudget.FractureFinalizeMaxDelay;
            tipCleanupEstimatedMs = frameBudget.TipCleanupEstimatedMs;
            supportRebuildEstimatedMs = frameBudget.SupportRebuildEstimatedMs;
        }

        void RemoveLegacyDebugHud()
        {
            var hud = GetComponent<TriDestructionDebugHUD>();
            if (!hud)
                return;

            if (UnityEngine.Application.isPlaying)
                Destroy(hud);
            else
                DestroyImmediate(hud);
        }

        void EnsureSupportSubscriber()
        {
            if (!generatePlayerSupportCollider)
                return;

            if (!GetComponent<TriSupportColliderSubscriber>())
                gameObject.AddComponent<TriSupportColliderSubscriber>();
        }

        void EnsureInkEdgeOutlineSubscriber()
        {
            if (!GetComponent<TriInkEdgeOutlineSubscriber>())
                gameObject.AddComponent<TriInkEdgeOutlineSubscriber>();
        }

        void EnsureRuntimeCollisionDiagnostics()
        {
            if (!enableRuntimeCollisionDiagnostics)
                return;
            if (!(UnityEngine.Application.isEditor || Debug.isDebugBuild))
                return;

            if (!GetComponent<TriRuntimeCollisionDiagnostics>())
                gameObject.AddComponent<TriRuntimeCollisionDiagnostics>();
        }

        void Update()
        {
            SyncStressSettings();
            ProcessDeferredFractureFinalize();
            ProcessPendingStressHits();
            ProcessDeferredTipCleanup();
            ProcessDeferredRuntimeApply();
            UpdateCollapseChunkRuntime();

            if (allowDigPreviewToggle && Input.GetKeyDown(digPreviewToggleKey))
                digPreviewPresenter.ToggleEnabled();

            if (enableLeftClickDig)
            {
                UpdateDigTargetFromPlayer();
                if (Input.GetMouseButton(0) && Time.time >= nextDigTickAt)
                {
                    nextDigTickAt = Time.time + Mathf.Max(0.01f, digHoldInterval);
                    TryDigCurrentTarget();
                }
            }
            else
            {
                currentDigTriangleId = -1;
                UpdateDigPreview(-1);
            }

            FlushPendingMeshColliderRebind();
        }

        bool ApplyDamageToTriangle(int triangleIndex, float damage)
        {
            if (context == null)
                return false;
            if (topologyBatchTracker.DamageTouchedTriangleCount == 0 &&
                topologyBatchTracker.DamageBrokenEdgeCount == 0)
                fractureSystem?.PrepareConnectivityCacheForDamageBatch();
            bool changed = TriEdgeDamageService.ApplyDamageToTriangle(
                context.cells,
                context.edges,
                triangleIndex,
                damage,
                out bool edgeBrokenStateChanged,
                edgeId => { TryRecordDamageBrokenEdge(edgeId); });
            if (changed)
                TryRecordDamageTouchedTriangle(triangleIndex);
            if (edgeBrokenStateChanged)
                topologyBatchTracker.MarkDamageBatchEdgeBroken();
            return changed;
        }

        void ApplyRuntimeTriangles(bool geometryChanged = true, bool forceRuntimeMeshAppliedEvent = false, bool forceImmediate = false)
        {
            if (geometryChanged && !forceImmediate && !CanRunMeshApplyWithinFrameBudget())
            {
                RecordFinalizeMeshApplyDeferred();
                meshSyncState.DeferRuntimeApply(geometryChanged, forceRuntimeMeshAppliedEvent);
                return;
            }

            float publishRemovedStartAt = Time.realtimeSinceStartup;
            PublishRemovedTriangles();
            RecordFinalizePublishRemovedElapsed((Time.realtimeSinceStartup - publishRemovedStartAt) * 1000f);
            if (geometryChanged)
            {
                float meshApplyStartAt = Time.realtimeSinceStartup;
                mesh.triangles = runtimeTriangles;
                if (recalculateMeshBoundsEachApply)
                    mesh.RecalculateBounds();

                if (updateRuntimeMeshColliderAfterFracture)
                {
                    if (meshColliderCoalesceRebind)
                    {
                        meshSyncState.RequestMeshColliderRebind(meshColliderRebindInterval);
                    }
                    else
                    {
                        meshSyncState.RequestMeshColliderRebind(0f);
                        FlushPendingMeshColliderRebind(true);
                    }
                }
                else
                {
                    meshSyncState.ClearMeshColliderRebind();
                }

                context.indices = runtimeTriangles;
                float meshApplyElapsedMs = (Time.realtimeSinceStartup - meshApplyStartAt) * 1000f;
                RecordFinalizeMeshApplyElapsed(meshApplyElapsedMs);
                ReportFrameBudgetActual(meshApplyElapsedMs);
            }

            if (geometryChanged || forceRuntimeMeshAppliedEvent)
            {
                float runtimeMeshAppliedStartAt = Time.realtimeSinceStartup;
                RuntimeMeshCommitted?.Invoke(new TriRuntimeMeshAppliedEvent(
                    this,
                    geometryChanged,
                    forceRuntimeMeshAppliedEvent,
                    forceImmediate));
                RuntimeMeshApplied?.Invoke();
                RecordFinalizeRuntimeMeshAppliedEventElapsed((Time.realtimeSinceStartup - runtimeMeshAppliedStartAt) * 1000f);
            }
        }

        public bool ConsumeForceImmediateSupportRemovalForNextRemovedBatch()
        {
            if (!forceImmediateSupportRemovalForNextRemovedBatch)
                return false;

            forceImmediateSupportRemovalForNextRemovedBatch = false;
            return true;
        }

        void FlushPendingMeshColliderRebind(bool forceNow = false)
        {
            if (!meshSyncState.HasPendingMeshColliderRebind)
                return;

            bool maxDelayExceeded = meshSyncState.HasMeshColliderRebindExceededMaxDelay(meshColliderRebindMaxDelay);
            if (!meshSyncState.ShouldFlushMeshColliderRebind(forceNow, meshColliderRebindInterval, meshColliderRebindMaxDelay))
                return;
            if (!forceNow && !maxDelayExceeded && !CanRunMeshColliderRebindWithinFrameBudget())
                return;

            var col = GetComponent<MeshCollider>();
            float rebindStartAt = Time.realtimeSinceStartup;
            TriMeshColliderUtil.RebindSharedMesh(col, mesh, meshColliderForceNullBeforeRebind);
            float rebindElapsedMs = (Time.realtimeSinceStartup - rebindStartAt) * 1000f;
            RecordFinalizeMeshColliderRebindElapsed(rebindElapsedMs);
            ReportFrameBudgetActual(rebindElapsedMs);
            meshSyncState.MarkMeshColliderRebound(meshColliderRebindInterval);
        }

        bool CanRunTipCleanupWithinFrameBudget()
        {
            if (!enableFrameBudgetScheduler)
                return true;

            return TriFrameBudgetScheduler.HasBudget(frameBudgetMs, tipCleanupEstimatedMs);
        }

        bool CanRunFractureWithinFrameBudget()
        {
            if (!enableFrameBudgetScheduler)
                return true;

            return TriFrameBudgetScheduler.HasBudget(frameBudgetMs, fractureResolveEstimatedMs);
        }

        bool CanRunMeshApplyWithinFrameBudget()
        {
            if (!enableFrameBudgetScheduler)
                return true;

            return TriFrameBudgetScheduler.HasBudget(frameBudgetMs, meshApplyEstimatedMs);
        }

        bool CanRunMeshColliderRebindWithinFrameBudget()
        {
            if (!enableFrameBudgetScheduler)
                return true;

            return TriFrameBudgetScheduler.HasBudget(frameBudgetMs, meshColliderRebindEstimatedMs);
        }

        void ReportFrameBudgetActual(float elapsedMs)
        {
            if (!enableFrameBudgetScheduler)
                return;

            TriFrameBudgetScheduler.ReportActual(elapsedMs);
        }

        public bool TryStartSupportRebuildWithinFrameBudget()
        {
            if (!enableFrameBudgetScheduler)
                return true;

            return TriFrameBudgetScheduler.HasBudget(frameBudgetMs, supportRebuildEstimatedMs);
        }

        public void ReportSupportRebuildElapsed(float elapsedMs)
        {
            ReportFrameBudgetActual(elapsedMs);
            if (elapsedMs <= 0f)
                return;

            // Runtime EMA to keep budget estimation close to real support rebuild cost.
            float nextEstimate = Mathf.Lerp(
                Mathf.Max(0f, supportRebuildEstimatedMs),
                elapsedMs,
                0.2f);
            supportRebuildEstimatedMs = Mathf.Clamp(nextEstimate, 0.05f, 20f);
            RecordSupportRebuildTelemetry(elapsedMs);
        }

        int ResolveSupportDirtyProcessBudgetPerRebuild()
        {
            int maxBudget = Mathf.Max(1, supportDirtyProcessBudgetPerRebuild);
            if (!supportAdaptiveDirtyBudget || !enableFrameBudgetScheduler)
                return maxBudget;

            int minBudget = Mathf.Clamp(supportDirtyProcessMinBudgetPerRebuild, 1, maxBudget);
            float estimatedMs = Mathf.Max(0.0001f, supportRebuildEstimatedMs);
            float perTriangleMs = estimatedMs / maxBudget;
            if (perTriangleMs <= 0f)
                return maxBudget;

            float remainingMs = Mathf.Max(0f, frameBudgetMs - TriFrameBudgetScheduler.GetSpentMs());
            int adaptiveBudget = Mathf.FloorToInt(remainingMs / perTriangleMs);
            return Mathf.Clamp(adaptiveBudget, minBudget, maxBudget);
        }

        void ProcessDeferredFractureFinalize()
        {
            if (!fractureFinalizeGate.IsPending)
                return;
            FinalizeFractureStep();
        }

        void ProcessDeferredRuntimeApply()
        {
            if (!meshSyncState.HasDeferredRuntimeApply)
                return;
            if (!CanRunMeshApplyWithinFrameBudget())
                return;

            if (!meshSyncState.TryConsumeDeferredRuntimeApply(out bool geometryChanged, out bool forceEvent))
                return;
            ApplyRuntimeTriangles(geometryChanged, forceEvent, true);
        }

        void SyncStressSettings()
        {
            stressService.useStressPropagation = useStressPropagation;
            stressService.stressSourceCount = stressSourceCount;
            stressService.stressMaxHops = stressMaxHops;
            stressService.stressFalloffPerHop = stressFalloffPerHop;
            stressService.stressDelayPerHop = stressDelayPerHop;
            stressService.stressMinDamage = stressMinDamage;
            stressService.stressMaxQueuedHits = stressMaxQueuedHits;
            stressService.stressApplyBudgetPerFrame = Mathf.Max(1, stressApplyBudgetPerFrame);
            stressService.getTriangleDamageMultiplier = GetTriangleExplosionDamageMultiplier;
            stressService.getTriangleStressConductivity = GetTriangleStressConductivity;
            stressService.isTriangleExplosionDestructible = GetTriangleExplosionDestructible;
        }

        void BeginRemovedTriangleBatch()
        {
            topologyBatchTracker.BeginRemovedBatch(context != null && context.cells != null ? context.cells.Length : 0);
        }

        void BeginDamageTouchedBatch()
        {
            if (fractureFinalizeGate.IsPending)
                return;

            topologyBatchTracker.BeginDamageBatch(
                context != null && context.cells != null ? context.cells.Length : 0,
                context != null && context.edges != null ? context.edges.Count : 0);
        }

        bool TryRecordDamageTouchedTriangle(int triangleId)
        {
            return topologyBatchTracker.TryRecordDamageTouchedTriangle(
                triangleId,
                context != null && context.cells != null ? context.cells.Length : 0);
        }

        bool TryRecordDamageBrokenEdge(int edgeId)
        {
            return topologyBatchTracker.TryRecordDamageBrokenEdge(
                edgeId,
                context != null && context.edges != null ? context.edges.Count : 0);
        }

        bool TryRecordRemovedTriangle(int triangleId)
        {
            return topologyBatchTracker.TryRecordRemovedTriangle(
                triangleId,
                context != null && context.cells != null ? context.cells.Length : 0);
        }

        void RecordRemovedTriangle(int triangleId)
        {
            TryRecordRemovedTriangle(triangleId);
        }

        int RecordFractureRemovedTriangles()
        {
            if (fractureSystem == null)
                return 0;

            var removedTriangles = fractureSystem.LastRemovedTriangles;
            if (removedTriangles == null || removedTriangles.Count == 0)
                return 0;

            int addedCount = 0;
            for (int i = 0; i < removedTriangles.Count; i++)
            {
                if (TryRecordRemovedTriangle(removedTriangles[i]))
                    addedCount++;
            }

            return addedCount;
        }

        void PublishRemovedTriangles()
        {
            if (topologyBatchTracker.RemovedTriangleCount > 0)
            {
                bool forceImmediateSupportRemoval = forceImmediateSupportRemovalForNextRemovedBatch;
                forceImmediateSupportRemovalForNextRemovedBatch = false;
                TrianglesRemovedBatch?.Invoke(new TriTrianglesRemovedBatchEvent(
                    this,
                    topologyBatchTracker.RemovedTriangles,
                    forceImmediateSupportRemoval));
                TrianglesRemoved?.Invoke(topologyBatchTracker.RemovedTriangles);
            }
        }

        void ProcessPendingStressHits()
        {
            if (context == null || context.cells == null)
                return;
            if (fractureFinalizeGate.IsPending)
                return;

            BeginDamageTouchedBatch();
            bool anyApplied = stressService.ProcessPending(Time.time, context.cells, ApplyDamageToTriangle);
            if (!anyApplied)
                return;

            FinalizeFractureStep();
        }

        void ProcessDeferredTipCleanup()
        {
            if (!tipCleanupState.IsPending)
                return;
            if (Time.time < tipCleanupState.EarliestAt)
                return;
            if (PendingStressHitCount > 0)
                return;
            if (!CanRunTipCleanupWithinFrameBudget())
                return;
            if (runtimeTriangles == null)
            {
                tipCleanupState.ClearPending();
                return;
            }

            BeginRemovedTriangleBatch();
            float tipStartAt = Time.realtimeSinceStartup;
            int removed = RemoveProtrudingTipsLocalized(
                Mathf.Max(1, deferredTipCleanupIterations),
                tipCleanupState.PendingSeeds);
            ReportFrameBudgetActual((Time.realtimeSinceStartup - tipStartAt) * 1000f);
            tipCleanupState.MarkCompletedNow();
            if (removed > 0)
            {
                fractureSystem?.RepairConnectivityCacheForRemovedTriangles(topologyBatchTracker.RemovedTriangles, 0);
                ApplyRuntimeTriangles(true);
            }
        }

        void FinalizeFractureStep(bool beginRemovedBatch = true)
        {
            if (fractureSystem == null || runtimeTriangles == null)
            {
                fractureFinalizeGate.ClearPending();
                return;
            }

            if (beginRemovedBatch)
                BeginRemovedTriangleBatch();

            if (!topologyBatchTracker.DamageBatchEdgeBroken)
            {
                fractureFinalizeGate.ClearPending();
                BeginDamageTouchedBatch();
                return;
            }

            if (fractureFinalizeGate.ShouldDelayByInterval(fractureFinalizeMinInterval, fractureFinalizeMaxDelay))
            {
                fractureFinalizeGate.MarkPending();
                return;
            }

            float maxDelay = Mathf.Max(0f, fractureFinalizeMaxDelay);
            bool forceFinalizeByMaxDelay = fractureFinalizeGate.HasExceededMaxDelay(maxDelay);
            if (!forceFinalizeByMaxDelay && !CanRunFractureWithinFrameBudget())
            {
                fractureFinalizeGate.MarkPending();
                return;
            }

            fractureFinalizeGate.ClearPending();
            BeginFinalizeTelemetry();
            fractureFinalizeGate.MarkFinalized(fractureFinalizeMinInterval);
            int fractureRemovedCount = 0;
            if (!disableConnectivityCollapseResolve)
            {
                float fractureStartAt = Time.realtimeSinceStartup;
                fractureSystem.ResolveFracture(
                    runtimeTriangles,
                    topologyBatchTracker.DamageTouchedTriangles,
                    topologyBatchTracker.DamageBrokenEdges);
                float fractureElapsedMs = (Time.realtimeSinceStartup - fractureStartAt) * 1000f;
                ReportFrameBudgetActual(fractureElapsedMs);
                fractureRemovedCount = RecordFractureRemovedTriangles();
                RecordFinalizeFractureStage(fractureElapsedMs, fractureRemovedCount);
            }
            bool collapseChunkSpawned = false;
            int tipRemovedStartIndex = topologyBatchTracker.RemovedTriangleCount;
            if (fractureRemovedCount > 0)
            {
                float collapseChunkStartAt = Time.realtimeSinceStartup;
                try
                {
                    collapseChunkSpawned = TrySpawnCollapseChunk(fractureSystem.LastRemovedTriangles, fractureRemovedCount);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[TriDestructionOrchestrator] Collapse chunk spawn skipped due to exception: {ex.Message}", this);
                }
                RecordFinalizeCollapseChunkStage((Time.realtimeSinceStartup - collapseChunkStartAt) * 1000f, collapseChunkSpawned);
            }
            if (collapseChunkSpawned)
                forceImmediateSupportRemovalForNextRemovedBatch = true;
            int directDamageRemovedCount = 0;
            if (disableConnectivityCollapseResolve &&
                topologyBatchTracker.DamageTouchedTriangleCount > 0)
            {
                directDamageRemovedCount = RemoveFullyBrokenDamageTouchedTriangles();
            }
            int splitRemovedCount = 0;
            bool splitChunkSpawned = false;
            if (disableConnectivityCollapseResolve)
            {
                float splitStartAt = Time.realtimeSinceStartup;
                splitRemovedCount = SplitDetachedChunkIntoIndependentBodies(out splitChunkSpawned);
                RecordFinalizeSplitStage((Time.realtimeSinceStartup - splitStartAt) * 1000f, splitRemovedCount, splitChunkSpawned);
            }
            if (splitChunkSpawned)
                forceImmediateSupportRemovalForNextRemovedBatch = true;
            int tipIterations = runtimeTipCleanupIterations;
            if (fractureRemovedCount >= LargeFractureTipCleanupThreshold)
                tipIterations = Mathf.Min(tipIterations, 1);
            int tipRemovedCount = 0;
            bool tipCleanupExecuted = false;
            bool deferTipCleanupForBudget = !CanRunTipCleanupWithinFrameBudget();
            bool canCoalesceTipCleanup =
                tipCleanupMinInterval > 0f &&
                fractureRemovedCount > 0 &&
                fractureRemovedCount <= Mathf.Max(1, tipCleanupCoalesceFractureRemovedThreshold) &&
                tipCleanupState.ShouldCoalesce(tipCleanupMinInterval);
            tipRemovedStartIndex = topologyBatchTracker.RemovedTriangleCount;
            if (disableConnectivityCollapseResolve)
            {
                if (topologyBatchTracker.RemovedTriangleCount > 0)
                {
                    float tipStartAt = Time.realtimeSinceStartup;
                    tipRemovedCount = RemoveProtrudingTipsLocalized(tipIterations, topologyBatchTracker.RemovedTriangles);
                    float tipElapsedMs = (Time.realtimeSinceStartup - tipStartAt) * 1000f;
                    ReportFrameBudgetActual(tipElapsedMs);
                    RecordFinalizeTipCleanupStage(tipElapsedMs, tipRemovedCount);
                    tipCleanupExecuted = true;
                }
            }
            else if (fractureRemovedCount > 0)
            {
                if (deferTipCleanupForBudget || canCoalesceTipCleanup)
                {
                    tipCleanupState.Schedule(
                        fractureSystem.LastRemovedTriangles,
                        DeferredTipCleanupSeedMax,
                        DeferredTipCleanupSeedMax,
                        tipCleanupMinInterval);
                    tipRemovedCount = 0;
                }
                else if (fractureRemovedCount <= LocalizedTipCleanupSeedMax)
                {
                    float tipStartAt = Time.realtimeSinceStartup;
                    tipRemovedCount = RemoveProtrudingTipsLocalized(tipIterations, fractureSystem.LastRemovedTriangles);
                    float tipElapsedMs = (Time.realtimeSinceStartup - tipStartAt) * 1000f;
                    ReportFrameBudgetActual(tipElapsedMs);
                    RecordFinalizeTipCleanupStage(tipElapsedMs, tipRemovedCount);
                    tipCleanupExecuted = true;
                }
                else
                {
                    if (fractureRemovedCount >= Mathf.Max(1, massiveCollapseTipCleanupDeferThreshold))
                    {
                        tipCleanupState.Schedule(
                            fractureSystem.LastRemovedTriangles,
                            DeferredTipCleanupSeedMax,
                            DeferredTipCleanupSeedMax,
                            DeferredTipCleanupQuietDelay);
                        tipRemovedCount = 0;
                    }
                    else
                    {
                        List<int> tipCleanupSeedSampleBuffer = new List<int>(LargeFractureTipCleanupSeedSampleMax);
                        BuildTipCleanupSeedSample(
                            fractureSystem.LastRemovedTriangles,
                            LargeFractureTipCleanupSeedSampleMax,
                            tipCleanupSeedSampleBuffer);
                        if (tipCleanupSeedSampleBuffer.Count > 0)
                        {
                            float tipStartAt = Time.realtimeSinceStartup;
                            tipRemovedCount = RemoveProtrudingTipsLocalized(tipIterations, tipCleanupSeedSampleBuffer);
                            float tipElapsedMs = (Time.realtimeSinceStartup - tipStartAt) * 1000f;
                            ReportFrameBudgetActual(tipElapsedMs);
                            RecordFinalizeTipCleanupStage(tipElapsedMs, tipRemovedCount);
                        }
                        else
                        {
                            float tipStartAt = Time.realtimeSinceStartup;
                            tipRemovedCount = RemoveProtrudingTips(tipIterations);
                            float tipElapsedMs = (Time.realtimeSinceStartup - tipStartAt) * 1000f;
                            ReportFrameBudgetActual(tipElapsedMs);
                            RecordFinalizeTipCleanupStage(tipElapsedMs, tipRemovedCount);
                        }
                        tipCleanupExecuted = true;
                    }
                }
            }
            else if (fractureRemovedCount == 0 &&
                     topologyBatchTracker.DamageTouchedTriangleCount > 0 &&
                     topologyBatchTracker.DamageTouchedTriangleCount <= LocalizedTipCleanupDamageSeedMax)
            {
                if (deferTipCleanupForBudget)
                {
                    tipCleanupState.Schedule(
                        topologyBatchTracker.DamageTouchedTriangles,
                        DeferredTipCleanupSeedMax,
                        DeferredTipCleanupSeedMax,
                        tipCleanupMinInterval);
                    tipRemovedCount = 0;
                }
                else
                {
                    float tipStartAt = Time.realtimeSinceStartup;
                    tipRemovedCount = RemoveProtrudingTipsLocalized(tipIterations, topologyBatchTracker.DamageTouchedTriangles);
                    float tipElapsedMs = (Time.realtimeSinceStartup - tipStartAt) * 1000f;
                    ReportFrameBudgetActual(tipElapsedMs);
                    RecordFinalizeTipCleanupStage(tipElapsedMs, tipRemovedCount);
                    tipCleanupExecuted = true;
                }
            }
            else
            {
                float tipStartAt = Time.realtimeSinceStartup;
                tipRemovedCount = RemoveProtrudingTips(tipIterations);
                float tipElapsedMs = (Time.realtimeSinceStartup - tipStartAt) * 1000f;
                ReportFrameBudgetActual(tipElapsedMs);
                RecordFinalizeTipCleanupStage(tipElapsedMs, tipRemovedCount);
                tipCleanupExecuted = true;
            }

            if (tipCleanupExecuted)
                tipCleanupState.MarkCompletedNow();
            if (tipRemovedCount > 0)
                fractureSystem?.RepairConnectivityCacheForRemovedTriangles(topologyBatchTracker.RemovedTriangles, tipRemovedStartIndex);
            if (splitRemovedCount > 0)
                fractureSystem?.InvalidateConnectivityCache();

            bool geometryChanged = fractureRemovedCount > 0 ||
                                   directDamageRemovedCount > 0 ||
                                   tipRemovedCount > 0 ||
                                   splitRemovedCount > 0;
            RecordFinalizeGeometryResult(geometryChanged);
            ApplyRuntimeTriangles(geometryChanged, false, collapseChunkSpawned || splitChunkSpawned);
            BeginDamageTouchedBatch();
            CompleteFinalizeTelemetry();
        }

        int RemoveProtrudingTipsLocalized(int iterations, IReadOnlyList<int> seeds)
        {
            if (context == null || context.cells == null || context.vertices == null || runtimeTriangles == null)
                return 0;

            int safeIterations = Mathf.Max(0, iterations);
            if (safeIterations <= 0)
                return 0;
            if (seeds == null || seeds.Count == 0)
                return RemoveProtrudingTips(safeIterations);

            float minCenterY = ResolveScaledThreshold(tipCleanupMinCenterY);
            int removedCount = TriTipCleanupService.RemoveProtrudingTipsNearTriangles(
                context.cells,
                context.vertices,
                runtimeTriangles,
                minCenterY,
                safeIterations,
                seeds,
                LocalizedTipCleanupNeighborDepth,
                context.HasIntactEdgeBetween,
                RecordRemovedTriangle);

            if (removedCount > 0)
                context.indices = runtimeTriangles;

            return removedCount;
        }

        static void BuildTipCleanupSeedSample(IReadOnlyList<int> source, int maxCount, List<int> output)
        {
            output.Clear();
            if (source == null || source.Count == 0 || maxCount <= 0)
                return;

            if (source.Count <= maxCount)
            {
                for (int i = 0; i < source.Count; i++)
                    output.Add(source[i]);
                return;
            }

            int stride = Mathf.Max(1, source.Count / maxCount);
            for (int i = 0; i < source.Count && output.Count < maxCount; i += stride)
                output.Add(source[i]);

            int last = source[source.Count - 1];
            if (output.Count < maxCount && (output.Count == 0 || output[output.Count - 1] != last))
                output.Add(last);
        }

        int RemoveProtrudingTips(int iterations = 2)
        {
            if (context == null || context.cells == null || context.vertices == null || runtimeTriangles == null)
                return 0;

            int safeIterations = Mathf.Max(0, iterations);
            if (safeIterations <= 0)
                return 0;

            float minCenterY = ResolveScaledThreshold(tipCleanupMinCenterY);
            int removedCount = TriTipCleanupService.RemoveProtrudingTips(
                context.cells,
                context.vertices,
                runtimeTriangles,
                minCenterY,
                safeIterations,
                context.HasIntactEdgeBetween,
                RecordRemovedTriangle);

            if (removedCount > 0)
                context.indices = runtimeTriangles;

            return removedCount;
        }

        float ResolveScaledThreshold(float authoredWorldValue)
        {
            float authored = Mathf.Max(0f, authoredWorldValue);
            if (!useTerrainRelativeThresholds)
                return authored;

            return TriScaleNormalizationUtil.ScaleByTerrainHeight(
                authored,
                terrainHeightForThresholds,
                useTerrainRelativeThresholds,
                thresholdReferenceHeight);
        }

        int GetTriangleMaterialId(int triId)
        {
            if (context == null || context.cells == null || triId < 0 || triId >= context.cells.Length)
                return 0;

            return context.cells[triId].materialId;
        }

        float GetTriangleExplosionDamageMultiplier(int triId)
        {
            return TriMaterialProfileUtil.GetExplosionDamageMultiplier(tuning, GetTriangleMaterialId(triId));
        }

        float GetTriangleDigDamageMultiplier(int triId)
        {
            return TriMaterialProfileUtil.GetDigDamageMultiplier(tuning, GetTriangleMaterialId(triId));
        }

        float GetTriangleStressConductivity(int triId)
        {
            return TriMaterialProfileUtil.GetStressConductivity(tuning, GetTriangleMaterialId(triId));
        }

        bool GetTriangleExplosionDestructible(int triId)
        {
            return TriMaterialProfileUtil.IsExplosionDestructible(tuning, GetTriangleMaterialId(triId));
        }

        public TriSupportCollider2DSettings BuildSupportColliderSettings()
        {
            TriSupportRuntimeSettings support = presentationSnapshot.Support;
            return new TriSupportCollider2DSettings
            {
                generatePlayerSupportCollider = support.GeneratePlayerSupportCollider,
                supportCompactionEnableFullRebuild = support.SupportCompactionEnableFullRebuild,
                supportCompactionRebuildCooldown = support.SupportCompactionRebuildCooldown,
                supportDirtyProcessBudgetPerRebuild = ResolveSupportDirtyProcessBudgetPerRebuild(),
                isolateSupportLayerForPlayerOnly = support.IsolateSupportLayerForPlayerOnly,
                playerLayerName = support.PlayerLayerName,
                supportLayerName = support.SupportLayerName,
                supportAlsoCollideWithSupport = support.SupportAlsoCollideWithSupport,
                supportAlsoCollideWithProjectile = support.SupportAlsoCollideWithProjectile,
                projectileLayerName = support.ProjectileLayerName,
                supportCompactionCollapsedThreshold = support.SupportCompactionCollapsedThreshold,
                playerLayerFallback = support.PlayerLayerFallback,
                supportLayerFallback = support.SupportLayerFallback,
                projectileLayerFallback = support.ProjectileLayerFallback
            };
        }
    }








}
