using UnityEngine;
using System;
using System.Collections.Generic;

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

    private TriVoxelMeshContext context;
    private TriFractureSystem fractureSystem;
    private Mesh mesh;
    private int[] runtimeTriangles;
    private readonly TriStressPropagationService stressService = new TriStressPropagationService();
    private readonly List<int> removedTrianglesBuffer = new List<int>(256);
    private bool[] removedTriangleFlags;
    private readonly List<int> damageTouchedTrianglesBuffer = new List<int>(128);
    private bool[] damageTouchedTriangleFlags;
    private readonly List<int> damageBrokenEdgesBuffer = new List<int>(128);
    private bool[] damageBrokenEdgeFlags;
    private readonly List<int> tipCleanupSeedSampleBuffer = new List<int>(160);
    private readonly List<int> deferredTipCleanupSeedBuffer = new List<int>(96);
    private bool damageBatchEdgeBroken;
    private bool deferredTipCleanupPending;
    private float deferredTipCleanupEarliestAt;
    private float lastTipCleanupAt = -1000f;
    private bool deferredFractureFinalizePending;
    private float deferredFractureFinalizeRequestedSince = -1f;
    private float nextFractureFinalizeAt;
    private bool meshColliderRebindPending;
    private float nextMeshColliderRebindAt;
    private float meshColliderRebindPendingSince = -1f;
    private bool deferredRuntimeApplyPending;
    private bool deferredRuntimeApplyGeometryChanged;
    private bool deferredRuntimeApplyForceMeshAppliedEvent;
    private bool forceImmediateSupportRemovalForNextRemovedBatch;
    private int currentDigTriangleId = -1;
    private float nextDigReferenceSearchAt;
    private float nextDigTickAt;
    private LineRenderer digPreviewLine;
    private Material digPreviewMaterial;
    private bool digPreviewEnabled = true;
    private readonly TriExplosionPreviewPredictionService explosionPreviewPrediction = new TriExplosionPreviewPredictionService();
    private readonly TriExplosionPreviewOverlayService explosionPreviewOverlay = new TriExplosionPreviewOverlayService();
    private readonly List<int> explosionPreviewTriangles = new List<int>(256);
    private readonly List<int> explosionCandidateTriangles = new List<int>(512);
    private float terrainHeightForThresholds = 1f;
    private bool runtimeInitialized;
    public event Action Initialized;
    public event Action<IReadOnlyList<int>> TrianglesRemoved;
    public event Action RuntimeMeshApplied;

    public int PendingStressHitCount => stressService.PendingHitCount;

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
                    c.anchored = false;
            }
        }
        terrainHeightForThresholds = TriScaleNormalizationUtil.ComputeYRange(context.vertices);
        removedTriangleFlags = context.cells != null ? new bool[context.cells.Length] : null;
        damageTouchedTriangleFlags = context.cells != null ? new bool[context.cells.Length] : null;
        damageBrokenEdgeFlags = context.edges != null ? new bool[context.edges.Count] : null;

        fractureSystem = GetComponent<TriFractureSystem>();
        fractureSystem.ApplyExternalTuning(tuning);

        mesh = context.mesh;
        runtimeTriangles = mesh.triangles;
        digPreviewEnabled = showDigPreview;
        EnsureSupportSubscriber();
        EnsureInkEdgeOutlineSubscriber();
        Initialized?.Invoke();

        BeginRemovedTriangleBatch();
        int startupTipRemovedCount = RemoveProtrudingTips(startupTipCleanupIterations);
        ApplyRuntimeTriangles(startupTipRemovedCount > 0, true, true);
        FlushPendingMeshColliderRebind(true);
        RemoveLegacyDebugHud();
        EnsureDigPreviewLine();
        explosionPreviewOverlay.Prime(transform);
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
        if (!gameplayPresentationConfig)
            return;

        enableLeftClickDig = gameplayPresentationConfig.enableLeftClickDig;
        autoFindDigReferenceByTag = gameplayPresentationConfig.autoFindDigReferenceByTag;
        if (!string.IsNullOrEmpty(gameplayPresentationConfig.digReferenceTag))
            digReferenceTag = gameplayPresentationConfig.digReferenceTag;
        digRange = Mathf.Max(0.01f, gameplayPresentationConfig.digRange);
        digHoldInterval = Mathf.Max(0.01f, gameplayPresentationConfig.digHoldInterval);
        digConeAngle = Mathf.Clamp(gameplayPresentationConfig.digConeAngle, 1f, 180f);
        digUseConeSelection = gameplayPresentationConfig.digUseConeSelection;

        showDigPreview = gameplayPresentationConfig.showDigPreview;
        allowDigPreviewToggle = gameplayPresentationConfig.allowDigPreviewToggle;
        digPreviewToggleKey = gameplayPresentationConfig.digPreviewToggleKey;
        digPreviewColor = gameplayPresentationConfig.digPreviewColor;
        digPreviewLineWidth = Mathf.Max(0.001f, gameplayPresentationConfig.digPreviewLineWidth);
        digPreviewDepthOffset = gameplayPresentationConfig.digPreviewDepthOffset;

        showExplosionPreview = gameplayPresentationConfig.showExplosionPreview;
        explosionPreviewColor = gameplayPresentationConfig.explosionPreviewColor;
        explosionPreviewDepthOffset = gameplayPresentationConfig.explosionPreviewDepthOffset;

        enableCameraShake = gameplayPresentationConfig.enableCameraShake;
        cameraShakeFrequency = Mathf.Max(0f, gameplayPresentationConfig.cameraShakeFrequency);
        digShakeAmplitude = Mathf.Max(0f, gameplayPresentationConfig.digShakeAmplitude);
        digShakeDuration = Mathf.Max(0f, gameplayPresentationConfig.digShakeDuration);
        explosionShakeBaseAmplitude = Mathf.Max(0f, gameplayPresentationConfig.explosionShakeBaseAmplitude);
        explosionShakeDuration = Mathf.Max(0f, gameplayPresentationConfig.explosionShakeDuration);
        explosionShakeRadiusFactor = Mathf.Max(0f, gameplayPresentationConfig.explosionShakeRadiusFactor);
        explosionShakeDamageFactor = Mathf.Max(0f, gameplayPresentationConfig.explosionShakeDamageFactor);
        explosionShakeMaxAmplitude = Mathf.Max(0f, gameplayPresentationConfig.explosionShakeMaxAmplitude);

        generatePlayerSupportCollider = gameplayPresentationConfig.generatePlayerSupportCollider;
        updatePlayerSupportAfterFracture = gameplayPresentationConfig.updatePlayerSupportAfterFracture;
        supportRebuildMinInterval = Mathf.Max(0f, gameplayPresentationConfig.supportRebuildMinInterval);
        supportRebuildMaxDelay = Mathf.Max(0f, gameplayPresentationConfig.supportRebuildMaxDelay);
        supportCompactionEnableFullRebuild = gameplayPresentationConfig.supportCompactionEnableFullRebuild;
        supportCompactionRebuildCooldown = Mathf.Max(0f, gameplayPresentationConfig.supportCompactionRebuildCooldown);
        supportDirtyProcessBudgetPerRebuild = Mathf.Max(1, gameplayPresentationConfig.supportDirtyProcessBudgetPerRebuild);
        supportAdaptiveDirtyBudget = gameplayPresentationConfig.supportAdaptiveDirtyBudget;
        supportDirtyProcessMinBudgetPerRebuild = Mathf.Max(1, gameplayPresentationConfig.supportDirtyProcessMinBudgetPerRebuild);
        supportImmediateCollapseBatchThreshold = Mathf.Max(0, gameplayPresentationConfig.supportImmediateCollapseBatchThreshold);
        isolateSupportLayerForPlayerOnly = gameplayPresentationConfig.isolateSupportLayerForPlayerOnly;
        if (!string.IsNullOrEmpty(gameplayPresentationConfig.playerLayerName))
            playerLayerName = gameplayPresentationConfig.playerLayerName;
        if (!string.IsNullOrEmpty(gameplayPresentationConfig.supportLayerName))
            supportLayerName = gameplayPresentationConfig.supportLayerName;
        supportAlsoCollideWithSupport = gameplayPresentationConfig.supportAlsoCollideWithSupport;
        supportAlsoCollideWithProjectile = gameplayPresentationConfig.supportAlsoCollideWithProjectile;
        if (!string.IsNullOrEmpty(gameplayPresentationConfig.projectileLayerName))
            projectileLayerName = gameplayPresentationConfig.projectileLayerName;
        supportCompactionCollapsedThreshold = Mathf.Max(0, gameplayPresentationConfig.supportCompactionCollapsedThreshold);
        playerLayerFallback = Mathf.Clamp(gameplayPresentationConfig.playerLayerFallback, 0, 31);
        supportLayerFallback = Mathf.Clamp(gameplayPresentationConfig.supportLayerFallback, 0, 31);
        projectileLayerFallback = Mathf.Clamp(gameplayPresentationConfig.projectileLayerFallback, 0, 31);

        updateRuntimeMeshColliderAfterFracture = gameplayPresentationConfig.updateRuntimeMeshColliderAfterFracture;
        meshColliderCoalesceRebind = gameplayPresentationConfig.meshColliderCoalesceRebind;
        meshColliderRebindInterval = Mathf.Max(0f, gameplayPresentationConfig.meshColliderRebindInterval);
        meshColliderRebindMaxDelay = Mathf.Max(0f, gameplayPresentationConfig.meshColliderRebindMaxDelay);
        recalculateMeshBoundsEachApply = gameplayPresentationConfig.recalculateMeshBoundsEachApply;
        meshColliderForceNullBeforeRebind = gameplayPresentationConfig.meshColliderForceNullBeforeRebind;
        enableInkEdgeOutline = gameplayPresentationConfig.enableInkEdgeOutline;
        inkEdgeOutlineWidth = Mathf.Max(0.001f, gameplayPresentationConfig.inkEdgeOutlineWidth);
        inkEdgeOutlineDepthOffset = gameplayPresentationConfig.inkEdgeOutlineDepthOffset;
        inkEdgeOutlineColor = gameplayPresentationConfig.inkEdgeOutlineColor;
        inkEdgeOutlineInnerFeather = Mathf.Clamp(gameplayPresentationConfig.inkEdgeOutlineInnerFeather, 0.05f, 1f);
        inkEdgeOutlineNoiseAmount = Mathf.Clamp01(gameplayPresentationConfig.inkEdgeOutlineNoiseAmount);
        inkEdgeOutlineNoiseFrequency = Mathf.Max(1f, gameplayPresentationConfig.inkEdgeOutlineNoiseFrequency);
        inkEdgeOutlineAlphaClip = Mathf.Max(0f, gameplayPresentationConfig.inkEdgeOutlineAlphaClip);

        massiveCollapseTipCleanupDeferThreshold = Mathf.Max(1, gameplayPresentationConfig.massiveCollapseTipCleanupDeferThreshold);
        deferredTipCleanupIterations = Mathf.Max(1, gameplayPresentationConfig.deferredTipCleanupIterations);
        tipCleanupMinInterval = Mathf.Max(0f, gameplayPresentationConfig.tipCleanupMinInterval);
        tipCleanupCoalesceFractureRemovedThreshold = Mathf.Max(1, gameplayPresentationConfig.tipCleanupCoalesceFractureRemovedThreshold);
        spawnDetachedCollapseChunk = gameplayPresentationConfig.spawnDetachedCollapseChunk;
        collapseChunkMinTriangles = Mathf.Max(1, gameplayPresentationConfig.collapseChunkMinTriangles);
        collapseChunkMinArea = Mathf.Max(0f, gameplayPresentationConfig.collapseChunkMinArea);
        collapseChunkColliderThickness = Mathf.Max(0.001f, gameplayPresentationConfig.collapseChunkColliderThickness);
        collapseChunkMassPerArea = Mathf.Max(0.01f, gameplayPresentationConfig.collapseChunkMassPerArea);
        collapseChunkLifetime = Mathf.Max(0f, gameplayPresentationConfig.collapseChunkLifetime);
        collapseChunkMaxActiveCount = Mathf.Max(1, gameplayPresentationConfig.collapseChunkMaxActiveCount);
        collapseChunkAllowSpinAroundPlaneNormal = gameplayPresentationConfig.collapseChunkAllowSpinAroundPlaneNormal;
        enableFrameBudgetScheduler = gameplayPresentationConfig.enableFrameBudgetScheduler;
        frameBudgetMs = Mathf.Max(0.1f, gameplayPresentationConfig.frameBudgetMs);
        fractureResolveEstimatedMs = Mathf.Max(0f, gameplayPresentationConfig.fractureResolveEstimatedMs);
        meshApplyEstimatedMs = Mathf.Max(0f, gameplayPresentationConfig.meshApplyEstimatedMs);
        meshColliderRebindEstimatedMs = Mathf.Max(0f, gameplayPresentationConfig.meshColliderRebindEstimatedMs);
        fractureFinalizeMinInterval = Mathf.Max(0f, gameplayPresentationConfig.fractureFinalizeMinInterval);
        fractureFinalizeMaxDelay = Mathf.Max(0f, gameplayPresentationConfig.fractureFinalizeMaxDelay);
        tipCleanupEstimatedMs = Mathf.Max(0f, gameplayPresentationConfig.tipCleanupEstimatedMs);
        supportRebuildEstimatedMs = Mathf.Max(0f, gameplayPresentationConfig.supportRebuildEstimatedMs);

    }

    void RemoveLegacyDebugHud()
    {
        var hud = GetComponent<TriDestructionDebugHUD>();
        if (!hud)
            return;

        if (Application.isPlaying)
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

    void Update()
    {
        SyncStressSettings();
        ProcessDeferredFractureFinalize();
        ProcessPendingStressHits();
        ProcessDeferredTipCleanup();
        ProcessDeferredRuntimeApply();
        UpdateCollapseChunkRuntime();

        if (allowDigPreviewToggle && Input.GetKeyDown(digPreviewToggleKey))
            digPreviewEnabled = !digPreviewEnabled;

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
        if (damageTouchedTrianglesBuffer.Count == 0 && damageBrokenEdgesBuffer.Count == 0)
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
            damageBatchEdgeBroken = true;
        return changed;
    }

    void ApplyRuntimeTriangles(bool geometryChanged = true, bool forceRuntimeMeshAppliedEvent = false, bool forceImmediate = false)
    {
        if (geometryChanged && !forceImmediate && !CanRunMeshApplyWithinFrameBudget())
        {
            RecordFinalizeMeshApplyDeferred();
            deferredRuntimeApplyPending = true;
            deferredRuntimeApplyGeometryChanged = deferredRuntimeApplyGeometryChanged || geometryChanged;
            deferredRuntimeApplyForceMeshAppliedEvent = deferredRuntimeApplyForceMeshAppliedEvent || forceRuntimeMeshAppliedEvent;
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
                    if (!meshColliderRebindPending)
                        meshColliderRebindPendingSince = Time.time;
                    meshColliderRebindPending = true;
                    nextMeshColliderRebindAt = Time.time + Mathf.Max(0f, meshColliderRebindInterval);
                }
                else
                {
                    meshColliderRebindPending = true;
                    FlushPendingMeshColliderRebind(true);
                }
            }
            else
            {
                meshColliderRebindPending = false;
                meshColliderRebindPendingSince = -1f;
            }

            context.indices = runtimeTriangles;
            float meshApplyElapsedMs = (Time.realtimeSinceStartup - meshApplyStartAt) * 1000f;
            RecordFinalizeMeshApplyElapsed(meshApplyElapsedMs);
            ReportFrameBudgetActual(meshApplyElapsedMs);
        }

        if (geometryChanged || forceRuntimeMeshAppliedEvent)
        {
            float runtimeMeshAppliedStartAt = Time.realtimeSinceStartup;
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
        if (!meshColliderRebindPending)
            return;

        float maxDelay = Mathf.Max(0f, meshColliderRebindMaxDelay);
        bool maxDelayExceeded = meshColliderRebindPendingSince >= 0f &&
                                (Time.time - meshColliderRebindPendingSince) >= maxDelay;
        if (!forceNow)
        {
            if (Time.time < nextMeshColliderRebindAt && !maxDelayExceeded)
                return;
            if (!maxDelayExceeded && !CanRunMeshColliderRebindWithinFrameBudget())
                return;
        }

        var col = GetComponent<MeshCollider>();
        float rebindStartAt = Time.realtimeSinceStartup;
        TriMeshColliderUtil.RebindSharedMesh(col, mesh, meshColliderForceNullBeforeRebind);
        float rebindElapsedMs = (Time.realtimeSinceStartup - rebindStartAt) * 1000f;
        RecordFinalizeMeshColliderRebindElapsed(rebindElapsedMs);
        ReportFrameBudgetActual(rebindElapsedMs);
        meshColliderRebindPending = false;
        meshColliderRebindPendingSince = -1f;
        nextMeshColliderRebindAt = Time.time + Mathf.Max(0f, meshColliderRebindInterval);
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

    void MarkDeferredFractureFinalizePending()
    {
        if (!deferredFractureFinalizePending)
            deferredFractureFinalizeRequestedSince = Time.time;
        deferredFractureFinalizePending = true;
    }

    void ClearDeferredFractureFinalizePending()
    {
        deferredFractureFinalizePending = false;
        deferredFractureFinalizeRequestedSince = -1f;
    }

    bool ShouldDelayFractureFinalizeByInterval()
    {
        float minInterval = Mathf.Max(0f, fractureFinalizeMinInterval);
        if (minInterval <= 0f)
            return false;

        float maxDelay = Mathf.Max(0f, fractureFinalizeMaxDelay);
        bool maxDelayExceeded = deferredFractureFinalizeRequestedSince >= 0f &&
                                (Time.time - deferredFractureFinalizeRequestedSince) >= maxDelay;
        return Time.time < nextFractureFinalizeAt && !maxDelayExceeded;
    }

    void ProcessDeferredFractureFinalize()
    {
        if (!deferredFractureFinalizePending)
            return;
        FinalizeFractureStep();
    }

    void ProcessDeferredRuntimeApply()
    {
        if (!deferredRuntimeApplyPending)
            return;
        if (!CanRunMeshApplyWithinFrameBudget())
            return;

        bool geometryChanged = deferredRuntimeApplyGeometryChanged;
        bool forceEvent = deferredRuntimeApplyForceMeshAppliedEvent;
        deferredRuntimeApplyPending = false;
        deferredRuntimeApplyGeometryChanged = false;
        deferredRuntimeApplyForceMeshAppliedEvent = false;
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
        if (removedTriangleFlags != null)
        {
            for (int i = 0; i < removedTrianglesBuffer.Count; i++)
            {
                int triId = removedTrianglesBuffer[i];
                if (triId >= 0 && triId < removedTriangleFlags.Length)
                    removedTriangleFlags[triId] = false;
            }
        }
        removedTrianglesBuffer.Clear();
    }

    void BeginDamageTouchedBatch()
    {
        if (deferredFractureFinalizePending)
            return;

        if (damageTouchedTriangleFlags != null)
        {
            for (int i = 0; i < damageTouchedTrianglesBuffer.Count; i++)
            {
                int triId = damageTouchedTrianglesBuffer[i];
                if (triId >= 0 && triId < damageTouchedTriangleFlags.Length)
                    damageTouchedTriangleFlags[triId] = false;
            }
        }

        if (damageBrokenEdgeFlags != null)
        {
            for (int i = 0; i < damageBrokenEdgesBuffer.Count; i++)
            {
                int edgeId = damageBrokenEdgesBuffer[i];
                if (edgeId >= 0 && edgeId < damageBrokenEdgeFlags.Length)
                    damageBrokenEdgeFlags[edgeId] = false;
            }
        }

        damageTouchedTrianglesBuffer.Clear();
        damageBrokenEdgesBuffer.Clear();
        damageBatchEdgeBroken = false;
    }

    bool TryRecordDamageTouchedTriangle(int triangleId)
    {
        if (triangleId < 0)
            return false;

        if (damageTouchedTriangleFlags == null || (context != null && context.cells != null && damageTouchedTriangleFlags.Length != context.cells.Length))
            damageTouchedTriangleFlags = context != null && context.cells != null ? new bool[context.cells.Length] : null;

        if (damageTouchedTriangleFlags == null || triangleId >= damageTouchedTriangleFlags.Length)
            return false;

        if (damageTouchedTriangleFlags[triangleId])
            return false;

        damageTouchedTriangleFlags[triangleId] = true;
        damageTouchedTrianglesBuffer.Add(triangleId);
        return true;
    }

    bool TryRecordDamageBrokenEdge(int edgeId)
    {
        if (edgeId < 0)
            return false;

        if (damageBrokenEdgeFlags == null || (context != null && context.edges != null && damageBrokenEdgeFlags.Length != context.edges.Count))
            damageBrokenEdgeFlags = context != null && context.edges != null ? new bool[context.edges.Count] : null;

        if (damageBrokenEdgeFlags == null || edgeId >= damageBrokenEdgeFlags.Length)
            return false;

        if (damageBrokenEdgeFlags[edgeId])
            return false;

        damageBrokenEdgeFlags[edgeId] = true;
        damageBrokenEdgesBuffer.Add(edgeId);
        return true;
    }

    bool TryRecordRemovedTriangle(int triangleId)
    {
        if (triangleId < 0)
            return false;

        if (removedTriangleFlags == null || (context != null && context.cells != null && removedTriangleFlags.Length != context.cells.Length))
            removedTriangleFlags = context != null && context.cells != null ? new bool[context.cells.Length] : null;

        if (removedTriangleFlags == null || triangleId >= removedTriangleFlags.Length)
            return false;

        if (removedTriangleFlags[triangleId])
            return false;

        removedTriangleFlags[triangleId] = true;
        removedTrianglesBuffer.Add(triangleId);
        return true;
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
        if (removedTrianglesBuffer.Count > 0)
            TrianglesRemoved?.Invoke(removedTrianglesBuffer);
    }

    void ProcessPendingStressHits()
    {
        if (context == null || context.cells == null)
            return;
        if (deferredFractureFinalizePending)
            return;

        BeginDamageTouchedBatch();
        bool anyApplied = stressService.ProcessPending(Time.time, context.cells, ApplyDamageToTriangle);
        if (!anyApplied)
            return;

        FinalizeFractureStep();
    }

    void ProcessDeferredTipCleanup()
    {
        if (!deferredTipCleanupPending)
            return;
        if (Time.time < deferredTipCleanupEarliestAt)
            return;
        if (PendingStressHitCount > 0)
            return;
        if (!CanRunTipCleanupWithinFrameBudget())
            return;
        if (runtimeTriangles == null)
        {
            deferredTipCleanupPending = false;
            deferredTipCleanupEarliestAt = 0f;
            deferredTipCleanupSeedBuffer.Clear();
            return;
        }

        BeginRemovedTriangleBatch();
        float tipStartAt = Time.realtimeSinceStartup;
        int removed = RemoveProtrudingTipsLocalized(
            Mathf.Max(1, deferredTipCleanupIterations),
            deferredTipCleanupSeedBuffer);
        ReportFrameBudgetActual((Time.realtimeSinceStartup - tipStartAt) * 1000f);
        lastTipCleanupAt = Time.time;
        deferredTipCleanupPending = false;
        deferredTipCleanupEarliestAt = 0f;
        deferredTipCleanupSeedBuffer.Clear();
        if (removed > 0)
        {
            fractureSystem?.RepairConnectivityCacheForRemovedTriangles(removedTrianglesBuffer, 0);
            ApplyRuntimeTriangles(true);
        }
    }

    void FinalizeFractureStep(bool beginRemovedBatch = true)
    {
        if (fractureSystem == null || runtimeTriangles == null)
        {
            ClearDeferredFractureFinalizePending();
            return;
        }

        if (beginRemovedBatch)
            BeginRemovedTriangleBatch();

        if (!damageBatchEdgeBroken)
        {
            ClearDeferredFractureFinalizePending();
            BeginDamageTouchedBatch();
            return;
        }

        if (ShouldDelayFractureFinalizeByInterval())
        {
            MarkDeferredFractureFinalizePending();
            return;
        }

        float maxDelay = Mathf.Max(0f, fractureFinalizeMaxDelay);
        bool forceFinalizeByMaxDelay = deferredFractureFinalizeRequestedSince >= 0f &&
                                       (Time.time - deferredFractureFinalizeRequestedSince) >= maxDelay;
        if (!forceFinalizeByMaxDelay && !CanRunFractureWithinFrameBudget())
        {
            MarkDeferredFractureFinalizePending();
            return;
        }

        ClearDeferredFractureFinalizePending();
        BeginFinalizeTelemetry();
        nextFractureFinalizeAt = Time.time + Mathf.Max(0f, fractureFinalizeMinInterval);
        int fractureRemovedCount = 0;
        if (!disableConnectivityCollapseResolve)
        {
            float fractureStartAt = Time.realtimeSinceStartup;
            fractureSystem.ResolveFracture(runtimeTriangles, damageTouchedTrianglesBuffer, damageBrokenEdgesBuffer);
            float fractureElapsedMs = (Time.realtimeSinceStartup - fractureStartAt) * 1000f;
            ReportFrameBudgetActual(fractureElapsedMs);
            fractureRemovedCount = RecordFractureRemovedTriangles();
            RecordFinalizeFractureStage(fractureElapsedMs, fractureRemovedCount);
        }
        bool collapseChunkSpawned = false;
        int tipRemovedStartIndex = removedTrianglesBuffer.Count;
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
            (Time.time - lastTipCleanupAt) < tipCleanupMinInterval;
        tipRemovedStartIndex = removedTrianglesBuffer.Count;
        if (fractureRemovedCount > 0)
        {
            if (deferTipCleanupForBudget || canCoalesceTipCleanup)
            {
                ScheduleDeferredTipCleanup(
                    fractureSystem.LastRemovedTriangles,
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
                    ScheduleDeferredTipCleanup(
                        fractureSystem.LastRemovedTriangles,
                        DeferredTipCleanupSeedMax,
                        DeferredTipCleanupQuietDelay);
                    tipRemovedCount = 0;
                }
                else
                {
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
                 damageTouchedTrianglesBuffer.Count > 0 &&
                 damageTouchedTrianglesBuffer.Count <= LocalizedTipCleanupDamageSeedMax)
        {
            if (deferTipCleanupForBudget)
            {
                ScheduleDeferredTipCleanup(
                    damageTouchedTrianglesBuffer,
                    DeferredTipCleanupSeedMax,
                    tipCleanupMinInterval);
                tipRemovedCount = 0;
            }
            else
            {
                float tipStartAt = Time.realtimeSinceStartup;
                tipRemovedCount = RemoveProtrudingTipsLocalized(tipIterations, damageTouchedTrianglesBuffer);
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
            lastTipCleanupAt = Time.time;
        if (tipRemovedCount > 0)
            fractureSystem?.RepairConnectivityCacheForRemovedTriangles(removedTrianglesBuffer, tipRemovedStartIndex);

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
        if (splitRemovedCount > 0)
            fractureSystem?.InvalidateConnectivityCache();

        bool geometryChanged = fractureRemovedCount > 0 || tipRemovedCount > 0 || splitRemovedCount > 0;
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

    void ScheduleDeferredTipCleanup(IReadOnlyList<int> seeds, int seedSampleMax, float delaySeconds)
    {
        if (seeds == null || seeds.Count == 0)
            return;

        BuildTipCleanupSeedSample(
            seeds,
            Mathf.Max(1, seedSampleMax),
            tipCleanupSeedSampleBuffer);
        if (tipCleanupSeedSampleBuffer.Count == 0)
            return;

        int capacityLeft = DeferredTipCleanupSeedMax - deferredTipCleanupSeedBuffer.Count;
        if (capacityLeft > 0)
        {
            int copyCount = Mathf.Min(capacityLeft, tipCleanupSeedSampleBuffer.Count);
            for (int i = 0; i < copyCount; i++)
                deferredTipCleanupSeedBuffer.Add(tipCleanupSeedSampleBuffer[i]);
        }

        deferredTipCleanupPending = deferredTipCleanupSeedBuffer.Count > 0;
        if (deferredTipCleanupPending)
            deferredTipCleanupEarliestAt = Mathf.Max(
                deferredTipCleanupEarliestAt,
                Time.time + Mathf.Max(0f, delaySeconds));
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
        return new TriSupportCollider2DSettings
        {
            generatePlayerSupportCollider = generatePlayerSupportCollider,
            supportCompactionEnableFullRebuild = supportCompactionEnableFullRebuild,
            supportCompactionRebuildCooldown = supportCompactionRebuildCooldown,
            supportDirtyProcessBudgetPerRebuild = ResolveSupportDirtyProcessBudgetPerRebuild(),
            isolateSupportLayerForPlayerOnly = isolateSupportLayerForPlayerOnly,
            playerLayerName = playerLayerName,
            supportLayerName = supportLayerName,
            supportAlsoCollideWithSupport = supportAlsoCollideWithSupport,
            supportAlsoCollideWithProjectile = supportAlsoCollideWithProjectile,
            projectileLayerName = projectileLayerName,
            supportCompactionCollapsedThreshold = supportCompactionCollapsedThreshold,
            playerLayerFallback = playerLayerFallback,
            supportLayerFallback = supportLayerFallback,
            projectileLayerFallback = projectileLayerFallback
        };
    }
}








