using UnityEngine;

namespace TriVoxel.Runtime
{
    [CreateAssetMenu(fileName = "TriGameplayPresentationConfig", menuName = "TriVoxel/Gameplay Presentation Config")]
    public class TriGameplayPresentationConfig : ScriptableObject
    {
        [Header("Dig Interaction")]
        public bool enableLeftClickDig = true;
        public bool autoFindDigReferenceByTag = true;
        public string digReferenceTag = "Player";
        [Min(0.01f)] public float digRange = 2.5f;
        [Min(0.01f)] public float digHoldInterval = 0.08f;
        [Range(1f, 180f)] public float digConeAngle = 90f;
        public bool digUseConeSelection = true;

        [Header("Dig Preview")]
        public bool showDigPreview = true;
        public bool allowDigPreviewToggle = true;
        public KeyCode digPreviewToggleKey = KeyCode.G;
        public Color digPreviewColor = new Color(1f, 0.9f, 0.2f, 1f);
        [Min(0.001f)] public float digPreviewLineWidth = 0.06f;
        public float digPreviewDepthOffset = -0.015f;

        [Header("Explosion Preview")]
        public bool showExplosionPreview = true;
        public Color explosionPreviewColor = new Color(1f, 0.35f, 0.2f, 0.32f);
        public float explosionPreviewDepthOffset = -0.01f;

        [Header("Camera Shake")]
        public bool enableCameraShake = true;
        [Min(0f)] public float cameraShakeFrequency = 30f;
        [Min(0f)] public float digShakeAmplitude = 0.04f;
        [Min(0f)] public float digShakeDuration = 0.08f;
        [Min(0f)] public float explosionShakeBaseAmplitude = 0.11f;
        [Min(0f)] public float explosionShakeDuration = 0.2f;
        [Min(0f)] public float explosionShakeRadiusFactor = 0.02f;
        [Min(0f)] public float explosionShakeDamageFactor = 0.025f;
        [Min(0f)] public float explosionShakeMaxAmplitude = 0.35f;

        [Header("Player Support 2D")]
        public bool generatePlayerSupportCollider = true;
        public bool updatePlayerSupportAfterFracture = true;
        [Min(0f)] public float supportRebuildMinInterval = 0.05f;
        [Min(0f)] public float supportRebuildMaxDelay = 0.2f;
        public bool supportCompactionEnableFullRebuild = true;
        [Min(0f)] public float supportCompactionRebuildCooldown = 1.2f;
        [Min(1)] public int supportDirtyProcessBudgetPerRebuild = 192;
        public bool supportAdaptiveDirtyBudget = true;
        [Min(1)] public int supportDirtyProcessMinBudgetPerRebuild = 24;
        [Min(0)] public int supportImmediateCollapseBatchThreshold = 10;
        public bool isolateSupportLayerForPlayerOnly = true;
        public string playerLayerName = "Player";
        public string supportLayerName = "PlayerSupport";
        public bool supportAlsoCollideWithSupport = true;
        public bool supportAlsoCollideWithProjectile = true;
        public string projectileLayerName = "Projectile";
        [Min(0)] public int supportCompactionCollapsedThreshold = 256;
        [Range(0, 31)] public int playerLayerFallback = 8;
        [Range(0, 31)] public int supportLayerFallback = 9;
        [Range(0, 31)] public int projectileLayerFallback = 10;

        [Header("Runtime Mesh Sync")]
        public bool updateRuntimeMeshColliderAfterFracture = true;
        public bool meshColliderCoalesceRebind = true;
        [Min(0f)] public float meshColliderRebindInterval = 0.05f;
        [Min(0f)] public float meshColliderRebindMaxDelay = 0.2f;
        public bool recalculateMeshBoundsEachApply = false;
        public bool meshColliderForceNullBeforeRebind = false;

        [Header("Ink Edge Outline")]
        public bool enableInkEdgeOutline = true;
        public Shader inkEdgeOutlineShader;
        [Min(0.001f)] public float inkEdgeOutlineWidth = 0.06f;
        public float inkEdgeOutlineDepthOffset = -0.002f;
        public Color inkEdgeOutlineColor = new Color(0.09f, 0.09f, 0.09f, 0.95f);
        [Range(0.05f, 1f)] public float inkEdgeOutlineInnerFeather = 0.45f;
        [Range(0f, 1f)] public float inkEdgeOutlineNoiseAmount = 0f;
        [Min(1f)] public float inkEdgeOutlineNoiseFrequency = 12f;
        [Min(0f)] public float inkEdgeOutlineAlphaClip = 0.12f;

        [Header("Collapse Smoothing")]
        [Min(1)] public int massiveCollapseTipCleanupDeferThreshold = 512;
        [Min(1)] public int deferredTipCleanupIterations = 1;
        [Min(0f)] public float tipCleanupMinInterval = 0.06f;
        [Min(1)] public int tipCleanupCoalesceFractureRemovedThreshold = 24;

        [Header("Collapse Chunk Drop")]
        public bool spawnDetachedCollapseChunk = true;
        [Min(1)] public int collapseChunkMinTriangles = 96;
        [Min(0f)] public float collapseChunkMinArea = 0.25f;
        [Min(0.001f)] public float collapseChunkColliderThickness = 0.12f;
        [Min(0.01f)] public float collapseChunkMassPerArea = 1.2f;
        [Min(0f)] public float collapseChunkLifetime = 10f;
        [Min(1)] public int collapseChunkMaxActiveCount = 6;
        public bool collapseChunkAllowSpinAroundPlaneNormal = false;

        [Header("Frame Budget Scheduler")]
        public bool enableFrameBudgetScheduler = true;
        [Min(0.1f)] public float frameBudgetMs = 2f;
        [Min(0f)] public float fractureResolveEstimatedMs = 0.9f;
        [Min(0f)] public float meshApplyEstimatedMs = 0.7f;
        [Min(0f)] public float meshColliderRebindEstimatedMs = 0.8f;
        [Min(0f)] public float fractureFinalizeMinInterval = 0.04f;
        [Min(0f)] public float fractureFinalizeMaxDelay = 0.15f;
        [Min(0f)] public float tipCleanupEstimatedMs = 0.6f;
        [Min(0f)] public float supportRebuildEstimatedMs = 0.8f;
    }
}