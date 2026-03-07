using UnityEngine;

namespace TriVoxel.Runtime.Application.Config
{
    public readonly struct TriDigInteractionSettings
    {
        public TriDigInteractionSettings(bool enableLeftClickDig, bool autoFindDigReferenceByTag, string digReferenceTag, float digRange, float digHoldInterval, float digConeAngle, bool digUseConeSelection)
        {
            EnableLeftClickDig = enableLeftClickDig;
            AutoFindDigReferenceByTag = autoFindDigReferenceByTag;
            DigReferenceTag = string.IsNullOrEmpty(digReferenceTag) ? "Player" : digReferenceTag;
            DigRange = Mathf.Max(0.01f, digRange);
            DigHoldInterval = Mathf.Max(0.01f, digHoldInterval);
            DigConeAngle = Mathf.Clamp(digConeAngle, 1f, 180f);
            DigUseConeSelection = digUseConeSelection;
        }

        public bool EnableLeftClickDig { get; }
        public bool AutoFindDigReferenceByTag { get; }
        public string DigReferenceTag { get; }
        public float DigRange { get; }
        public float DigHoldInterval { get; }
        public float DigConeAngle { get; }
        public bool DigUseConeSelection { get; }
    }

    public readonly struct TriDigPreviewSettings
    {
        public TriDigPreviewSettings(bool showDigPreview, bool allowDigPreviewToggle, KeyCode digPreviewToggleKey, Color digPreviewColor, float digPreviewLineWidth, float digPreviewDepthOffset)
        {
            ShowDigPreview = showDigPreview;
            AllowDigPreviewToggle = allowDigPreviewToggle;
            DigPreviewToggleKey = digPreviewToggleKey;
            DigPreviewColor = digPreviewColor;
            DigPreviewLineWidth = Mathf.Max(0.001f, digPreviewLineWidth);
            DigPreviewDepthOffset = digPreviewDepthOffset;
        }

        public bool ShowDigPreview { get; }
        public bool AllowDigPreviewToggle { get; }
        public KeyCode DigPreviewToggleKey { get; }
        public Color DigPreviewColor { get; }
        public float DigPreviewLineWidth { get; }
        public float DigPreviewDepthOffset { get; }
    }

    public readonly struct TriExplosionPreviewSettings
    {
        public TriExplosionPreviewSettings(bool showExplosionPreview, Color explosionPreviewColor, float explosionPreviewDepthOffset)
        {
            ShowExplosionPreview = showExplosionPreview;
            ExplosionPreviewColor = explosionPreviewColor;
            ExplosionPreviewDepthOffset = explosionPreviewDepthOffset;
        }

        public bool ShowExplosionPreview { get; }
        public Color ExplosionPreviewColor { get; }
        public float ExplosionPreviewDepthOffset { get; }
    }

    public readonly struct TriCameraShakeSettings
    {
        public TriCameraShakeSettings(bool enableCameraShake, float cameraShakeFrequency, float digShakeAmplitude, float digShakeDuration, float explosionShakeBaseAmplitude, float explosionShakeDuration, float explosionShakeRadiusFactor, float explosionShakeDamageFactor, float explosionShakeMaxAmplitude)
        {
            EnableCameraShake = enableCameraShake;
            CameraShakeFrequency = Mathf.Max(0f, cameraShakeFrequency);
            DigShakeAmplitude = Mathf.Max(0f, digShakeAmplitude);
            DigShakeDuration = Mathf.Max(0f, digShakeDuration);
            ExplosionShakeBaseAmplitude = Mathf.Max(0f, explosionShakeBaseAmplitude);
            ExplosionShakeDuration = Mathf.Max(0f, explosionShakeDuration);
            ExplosionShakeRadiusFactor = Mathf.Max(0f, explosionShakeRadiusFactor);
            ExplosionShakeDamageFactor = Mathf.Max(0f, explosionShakeDamageFactor);
            ExplosionShakeMaxAmplitude = Mathf.Max(0f, explosionShakeMaxAmplitude);
        }

        public bool EnableCameraShake { get; }
        public float CameraShakeFrequency { get; }
        public float DigShakeAmplitude { get; }
        public float DigShakeDuration { get; }
        public float ExplosionShakeBaseAmplitude { get; }
        public float ExplosionShakeDuration { get; }
        public float ExplosionShakeRadiusFactor { get; }
        public float ExplosionShakeDamageFactor { get; }
        public float ExplosionShakeMaxAmplitude { get; }
    }

    public readonly struct TriSupportRuntimeSettings
    {
        public TriSupportRuntimeSettings(
            bool generatePlayerSupportCollider,
            bool updatePlayerSupportAfterFracture,
            float supportRebuildMinInterval,
            float supportRebuildMaxDelay,
            bool supportCompactionEnableFullRebuild,
            float supportCompactionRebuildCooldown,
            int supportDirtyProcessBudgetPerRebuild,
            bool supportAdaptiveDirtyBudget,
            int supportDirtyProcessMinBudgetPerRebuild,
            int supportImmediateCollapseBatchThreshold,
            bool isolateSupportLayerForPlayerOnly,
            string playerLayerName,
            string supportLayerName,
            bool supportAlsoCollideWithSupport,
            bool supportAlsoCollideWithProjectile,
            string projectileLayerName,
            int supportCompactionCollapsedThreshold,
            int playerLayerFallback,
            int supportLayerFallback,
            int projectileLayerFallback)
        {
            GeneratePlayerSupportCollider = generatePlayerSupportCollider;
            UpdatePlayerSupportAfterFracture = updatePlayerSupportAfterFracture;
            SupportRebuildMinInterval = Mathf.Max(0f, supportRebuildMinInterval);
            SupportRebuildMaxDelay = Mathf.Max(0f, supportRebuildMaxDelay);
            SupportCompactionEnableFullRebuild = supportCompactionEnableFullRebuild;
            SupportCompactionRebuildCooldown = Mathf.Max(0f, supportCompactionRebuildCooldown);
            SupportDirtyProcessBudgetPerRebuild = Mathf.Max(1, supportDirtyProcessBudgetPerRebuild);
            SupportAdaptiveDirtyBudget = supportAdaptiveDirtyBudget;
            SupportDirtyProcessMinBudgetPerRebuild = Mathf.Max(1, supportDirtyProcessMinBudgetPerRebuild);
            SupportImmediateCollapseBatchThreshold = Mathf.Max(0, supportImmediateCollapseBatchThreshold);
            IsolateSupportLayerForPlayerOnly = isolateSupportLayerForPlayerOnly;
            PlayerLayerName = string.IsNullOrEmpty(playerLayerName) ? "Player" : playerLayerName;
            SupportLayerName = string.IsNullOrEmpty(supportLayerName) ? "PlayerSupport" : supportLayerName;
            SupportAlsoCollideWithSupport = supportAlsoCollideWithSupport;
            SupportAlsoCollideWithProjectile = supportAlsoCollideWithProjectile;
            ProjectileLayerName = string.IsNullOrEmpty(projectileLayerName) ? "Projectile" : projectileLayerName;
            SupportCompactionCollapsedThreshold = Mathf.Max(0, supportCompactionCollapsedThreshold);
            PlayerLayerFallback = Mathf.Clamp(playerLayerFallback, 0, 31);
            SupportLayerFallback = Mathf.Clamp(supportLayerFallback, 0, 31);
            ProjectileLayerFallback = Mathf.Clamp(projectileLayerFallback, 0, 31);
        }

        public bool GeneratePlayerSupportCollider { get; }
        public bool UpdatePlayerSupportAfterFracture { get; }
        public float SupportRebuildMinInterval { get; }
        public float SupportRebuildMaxDelay { get; }
        public bool SupportCompactionEnableFullRebuild { get; }
        public float SupportCompactionRebuildCooldown { get; }
        public int SupportDirtyProcessBudgetPerRebuild { get; }
        public bool SupportAdaptiveDirtyBudget { get; }
        public int SupportDirtyProcessMinBudgetPerRebuild { get; }
        public int SupportImmediateCollapseBatchThreshold { get; }
        public bool IsolateSupportLayerForPlayerOnly { get; }
        public string PlayerLayerName { get; }
        public string SupportLayerName { get; }
        public bool SupportAlsoCollideWithSupport { get; }
        public bool SupportAlsoCollideWithProjectile { get; }
        public string ProjectileLayerName { get; }
        public int SupportCompactionCollapsedThreshold { get; }
        public int PlayerLayerFallback { get; }
        public int SupportLayerFallback { get; }
        public int ProjectileLayerFallback { get; }
    }

    public readonly struct TriMeshSyncSettings
    {
        public TriMeshSyncSettings(bool updateRuntimeMeshColliderAfterFracture, bool meshColliderCoalesceRebind, float meshColliderRebindInterval, float meshColliderRebindMaxDelay, bool recalculateMeshBoundsEachApply, bool meshColliderForceNullBeforeRebind)
        {
            UpdateRuntimeMeshColliderAfterFracture = updateRuntimeMeshColliderAfterFracture;
            MeshColliderCoalesceRebind = meshColliderCoalesceRebind;
            MeshColliderRebindInterval = Mathf.Max(0f, meshColliderRebindInterval);
            MeshColliderRebindMaxDelay = Mathf.Max(0f, meshColliderRebindMaxDelay);
            RecalculateMeshBoundsEachApply = recalculateMeshBoundsEachApply;
            MeshColliderForceNullBeforeRebind = meshColliderForceNullBeforeRebind;
        }

        public bool UpdateRuntimeMeshColliderAfterFracture { get; }
        public bool MeshColliderCoalesceRebind { get; }
        public float MeshColliderRebindInterval { get; }
        public float MeshColliderRebindMaxDelay { get; }
        public bool RecalculateMeshBoundsEachApply { get; }
        public bool MeshColliderForceNullBeforeRebind { get; }
    }

    public readonly struct TriOutlineSettings
    {
        public TriOutlineSettings(bool enableInkEdgeOutline, float inkEdgeOutlineWidth, float inkEdgeOutlineDepthOffset, Color inkEdgeOutlineColor, float inkEdgeOutlineInnerFeather, float inkEdgeOutlineNoiseAmount, float inkEdgeOutlineNoiseFrequency, float inkEdgeOutlineAlphaClip)
        {
            EnableInkEdgeOutline = enableInkEdgeOutline;
            InkEdgeOutlineWidth = Mathf.Max(0.001f, inkEdgeOutlineWidth);
            InkEdgeOutlineDepthOffset = inkEdgeOutlineDepthOffset;
            InkEdgeOutlineColor = inkEdgeOutlineColor;
            InkEdgeOutlineInnerFeather = Mathf.Clamp(inkEdgeOutlineInnerFeather, 0.05f, 1f);
            InkEdgeOutlineNoiseAmount = Mathf.Clamp01(inkEdgeOutlineNoiseAmount);
            InkEdgeOutlineNoiseFrequency = Mathf.Max(1f, inkEdgeOutlineNoiseFrequency);
            InkEdgeOutlineAlphaClip = Mathf.Max(0f, inkEdgeOutlineAlphaClip);
        }

        public bool EnableInkEdgeOutline { get; }
        public float InkEdgeOutlineWidth { get; }
        public float InkEdgeOutlineDepthOffset { get; }
        public Color InkEdgeOutlineColor { get; }
        public float InkEdgeOutlineInnerFeather { get; }
        public float InkEdgeOutlineNoiseAmount { get; }
        public float InkEdgeOutlineNoiseFrequency { get; }
        public float InkEdgeOutlineAlphaClip { get; }
    }

    public readonly struct TriCollapseSettings
    {
        public TriCollapseSettings(int massiveCollapseTipCleanupDeferThreshold, int deferredTipCleanupIterations, float tipCleanupMinInterval, int tipCleanupCoalesceFractureRemovedThreshold, bool spawnDetachedCollapseChunk, int collapseChunkMinTriangles, float collapseChunkMinArea, float collapseChunkColliderThickness, float collapseChunkMassPerArea, float collapseChunkLifetime, int collapseChunkMaxActiveCount, bool collapseChunkAllowSpinAroundPlaneNormal)
        {
            MassiveCollapseTipCleanupDeferThreshold = Mathf.Max(1, massiveCollapseTipCleanupDeferThreshold);
            DeferredTipCleanupIterations = Mathf.Max(1, deferredTipCleanupIterations);
            TipCleanupMinInterval = Mathf.Max(0f, tipCleanupMinInterval);
            TipCleanupCoalesceFractureRemovedThreshold = Mathf.Max(1, tipCleanupCoalesceFractureRemovedThreshold);
            SpawnDetachedCollapseChunk = spawnDetachedCollapseChunk;
            CollapseChunkMinTriangles = Mathf.Max(1, collapseChunkMinTriangles);
            CollapseChunkMinArea = Mathf.Max(0f, collapseChunkMinArea);
            CollapseChunkColliderThickness = Mathf.Max(0.001f, collapseChunkColliderThickness);
            CollapseChunkMassPerArea = Mathf.Max(0.01f, collapseChunkMassPerArea);
            CollapseChunkLifetime = Mathf.Max(0f, collapseChunkLifetime);
            CollapseChunkMaxActiveCount = Mathf.Max(1, collapseChunkMaxActiveCount);
            CollapseChunkAllowSpinAroundPlaneNormal = collapseChunkAllowSpinAroundPlaneNormal;
        }

        public int MassiveCollapseTipCleanupDeferThreshold { get; }
        public int DeferredTipCleanupIterations { get; }
        public float TipCleanupMinInterval { get; }
        public int TipCleanupCoalesceFractureRemovedThreshold { get; }
        public bool SpawnDetachedCollapseChunk { get; }
        public int CollapseChunkMinTriangles { get; }
        public float CollapseChunkMinArea { get; }
        public float CollapseChunkColliderThickness { get; }
        public float CollapseChunkMassPerArea { get; }
        public float CollapseChunkLifetime { get; }
        public int CollapseChunkMaxActiveCount { get; }
        public bool CollapseChunkAllowSpinAroundPlaneNormal { get; }
    }

    public readonly struct TriFrameBudgetSettings
    {
        public TriFrameBudgetSettings(bool enableFrameBudgetScheduler, float frameBudgetMs, float fractureResolveEstimatedMs, float meshApplyEstimatedMs, float meshColliderRebindEstimatedMs, float fractureFinalizeMinInterval, float fractureFinalizeMaxDelay, float tipCleanupEstimatedMs, float supportRebuildEstimatedMs)
        {
            EnableFrameBudgetScheduler = enableFrameBudgetScheduler;
            FrameBudgetMs = Mathf.Max(0.1f, frameBudgetMs);
            FractureResolveEstimatedMs = Mathf.Max(0f, fractureResolveEstimatedMs);
            MeshApplyEstimatedMs = Mathf.Max(0f, meshApplyEstimatedMs);
            MeshColliderRebindEstimatedMs = Mathf.Max(0f, meshColliderRebindEstimatedMs);
            FractureFinalizeMinInterval = Mathf.Max(0f, fractureFinalizeMinInterval);
            FractureFinalizeMaxDelay = Mathf.Max(0f, fractureFinalizeMaxDelay);
            TipCleanupEstimatedMs = Mathf.Max(0f, tipCleanupEstimatedMs);
            SupportRebuildEstimatedMs = Mathf.Max(0f, supportRebuildEstimatedMs);
        }

        public bool EnableFrameBudgetScheduler { get; }
        public float FrameBudgetMs { get; }
        public float FractureResolveEstimatedMs { get; }
        public float MeshApplyEstimatedMs { get; }
        public float MeshColliderRebindEstimatedMs { get; }
        public float FractureFinalizeMinInterval { get; }
        public float FractureFinalizeMaxDelay { get; }
        public float TipCleanupEstimatedMs { get; }
        public float SupportRebuildEstimatedMs { get; }
    }

    public readonly struct TriGameplayPresentationSnapshot
    {
        public TriGameplayPresentationSnapshot(
            TriDigInteractionSettings digInteraction,
            TriDigPreviewSettings digPreview,
            TriExplosionPreviewSettings explosionPreview,
            TriCameraShakeSettings cameraShake,
            TriSupportRuntimeSettings support,
            TriMeshSyncSettings meshSync,
            TriOutlineSettings outline,
            TriCollapseSettings collapse,
            TriFrameBudgetSettings frameBudget)
        {
            DigInteraction = digInteraction;
            DigPreview = digPreview;
            ExplosionPreview = explosionPreview;
            CameraShake = cameraShake;
            Support = support;
            MeshSync = meshSync;
            Outline = outline;
            Collapse = collapse;
            FrameBudget = frameBudget;
        }

        public TriDigInteractionSettings DigInteraction { get; }
        public TriDigPreviewSettings DigPreview { get; }
        public TriExplosionPreviewSettings ExplosionPreview { get; }
        public TriCameraShakeSettings CameraShake { get; }
        public TriSupportRuntimeSettings Support { get; }
        public TriMeshSyncSettings MeshSync { get; }
        public TriOutlineSettings Outline { get; }
        public TriCollapseSettings Collapse { get; }
        public TriFrameBudgetSettings FrameBudget { get; }

        public static TriGameplayPresentationSnapshot From(TriGameplayPresentationConfig config)
        {
            return new TriGameplayPresentationSnapshot(
                new TriDigInteractionSettings(
                    config ? config.enableLeftClickDig : true,
                    config ? config.autoFindDigReferenceByTag : true,
                    config ? config.digReferenceTag : "Player",
                    config ? config.digRange : 2.5f,
                    config ? config.digHoldInterval : 0.08f,
                    config ? config.digConeAngle : 90f,
                    config ? config.digUseConeSelection : true),
                new TriDigPreviewSettings(
                    config ? config.showDigPreview : true,
                    config ? config.allowDigPreviewToggle : true,
                    config ? config.digPreviewToggleKey : KeyCode.G,
                    config ? config.digPreviewColor : new Color(1f, 0.9f, 0.2f, 1f),
                    config ? config.digPreviewLineWidth : 0.06f,
                    config ? config.digPreviewDepthOffset : -0.015f),
                new TriExplosionPreviewSettings(
                    config ? config.showExplosionPreview : true,
                    config ? config.explosionPreviewColor : new Color(1f, 0.35f, 0.2f, 0.32f),
                    config ? config.explosionPreviewDepthOffset : -0.01f),
                new TriCameraShakeSettings(
                    config ? config.enableCameraShake : true,
                    config ? config.cameraShakeFrequency : 30f,
                    config ? config.digShakeAmplitude : 0.04f,
                    config ? config.digShakeDuration : 0.08f,
                    config ? config.explosionShakeBaseAmplitude : 0.11f,
                    config ? config.explosionShakeDuration : 0.2f,
                    config ? config.explosionShakeRadiusFactor : 0.02f,
                    config ? config.explosionShakeDamageFactor : 0.025f,
                    config ? config.explosionShakeMaxAmplitude : 0.35f),
                new TriSupportRuntimeSettings(
                    config ? config.generatePlayerSupportCollider : true,
                    config ? config.updatePlayerSupportAfterFracture : true,
                    config ? config.supportRebuildMinInterval : 0.05f,
                    config ? config.supportRebuildMaxDelay : 0.2f,
                    config ? config.supportCompactionEnableFullRebuild : true,
                    config ? config.supportCompactionRebuildCooldown : 1.2f,
                    config ? config.supportDirtyProcessBudgetPerRebuild : 192,
                    config ? config.supportAdaptiveDirtyBudget : true,
                    config ? config.supportDirtyProcessMinBudgetPerRebuild : 24,
                    config ? config.supportImmediateCollapseBatchThreshold : 10,
                    config ? config.isolateSupportLayerForPlayerOnly : true,
                    config ? config.playerLayerName : "Player",
                    config ? config.supportLayerName : "PlayerSupport",
                    config ? config.supportAlsoCollideWithSupport : true,
                    config ? config.supportAlsoCollideWithProjectile : true,
                    config ? config.projectileLayerName : "Projectile",
                    config ? config.supportCompactionCollapsedThreshold : 256,
                    config ? config.playerLayerFallback : 8,
                    config ? config.supportLayerFallback : 9,
                    config ? config.projectileLayerFallback : 10),
                new TriMeshSyncSettings(
                    config ? config.updateRuntimeMeshColliderAfterFracture : true,
                    config ? config.meshColliderCoalesceRebind : true,
                    config ? config.meshColliderRebindInterval : 0.05f,
                    config ? config.meshColliderRebindMaxDelay : 0.2f,
                    config ? config.recalculateMeshBoundsEachApply : false,
                    config ? config.meshColliderForceNullBeforeRebind : false),
                new TriOutlineSettings(
                    config ? config.enableInkEdgeOutline : true,
                    config ? config.inkEdgeOutlineWidth : 0.06f,
                    config ? config.inkEdgeOutlineDepthOffset : -0.002f,
                    config ? config.inkEdgeOutlineColor : new Color(0.09f, 0.09f, 0.09f, 0.95f),
                    config ? config.inkEdgeOutlineInnerFeather : 0.45f,
                    config ? config.inkEdgeOutlineNoiseAmount : 0f,
                    config ? config.inkEdgeOutlineNoiseFrequency : 12f,
                    config ? config.inkEdgeOutlineAlphaClip : 0.12f),
                new TriCollapseSettings(
                    config ? config.massiveCollapseTipCleanupDeferThreshold : 512,
                    config ? config.deferredTipCleanupIterations : 1,
                    config ? config.tipCleanupMinInterval : 0.06f,
                    config ? config.tipCleanupCoalesceFractureRemovedThreshold : 24,
                    config ? config.spawnDetachedCollapseChunk : true,
                    config ? config.collapseChunkMinTriangles : 96,
                    config ? config.collapseChunkMinArea : 0.25f,
                    config ? config.collapseChunkColliderThickness : 0.12f,
                    config ? config.collapseChunkMassPerArea : 1.2f,
                    config ? config.collapseChunkLifetime : 10f,
                    config ? config.collapseChunkMaxActiveCount : 6,
                    config ? config.collapseChunkAllowSpinAroundPlaneNormal : false),
                new TriFrameBudgetSettings(
                    config ? config.enableFrameBudgetScheduler : true,
                    config ? config.frameBudgetMs : 2f,
                    config ? config.fractureResolveEstimatedMs : 0.9f,
                    config ? config.meshApplyEstimatedMs : 0.7f,
                    config ? config.meshColliderRebindEstimatedMs : 0.8f,
                    config ? config.fractureFinalizeMinInterval : 0.04f,
                    config ? config.fractureFinalizeMaxDelay : 0.15f,
                    config ? config.tipCleanupEstimatedMs : 0.6f,
                    config ? config.supportRebuildEstimatedMs : 0.8f));
        }
    }
}
