using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    public partial class TriContourTerrainAuthoringEditor
    {
        void DrawCreateWorkflowActions(bool compact = false)
        {
            EditorGUILayout.LabelField(compact ? "Blank" : "Blank Terrain", EditorStyles.miniBoldLabel);
            if (GUILayout.Button(compact ? "Create New" : "Create New TriGround"))
            {
                GameObject parent = ResolvePreferredCreateParent();
                GameObject created = TriContourTerrainCreationMenu.CreateNewTriGround(new MenuCommand(parent));
                if (created)
                    ShowWorkflowFeedback($"Created new TriGround under: {GetCreateParentDisplayName(parent)}.", MessageType.Info);
                GUIUtility.ExitGUI();
                return;
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(compact ? "From Image" : "Image Terrain", EditorStyles.miniBoldLabel);
            DrawSilhouetteImportActions();
        }

        void DrawSilhouetteImportActions()
        {
            bool canGenerate = CanGenerateFromImage(out string reason);
            using (new EditorGUI.DisabledScope(!canGenerate))
            {
                if (!GUILayout.Button("Generate Terrain From Image"))
                    return;

                serializedObject.ApplyModifiedProperties();
                ImportAndApplySilhouette();
            }

            if (!canGenerate && !string.IsNullOrEmpty(reason))
                EditorGUILayout.HelpBox(reason, MessageType.None);
        }

        void ImportAndApplySilhouette()
        {
            if (!authoring)
                return;

            authoring.ApplySilhouetteTextureToMaterial();
            ImportSilhouetteIntoAuthoring();
        }

        void ImportSilhouetteIntoAuthoring()
        {
            if (!authoring || !authoring.silhouetteSource)
                return;

            if (!TriSilhouetteContourImporter.TryExtractControlPoints(
                    authoring.silhouetteSource,
                    Mathf.Clamp01(authoring.silhouetteAlphaThreshold),
                    Mathf.Max(1f, authoring.silhouettePixelsPerUnit),
                    Mathf.Max(0f, authoring.silhouetteSimplifyDistance),
                    Mathf.Max(0f, authoring.silhouetteMaxSegmentLength),
                    authoring.silhouettePickLargestContour,
                    authoring.silhouetteCenterOnImport,
                    authoring.silhouetteOffset,
                    authoring.clockwiseWinding,
                    out List<Vector2> points,
                    out string error))
            {
                EditorUtility.DisplayDialog("Image Import Failed", error, "OK");
                GUIUtility.ExitGUI();
                return;
            }

            bool rebuilt = false;
            ExecuteAuthoringAction("Import Silhouette Contour", () =>
            {
                authoring.controlPoints.Clear();
                authoring.controlPoints.AddRange(points);
                rebuilt = authoring.RebuildMesh();
            }, true);

            if (rebuilt)
                ShowWorkflowFeedback($"Generated terrain from image. Imported {points.Count} contour points.", MessageType.Info);

            GUIUtility.ExitGUI();
        }

        GameObject ResolvePreferredCreateParent()
        {
            TriTerrainBatchManager owner = FindOwningBatchManagerForCurrentTerrain();
            if (owner)
            {
                Transform ownerParent = owner.terrainRoot ? owner.terrainRoot : owner.transform;
                if (ownerParent)
                    return ownerParent.gameObject;
            }

            List<TriTerrainBatchManager> batchManagers = GetAvailableSceneBatchManagers();
            if (batchManagers.Count > 0)
            {
                quickPublishBatchIndex = Mathf.Clamp(quickPublishBatchIndex, 0, batchManagers.Count - 1);
                TriTerrainBatchManager selected = batchManagers[quickPublishBatchIndex];
                if (selected)
                {
                    Transform parent = selected.terrainRoot ? selected.terrainRoot : selected.transform;
                    if (parent)
                        return parent.gameObject;
                }
            }

            return null;
        }

        TriTerrainBatchManager FindOwningBatchManagerForCurrentTerrain()
        {
            if (!authoring)
                return null;

            List<TriTerrainBatchManager> batchManagers = GetAvailableSceneBatchManagers();
            Transform current = authoring.transform;
            for (int i = 0; i < batchManagers.Count; i++)
            {
                TriTerrainBatchManager batchManager = batchManagers[i];
                if (!batchManager)
                    continue;

                Transform root = batchManager.terrainRoot ? batchManager.terrainRoot : batchManager.transform;
                if (root && current.IsChildOf(root))
                    return batchManager;
            }

            return null;
        }

        static string GetCreateParentDisplayName(GameObject parent)
        {
            return parent ? parent.name : "Scene Root";
        }
    }


}