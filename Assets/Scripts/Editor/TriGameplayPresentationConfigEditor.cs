using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    [CustomEditor(typeof(TriGameplayPresentationConfig))]
    public class TriGameplayPresentationConfigEditor : UnityEditor.Editor
    {
        bool showDigInteraction = true;
        bool showDigPreview = true;
        bool showExplosionPreview = true;
        bool showCameraShake = true;
        bool showPlayerSupport = true;
        bool showRuntimeMeshSync = true;
        bool showInkEdgeOutline = true;
        bool showCollapseSmoothing = true;
        bool showCollapseChunkDrop = true;
        bool showFrameBudget = true;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "This asset controls input presentation, preview visuals, camera shake, and player-support collision presentation for terrain interaction.",
                MessageType.Info);

            DrawDigInteractionSection();
            DrawDigPreviewSection();
            DrawExplosionPreviewSection();
            DrawCameraShakeSection();
            DrawPlayerSupportSection();
            DrawRuntimeMeshSyncSection();
            DrawInkEdgeOutlineSection();
            DrawCollapseSmoothingSection();
            DrawCollapseChunkDropSection();
            DrawFrameBudgetSection();

            serializedObject.ApplyModifiedProperties();
        }

        void DrawDigInteractionSection()
        {
            showDigInteraction = EditorGUILayout.Foldout(showDigInteraction, "Dig Interaction", true);
            if (!showDigInteraction)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProperty("enableLeftClickDig");
                DrawProperty("autoFindDigReferenceByTag");
                DrawProperty("digReferenceTag");
                DrawProperty("digRange");
                DrawProperty("digHoldInterval");
                DrawProperty("digConeAngle");
                DrawProperty("digUseConeSelection");
            }
        }

        void DrawDigPreviewSection()
        {
            showDigPreview = EditorGUILayout.Foldout(showDigPreview, "Dig Preview", true);
            if (!showDigPreview)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProperty("showDigPreview");
                DrawProperty("allowDigPreviewToggle");
                DrawProperty("digPreviewToggleKey");
                DrawProperty("digPreviewColor");
                DrawProperty("digPreviewLineWidth");
                DrawProperty("digPreviewDepthOffset");
            }
        }

        void DrawExplosionPreviewSection()
        {
            showExplosionPreview = EditorGUILayout.Foldout(showExplosionPreview, "Explosion Preview", true);
            if (!showExplosionPreview)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProperty("showExplosionPreview");
                DrawProperty("explosionPreviewColor");
                DrawProperty("explosionPreviewDepthOffset");
            }
        }

        void DrawCameraShakeSection()
        {
            showCameraShake = EditorGUILayout.Foldout(showCameraShake, "Camera Shake", true);
            if (!showCameraShake)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProperty("enableCameraShake");
                DrawProperty("cameraShakeFrequency");
                DrawProperty("digShakeAmplitude");
                DrawProperty("digShakeDuration");
                DrawProperty("explosionShakeBaseAmplitude");
                DrawProperty("explosionShakeDuration");
                DrawProperty("explosionShakeRadiusFactor");
                DrawProperty("explosionShakeDamageFactor");
                DrawProperty("explosionShakeMaxAmplitude");
            }
        }

        void DrawPlayerSupportSection()
        {
            showPlayerSupport = EditorGUILayout.Foldout(showPlayerSupport, "Player Support 2D", true);
            if (!showPlayerSupport)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProperty("generatePlayerSupportCollider");
                DrawProperty("updatePlayerSupportAfterFracture");
                DrawProperty("supportRebuildMinInterval");
                DrawProperty("supportRebuildMaxDelay");
                DrawProperty("supportCompactionEnableFullRebuild");
                DrawProperty("supportCompactionRebuildCooldown");
                DrawProperty("supportDirtyProcessBudgetPerRebuild");
                DrawProperty("supportAdaptiveDirtyBudget");
                DrawProperty("supportDirtyProcessMinBudgetPerRebuild");
                DrawProperty("supportImmediateCollapseBatchThreshold");
                DrawProperty("isolateSupportLayerForPlayerOnly");
                DrawProperty("playerLayerName");
                DrawProperty("supportLayerName");
                DrawProperty("supportAlsoCollideWithSupport");
                DrawProperty("supportAlsoCollideWithProjectile");
                DrawProperty("projectileLayerName");
                DrawProperty("supportCompactionCollapsedThreshold");
                DrawProperty("playerLayerFallback");
                DrawProperty("supportLayerFallback");
                DrawProperty("projectileLayerFallback");
            }
        }

        void DrawRuntimeMeshSyncSection()
        {
            showRuntimeMeshSync = EditorGUILayout.Foldout(showRuntimeMeshSync, "Runtime Mesh Sync", true);
            if (!showRuntimeMeshSync)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProperty("updateRuntimeMeshColliderAfterFracture");
                DrawProperty("meshColliderCoalesceRebind");
                DrawProperty("meshColliderRebindInterval");
                DrawProperty("meshColliderRebindMaxDelay");
                DrawProperty("recalculateMeshBoundsEachApply");
                DrawProperty("meshColliderForceNullBeforeRebind");
            }
        }

        void DrawCollapseSmoothingSection()
        {
            showCollapseSmoothing = EditorGUILayout.Foldout(showCollapseSmoothing, "Collapse Smoothing", true);
            if (!showCollapseSmoothing)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProperty("massiveCollapseTipCleanupDeferThreshold");
                DrawProperty("deferredTipCleanupIterations");
                DrawProperty("tipCleanupMinInterval");
                DrawProperty("tipCleanupCoalesceFractureRemovedThreshold");
            }
        }

        void DrawInkEdgeOutlineSection()
        {
            showInkEdgeOutline = EditorGUILayout.Foldout(showInkEdgeOutline, "Ink Edge Outline", true);
            if (!showInkEdgeOutline)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProperty("enableInkEdgeOutline");
                DrawProperty("inkEdgeOutlineShader");
                DrawProperty("inkEdgeOutlineWidth");
                DrawProperty("inkEdgeOutlineDepthOffset");
                DrawProperty("inkEdgeOutlineColor");
                DrawProperty("inkEdgeOutlineInnerFeather");
                DrawProperty("inkEdgeOutlineNoiseAmount");
                DrawProperty("inkEdgeOutlineNoiseFrequency");
                DrawProperty("inkEdgeOutlineAlphaClip");
            }
        }

        void DrawCollapseChunkDropSection()
        {
            showCollapseChunkDrop = EditorGUILayout.Foldout(showCollapseChunkDrop, "Collapse Chunk Drop", true);
            if (!showCollapseChunkDrop)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProperty("spawnDetachedCollapseChunk");
                DrawProperty("collapseChunkMinTriangles");
                DrawProperty("collapseChunkMinArea");
                DrawProperty("collapseChunkColliderThickness");
                DrawProperty("collapseChunkMassPerArea");
                DrawProperty("collapseChunkLifetime");
                DrawProperty("collapseChunkMaxActiveCount");
                DrawProperty("collapseChunkAllowSpinAroundPlaneNormal");
            }
        }

        void DrawFrameBudgetSection()
        {
            showFrameBudget = EditorGUILayout.Foldout(showFrameBudget, "Frame Budget Scheduler", true);
            if (!showFrameBudget)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProperty("enableFrameBudgetScheduler");
                DrawProperty("frameBudgetMs");
                DrawProperty("fractureResolveEstimatedMs");
                DrawProperty("meshApplyEstimatedMs");
                DrawProperty("meshColliderRebindEstimatedMs");
                DrawProperty("fractureFinalizeMinInterval");
                DrawProperty("fractureFinalizeMaxDelay");
                DrawProperty("tipCleanupEstimatedMs");
                DrawProperty("supportRebuildEstimatedMs");
            }
        }

        void DrawProperty(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            if (property != null)
                EditorGUILayout.PropertyField(property);
        }
    }
}
