using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    [CustomEditor(typeof(TriDestructionConfig))]
    public class TriDestructionConfigEditor : UnityEditor.Editor
    {
        bool showCore = true;
        bool showDamageAndStress = true;
        bool showMaterialProfiles = true;
        public override void OnInspectorGUI()
        {
            TriDestructionConfig config = (TriDestructionConfig)target;
            if (config)
                config.EnsureMaterialProfileCompatibility();

            serializedObject.Update();

            EditorGUILayout.HelpBox(
                    "materialProfiles index matches materialId. Use this asset to control dig/explosion behavior, support rules, and stress propagation.",
                    MessageType.Info);

            DrawCoreSection();
            DrawDamageAndStressSection();
            DrawMaterialProfilesSection();
            serializedObject.ApplyModifiedProperties();
        }

        void DrawCoreSection()
        {
            showCore = EditorGUILayout.Foldout(showCore, "Core", true);
            if (!showCore)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProperty("useTerrainRelativeThresholds");
                DrawProperty("thresholdReferenceHeight");
                EditorGUILayout.Space(4f);
                DrawProperty("traversalBackend");
                EditorGUILayout.Space(4f);
                DrawProperty("initialEdgeStrength");
                EditorGUILayout.Space(4f);
                DrawProperty("anchorBandWorld");
                DrawProperty("anchorBandRatio");
                DrawProperty("anchorRequireBoundaryEdge");
            }
        }

        void DrawDamageAndStressSection()
        {
            showDamageAndStress = EditorGUILayout.Foldout(showDamageAndStress, "Damage and Stress", true);
            if (!showDamageAndStress)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProperty("clickDamage");
                DrawProperty("explosionDamageMultiplier");
                DrawProperty("protrudingTipIterations");
                DrawProperty("useStressPropagation");

                SerializedProperty useStressPropagation = serializedObject.FindProperty("useStressPropagation");
                if (useStressPropagation != null && useStressPropagation.boolValue)
                {
                    EditorGUILayout.Space(4f);
                    DrawProperty("stressSourceCount");
                    DrawProperty("stressMaxHops");
                    DrawProperty("stressFalloffPerHop");
                    DrawProperty("stressDelayPerHop");
                    DrawProperty("stressMinDamage");
                    DrawProperty("stressMaxQueuedHits");
                    DrawProperty("stressApplyBudgetPerFrame");
                }
            }
        }

        void DrawMaterialProfilesSection()
        {
            showMaterialProfiles = EditorGUILayout.Foldout(showMaterialProfiles, "Material Profiles (materialId)", true);
            if (!showMaterialProfiles)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.HelpBox(
                    "Each array slot corresponds to a materialId. Example: materialProfiles[2] controls materialId 2.",
                    MessageType.None);
                DrawProperty("materialProfiles", true);
            }
        }

        void DrawProperty(string propertyName, bool includeChildren = false)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            if (property != null)
                EditorGUILayout.PropertyField(property, includeChildren);
        }
    }
}
