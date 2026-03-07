using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    [CustomEditor(typeof(TriContourTerrainAuthoring))]
    public partial class TriContourTerrainAuthoringEditor : UnityEditor.Editor
    {
        static readonly List<int> brushPreviewTriangles = new List<int>(256);
        static readonly List<int> regionPreviewTriangles = new List<int>(1024);
        const string QuickPublishBatchSessionKey = "TriContourTerrainAuthoringEditor.QuickPublishBatchSelection";

        TriContourTerrainAuthoring authoring;
        bool pendingRebuild;
        double nextRebuildAt;
        const double DragRebuildInterval = 0.08;

        bool brushStrokeActive;
        int brushUndoGroup = -1;
        bool boxSelectionActive;
        Vector2 boxStartGui;
        Vector2 boxCurrentGui;
        int boxTargetMaterialId;
        bool lassoSelectionActive;
        int lassoTargetMaterialId;
        readonly List<Vector2> lassoPointsGui = new List<Vector2>(128);

        bool showAdvancedSettings;
        bool showMaintenanceTools;
        bool showAdvancedImportSettings = true;
        bool showAdvancedShapeSettings = true;
        bool showAdvancedTriangulationSettings = true;
        bool showAdvancedRuntimePreviewSettings = true;
        bool showAdvancedBrushSettings = true;
        int quickPublishBatchIndex;
        string workflowFeedbackMessage;
        MessageType workflowFeedbackType = MessageType.None;
        bool showEmbeddedAdvancedInspector;

        void OnEnable()
        {
            authoring = (TriContourTerrainAuthoring)target;
            showEmbeddedAdvancedInspector = false;
            LoadScenePanelSessionState();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawHubFirstInspectorHeader();
            DrawWorkflowStatus();

            showEmbeddedAdvancedInspector = EditorGUILayout.Foldout(showEmbeddedAdvancedInspector, "Legacy Component Inspector", true);
            if (showEmbeddedAdvancedInspector)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.HelpBox(
                        "This inspector is now the legacy fallback panel. Use TriVoxel Editor Hub as the primary workspace. Only expand this section when you need the full component-level controls.",
                        MessageType.None);

                    DrawWorkflowOverview();
                    DrawWorkflowCreateStage();
                    DrawWorkflowEditStage();
                    DrawWorkflowPublishStage();
                    DrawWorkflowAdvancedStage();
                }
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Primary workflow moved to TriVoxel Editor Hub. Open the hub for the main workspace, or expand the embedded advanced inspector only when you need the full component-level controls.",
                    MessageType.None);
            }

            serializedObject.ApplyModifiedProperties();
        }

        void DrawHubFirstInspectorHeader()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("TriVoxel Editor Hub", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "Use the hub as the primary workspace for create, edit, rules, presentation, level assembly, and publish. This inspector now serves as a compact launcher plus a legacy fallback.",
                    EditorStyles.wordWrappedMiniLabel);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Open Editor Hub"))
                        TriVoxelEditorHubWindow.OpenWindow();

                    using (new EditorGUI.DisabledScope(authoring == null || authoring.exportAsset == null))
                    {
                        if (GUILayout.Button("Select Export Asset"))
                            Selection.activeObject = authoring.exportAsset;
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    TriDestructionConfig rulesConfig = ResolveCurrentRulesConfig();
                    TriGameplayPresentationConfig presentationConfig = ResolveCurrentPresentationConfig();

                    using (new EditorGUI.DisabledScope(!rulesConfig))
                    {
                        if (GUILayout.Button("Open Rules"))
                            Selection.activeObject = rulesConfig;
                    }

                    using (new EditorGUI.DisabledScope(!presentationConfig))
                    {
                        if (GUILayout.Button("Open Presentation"))
                            Selection.activeObject = presentationConfig;
                    }
                }
            }

            EditorGUILayout.Space(4f);
        }

        TriDestructionConfig ResolveCurrentRulesConfig()
        {
            if (!authoring)
                return null;

            TriDestructionOrchestrator orchestrator = authoring.GetComponent<TriDestructionOrchestrator>();
            return TriConfigProvider.Resolve(orchestrator ? orchestrator.tuning : null);
        }

        TriGameplayPresentationConfig ResolveCurrentPresentationConfig()
        {
            if (!authoring)
                return null;

            TriDestructionOrchestrator orchestrator = authoring.GetComponent<TriDestructionOrchestrator>();
            return orchestrator ? orchestrator.gameplayPresentationConfig : null;
        }

        void OnSceneGUI()
        {
            if (!authoring)
                return;
            if (Selection.activeGameObject != authoring.gameObject)
                return;

            List<Vector2> points = authoring.controlPoints;
            bool hasPoints = points != null && points.Count > 0;
            Transform tr = authoring.transform;

            HandleBrushToggleShortcut();
            HandleSceneDebugPanelToggleShortcut();

            bool pointerOverScenePanel = DrawSceneDebugPanel();
            if (hasPoints)
                DrawContourLines(tr, points, authoring.meshZ, authoring.closedContour);
            if (pointerOverScenePanel && (Event.current.isMouse || Event.current.type == EventType.ScrollWheel))
            {
                FlushPendingRebuild();
                return;
            }

            if (!hasPoints)
            {
                FlushPendingRebuild();
                return;
            }

            if (authoring.enableMaterialBrush)
            {
                DrawMaterialOverlay(tr);
                HandleMaterialBrush(tr, authoring.meshZ);
            }
            else
            {
                ResetBrushTransientState();
                DrawPointHandles(tr, points, authoring.meshZ);
                HandleAddRemoveShortcut(tr, points, authoring.meshZ);
            }

            FlushPendingRebuild();
        }

        void DrawWorkflowOverview()
        {
            EditorGUILayout.HelpBox(
                "Recommended flow: 1. Create terrain (blank or from image)  2. Edit contour and materials (preview updates automatically)  3. Save terrain asset (optional: add to the only batch).",
                MessageType.Info);

            if (!string.IsNullOrEmpty(workflowFeedbackMessage))
                EditorGUILayout.HelpBox(workflowFeedbackMessage, workflowFeedbackType);
        }

        void DrawWorkflowStatus()
        {
            bool contourReady = IsContourReady();
            bool meshReady = IsScenePreviewBuilt();
            bool hasExportAsset = HasAssignedTerrainAsset();
            bool hasSilhouette = HasAssignedSilhouette();
            string modeText = authoring != null && authoring.enableMaterialBrush ? "Material Brush" : "Contour Edit";
            string publishTargetText = GetCurrentPublishTargetLabel();

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Current Status", EditorStyles.boldLabel);
                EditorGUILayout.LabelField($"Mode: {modeText}");
                EditorGUILayout.LabelField($"Contour Points: {(authoring != null && authoring.controlPoints != null ? authoring.controlPoints.Count : 0)}");
                EditorGUILayout.LabelField($"Scene Preview: {(meshReady ? "Built" : "Not Built")}");
                EditorGUILayout.LabelField($"Terrain Asset: {(hasExportAsset ? authoring.exportAsset.name : "Not Assigned")}");
                EditorGUILayout.LabelField($"Image Source: {(hasSilhouette ? authoring.silhouetteSource.name : "Not Assigned")}");
                EditorGUILayout.LabelField($"Publish Target: {publishTargetText}");

                if (!contourReady)
                    EditorGUILayout.HelpBox("At least 3 contour points are required to generate terrain.", MessageType.Warning);
                else if (!meshReady)
                    EditorGUILayout.HelpBox("The scene preview has not been built yet. Use \"Manual Rebuild Preview\" if needed.", MessageType.Warning);
                else if (!hasExportAsset)
                    EditorGUILayout.HelpBox("The scene preview is ready. Assign a terrain asset before publishing.", MessageType.Info);
                else
                    EditorGUILayout.HelpBox("This terrain is ready to be saved or added to a batch.", MessageType.None);
            }

            EditorGUILayout.Space(4f);
        }

        void DrawWorkflowCreateStage()
        {
            DrawEditorSection(
                "1. Create Terrain",
                () =>
                {
                    EditorGUILayout.HelpBox(
                        "Create a blank terrain from the first action, or assign an image and then generate terrain from it. Image generation syncs the texture and rebuilds automatically.",
                        MessageType.None);
                    DrawBasicSilhouettePropertyFields(DrawIfFound);
                },
                () => DrawCreateWorkflowActions(false),
                false,
                8f);
        }

        void DrawWorkflowEditStage()
        {
            DrawEditorSection(
                "2. Edit Terrain",
                () =>
                {
                    DrawShapeEditSubsection(DrawIfFound, false);
                    EditorGUILayout.Space(4f);
                    DrawMaterialPaintSubsection(DrawIfFound, false);
                },
                () =>
                {
                    EditorGUILayout.HelpBox(
                        "Dragging points, adding/removing points, and common parameter edits update the scene preview automatically. Detailed contour, image import, and triangulation tuning is grouped under Advanced Settings.",
                        MessageType.None);
                    DrawSceneShortcutsHelpBox();
                },
                false,
                8f);
        }

        void DrawWorkflowPublishStage()
        {
            DrawEditorSection(
                "3. Publish Terrain",
                () => DrawPropertyIfFound("exportAsset", false),
                () =>
                {
                    bool canSave = CanSaveTerrainAsset(out string saveReason);
                    using (new EditorGUI.DisabledScope(!canSave))
                    {
                        if (GUILayout.Button("Save Terrain Asset"))
                        {
                            serializedObject.ApplyModifiedProperties();
                            ExecuteExportAction();
                        }
                    }
                    if (!canSave && !string.IsNullOrEmpty(saveReason))
                        EditorGUILayout.HelpBox(saveReason, MessageType.None);

                    DrawQuickBatchPublishControls();
                },
                false,
                8f);
        }

        void DrawWorkflowAdvancedStage()
        {
            showAdvancedSettings = EditorGUILayout.Foldout(showAdvancedSettings, "Advanced Settings", true);
            if (showAdvancedSettings)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    DrawFoldoutSubsection(ref showAdvancedImportSettings, "Advanced Import", () =>
                    {
                        DrawAdvancedSilhouettePropertyFields(DrawIfFound);
                    });
                    DrawFoldoutSubsection(ref showAdvancedShapeSettings, "Advanced Shape", () =>
                    {
                        DrawAdvancedContourPropertyFields(DrawIfFound);
                    });
                    DrawFoldoutSubsection(ref showAdvancedTriangulationSettings, TriVoxelEditorUiConfig.Text("Triangulation", "\u4e09\u89d2\u5316"), () =>
                    {
                        DrawTriangulationPropertyFields(DrawIfFound);
                    });
                    DrawFoldoutSubsection(ref showAdvancedRuntimePreviewSettings, "Runtime and Preview", () =>
                    {
                        DrawWorkflowOutputSettings();
                        EditorGUILayout.HelpBox(
                            "Use manual rebuild only if the automatic preview appears out of sync.",
                            MessageType.None);
                        if (GUILayout.Button("Manual Rebuild Preview", EditorStyles.miniButton))
                        {
                            serializedObject.ApplyModifiedProperties();
                            ExecuteRebuildAction();
                        }
                    });
                    DrawFoldoutSubsection(ref showAdvancedBrushSettings, "Advanced Brush", () =>
                    {
                        DrawWorkflowAdvancedBrushFields();
                    });
                }
            }

            showMaintenanceTools = EditorGUILayout.Foldout(showMaintenanceTools, "Utilities & Troubleshooting", true);
            if (showMaintenanceTools)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.HelpBox(
                        "Use these tools only when you need to repair data or clean up invalid material state.",
                        MessageType.None);
                    DrawMaterialDataSafetyTools();
                }
            }
        }

        void DrawWorkflowAdvancedBrushFields()
        {
            DrawAdvancedBrushPropertyFields(DrawIfFound);
        }

        void DrawWorkflowOutputSettings()
        {
            DrawRuntimePropertyFields(DrawIfFound);
        }

        void DrawQuickBatchPublishControls()
        {
            List<TriTerrainBatchManager> batchManagers = GetAvailableSceneBatchManagers();
            bool canPublish = CanPublishToBatch(out string publishReason);
            if (batchManagers.Count <= 0)
            {
                EditorGUILayout.HelpBox(publishReason, MessageType.None);
                return;
            }

            SyncQuickPublishBatchSelection(batchManagers);
            if (batchManagers.Count > 1)
            {
                string[] options = BuildBatchManagerOptionLabels(batchManagers);
                int newIndex = EditorGUILayout.Popup("Target Batch", quickPublishBatchIndex, options);
                if (newIndex != quickPublishBatchIndex)
                {
                    quickPublishBatchIndex = newIndex;
                    SaveQuickPublishBatchSelection(batchManagers[quickPublishBatchIndex]);
                }
            }
            else
            {
                quickPublishBatchIndex = 0;
                SaveQuickPublishBatchSelection(batchManagers[0]);
            }

            TriTerrainBatchManager selectedBatchManager = batchManagers[quickPublishBatchIndex];
            using (new EditorGUI.DisabledScope(!canPublish))
            {
                if (GUILayout.Button(batchManagers.Count == 1 ? "Save and Add to Batch" : "Save and Add to Selected Batch"))
                {
                    serializedObject.ApplyModifiedProperties();
                    ExecuteSaveAndAddToBatchAction(selectedBatchManager);
                }
            }
            if (!canPublish && !string.IsNullOrEmpty(publishReason))
                EditorGUILayout.HelpBox(publishReason, MessageType.None);

            EditorGUILayout.HelpBox(
                batchManagers.Count == 1
                    ? $"Quick publish target batch: {selectedBatchManager.batchAsset.name}"
                    : $"Selected batch target: {selectedBatchManager.batchAsset.name}",
                MessageType.None);
        }

        List<TriTerrainBatchManager> GetAvailableSceneBatchManagers()
        {
            TriTerrainBatchManager[] managers = UnityEngine.Object.FindObjectsOfType<TriTerrainBatchManager>();
            List<TriTerrainBatchManager> validManagers = new List<TriTerrainBatchManager>(managers.Length);
            for (int i = 0; i < managers.Length; i++)
            {
                if (!managers[i] || managers[i].batchAsset == null)
                    continue;

                validManagers.Add(managers[i]);
            }

            validManagers.Sort((a, b) => string.CompareOrdinal(GetBatchManagerDisplayName(a), GetBatchManagerDisplayName(b)));
            return validManagers;
        }

        static string[] BuildBatchManagerOptionLabels(List<TriTerrainBatchManager> batchManagers)
        {
            string[] options = new string[batchManagers.Count];
            for (int i = 0; i < batchManagers.Count; i++)
            {
                options[i] = GetBatchManagerDisplayName(batchManagers[i]);
            }

            return options;
        }

        static string GetBatchManagerDisplayName(TriTerrainBatchManager batchManager)
        {
            if (!batchManager)
                return "Missing Batch Manager";
            if (!batchManager.batchAsset)
                return batchManager.name;

            return $"{batchManager.batchAsset.name} ({batchManager.name})";
        }

        void SyncQuickPublishBatchSelection(List<TriTerrainBatchManager> batchManagers)
        {
            if (batchManagers == null || batchManagers.Count <= 0)
            {
                quickPublishBatchIndex = 0;
                return;
            }

            string selectedId = SessionState.GetString(QuickPublishBatchSessionKey, string.Empty);
            if (!string.IsNullOrEmpty(selectedId))
            {
                for (int i = 0; i < batchManagers.Count; i++)
                {
                    if (string.Equals(GetBatchManagerSelectionId(batchManagers[i]), selectedId, StringComparison.Ordinal))
                    {
                        quickPublishBatchIndex = i;
                        return;
                    }
                }
            }

            quickPublishBatchIndex = Mathf.Clamp(quickPublishBatchIndex, 0, batchManagers.Count - 1);
        }

        void SaveQuickPublishBatchSelection(TriTerrainBatchManager batchManager)
        {
            SessionState.SetString(QuickPublishBatchSessionKey, GetBatchManagerSelectionId(batchManager));
        }

        static string GetBatchManagerSelectionId(TriTerrainBatchManager batchManager)
        {
            if (!batchManager)
                return string.Empty;

            try
            {
                return GlobalObjectId.GetGlobalObjectIdSlow(batchManager).ToString();
            }
            catch
            {
                return batchManager.name;
            }
        }

        string GetCurrentPublishTargetLabel()
        {
            List<TriTerrainBatchManager> batchManagers = GetAvailableSceneBatchManagers();
            if (batchManagers.Count <= 0)
                return "Not Available";

            SyncQuickPublishBatchSelection(batchManagers);
            return batchManagers[quickPublishBatchIndex].batchAsset
                ? batchManagers[quickPublishBatchIndex].batchAsset.name
                : batchManagers[quickPublishBatchIndex].name;
        }

        void ExecuteSaveAndAddToBatchAction(TriTerrainBatchManager batchManager)
        {
            if (!batchManager || !batchManager.batchAsset)
                return;
            if (!TryExportCurrentTerrainAsset(true))
                return;

            TriTerrainBatchAsset batchAsset = batchManager.batchAsset;
            bool added = false;
            bool updated = false;

            TriEditorObjectUtility.ExecuteUndoableAction(batchAsset, "Add Terrain To Batch", () =>
            {
                EnsureCurrentTerrainInBatch(batchManager, batchAsset, out added, out updated);
            }, true);

            if (added)
                ShowWorkflowFeedback($"Saved and added to batch: {batchAsset.name}.", MessageType.Info);
            else if (updated)
                ShowWorkflowFeedback($"Saved and updated existing batch entry: {batchAsset.name}.", MessageType.Info);
            else
                ShowWorkflowFeedback($"Saved the terrain asset, but could not write to batch: {batchAsset.name}.", MessageType.Warning);
        }

        void EnsureCurrentTerrainInBatch(TriTerrainBatchManager batchManager, TriTerrainBatchAsset batchAsset, out bool added, out bool updated)
        {
            added = false;
            updated = false;
            if (!authoring || !batchAsset)
                return;

            if (batchAsset.entries == null)
                batchAsset.entries = new List<TriTerrainBatchEntry>();

            int existingIndex = FindBatchEntryIndex(batchAsset.entries);
            TriTerrainBatchEntry entry;
            if (existingIndex >= 0)
            {
                entry = batchAsset.entries[existingIndex];
                updated = true;
            }
            else
            {
                entry = new TriTerrainBatchEntry();
                entry.id = BuildDefaultBatchEntryId(batchAsset.entries);
                batchAsset.entries.Add(entry);
                added = true;
            }

            ApplyCurrentTerrainToBatchEntry(batchManager, entry);
        }

        int FindBatchEntryIndex(List<TriTerrainBatchEntry> entries)
        {
            if (entries == null || authoring == null)
                return -1;

            for (int i = 0; i < entries.Count; i++)
            {
                TriTerrainBatchEntry entry = entries[i];
                if (entry == null)
                    continue;
                if (entry.terrainAsset == authoring.exportAsset && authoring.exportAsset != null)
                    return i;
            }

            string expectedId = TriTerrainBatchEditorUtility.NormalizeText(authoring.gameObject.name);
            for (int i = 0; i < entries.Count; i++)
            {
                TriTerrainBatchEntry entry = entries[i];
                if (entry == null)
                    continue;
                if (string.Equals(entry.id, expectedId, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        string BuildDefaultBatchEntryId(List<TriTerrainBatchEntry> entries)
        {
            string baseId = authoring ? TriTerrainBatchEditorUtility.NormalizeText(authoring.gameObject.name) : "terrain";
            if (string.IsNullOrEmpty(baseId))
                baseId = "terrain";

            HashSet<string> usedIds = TriTerrainBatchEditorUtility.BuildUsedIdSet(entries);
            return TriTerrainBatchEditorUtility.MakeUniqueId(baseId, usedIds);
        }

        void ApplyCurrentTerrainToBatchEntry(TriTerrainBatchManager batchManager, TriTerrainBatchEntry entry)
        {
            if (!authoring || entry == null)
                return;

            Transform root = batchManager != null && batchManager.terrainRoot ? batchManager.terrainRoot : (batchManager != null ? batchManager.transform : null);
            Transform current = authoring.transform;

            entry.terrainAsset = authoring.exportAsset;
            entry.localPosition = root ? root.InverseTransformPoint(current.position) : current.position;
            entry.localEulerAngles = root ? (Quaternion.Inverse(root.rotation) * current.rotation).eulerAngles : current.eulerAngles;
            entry.localScale = ComputeRelativeScale(root, current);
            Material currentMaterial = ResolveCurrentSharedMaterial();
            if (currentMaterial)
                entry.materialOverride = currentMaterial;
            entry.activeOnLoad = authoring.gameObject.activeSelf;
        }

        static Vector3 ComputeRelativeScale(Transform root, Transform target)
        {
            if (!target)
                return Vector3.one;
            if (!root)
                return target.localScale;

            Vector3 rootScale = root.lossyScale;
            Vector3 targetScale = target.lossyScale;
            return new Vector3(
                DivideScaleComponent(targetScale.x, rootScale.x),
                DivideScaleComponent(targetScale.y, rootScale.y),
                DivideScaleComponent(targetScale.z, rootScale.z));
        }

        static float DivideScaleComponent(float value, float rootValue)
        {
            return Mathf.Abs(rootValue) > 0.0001f ? value / rootValue : value;
        }

        Material ResolveCurrentSharedMaterial()
        {
            if (!authoring)
                return null;

            MeshRenderer meshRenderer = authoring.GetComponent<MeshRenderer>();
            return meshRenderer ? meshRenderer.sharedMaterial : null;
        }

        void ShowWorkflowFeedback(string message, MessageType messageType)
        {
            workflowFeedbackMessage = message;
            workflowFeedbackType = messageType;
            Repaint();
        }

        void HandleBrushToggleShortcut()
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.KeyDown || e.keyCode != KeyCode.B)
                return;

            Undo.RecordObject(authoring, "Toggle Material Brush");
            authoring.enableMaterialBrush = !authoring.enableMaterialBrush;
            if (!authoring.enableMaterialBrush)
                ResetBrushTransientState();
            MarkAuthoringDirty();
            ShowWorkflowFeedback(authoring.enableMaterialBrush ? "Switched to Material Brush mode." : "Switched to Contour Edit mode.", MessageType.None);
            e.Use();
            SceneView.RepaintAll();
        }

        void HandleSceneDebugPanelToggleShortcut()
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.KeyDown || e.keyCode != KeyCode.F2)
                return;
            if (e.alt || e.control || e.command)
                return;

            sceneDebugPanelVisible = !sceneDebugPanelVisible;
            SaveScenePanelSessionState();
            e.Use();
            SceneView.RepaintAll();
        }

        void ExecuteRebuildAction()
        {
            bool rebuilt = false;
            ExecuteAuthoringAction("Rebuild Contour Mesh", () => rebuilt = ExecuteMeshRebuild(false), true);
            if (rebuilt)
                ShowWorkflowFeedback("Scene preview rebuilt manually.", MessageType.Info);
        }

        void ExecuteExportAction()
        {
            TryExportCurrentTerrainAsset(true);
        }

        bool TryExportCurrentTerrainAsset(bool showDialogs)
        {
            if (!authoring)
                return false;
            if (!authoring.ValidateExportConsistency(out string message))
            {
                if (showDialogs)
                    TriEditorObjectUtility.ValidateOrShowDialog(false, "Save Failed", message);
                return false;
            }

            bool exported = false;
            ExecuteAuthoringAction("Export Contour Asset", () => exported = authoring.ExportToAsset());
            if (exported)
                ShowWorkflowFeedback("Terrain asset saved.", MessageType.Info);
            return exported;
        }

        void ExecuteAuthoringAction(string undoName, Action action, bool repaintScene = false)
        {
            if (!authoring)
                return;

            TriEditorObjectUtility.ExecuteUndoableAction(authoring, undoName, action);
            if (repaintScene)
                SceneView.RepaintAll();
        }

        void MarkAuthoringDirty()
        {
            TriEditorObjectUtility.MarkDirty(authoring);
        }

        void DrawIfFound(string propertyName)
        {
            DrawPropertyIfFound(propertyName, false);
        }

        void DrawPropertyIfFound(string propertyName, bool includeChildren)
        {
            SerializedProperty p = serializedObject.FindProperty(propertyName);
            if (p != null)
                DrawPropertyWithoutDecorators(p, null, includeChildren);
        }

        static void DrawContourLines(Transform tr, List<Vector2> points, float z, bool closed)
        {
            Handles.color = new Color(0.2f, 0.8f, 1f, 0.95f);
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 a = tr.TransformPoint(new Vector3(points[i].x, points[i].y, z));
                Vector3 b = tr.TransformPoint(new Vector3(points[i + 1].x, points[i + 1].y, z));
                Handles.DrawLine(a, b);
            }

            if (closed && points.Count > 2)
            {
                Vector3 a = tr.TransformPoint(new Vector3(points[points.Count - 1].x, points[points.Count - 1].y, z));
                Vector3 b = tr.TransformPoint(new Vector3(points[0].x, points[0].y, z));
                Handles.DrawLine(a, b);
            }
        }
    }



}
