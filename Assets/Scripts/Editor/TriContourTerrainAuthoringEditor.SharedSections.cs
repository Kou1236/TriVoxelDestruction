using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    public partial class TriContourTerrainAuthoringEditor
    {
        enum MeshRebuildRequestMode
        {
            Immediate,
            Deferred,
            DragDebounced,
        }

        const string ScenePanelSessionPrefix = "TriContourTerrainAuthoringEditor.ScenePanel";

        string GetScenePanelSessionScope()
        {
            if (!authoring)
                return "Global";

            try
            {
                GlobalObjectId globalId = GlobalObjectId.GetGlobalObjectIdSlow(authoring);
                string globalIdText = globalId.ToString();
                if (!string.IsNullOrEmpty(globalIdText))
                    return globalIdText;
            }
            catch
            {
            }

            string scenePath = authoring.gameObject.scene.path;
            if (string.IsNullOrEmpty(scenePath))
                scenePath = "UnsavedScene";

            return scenePath + "|" + authoring.GetInstanceID();
        }

        string GetScenePanelSessionKey(string suffix)
        {
            return $"{ScenePanelSessionPrefix}.{GetScenePanelSessionScope()}.{suffix}";
        }

        void LoadScenePanelSessionState()
        {
            sceneDebugPanelVisible = false;
            sceneEditSectionIndex = SessionState.GetInt(GetScenePanelSessionKey("EditSection"), sceneEditSectionIndex);
            sceneDebugPanelRect = new Rect(
                SessionState.GetFloat(GetScenePanelSessionKey("RectX"), sceneDebugPanelRect.x),
                SessionState.GetFloat(GetScenePanelSessionKey("RectY"), sceneDebugPanelRect.y),
                SessionState.GetFloat(GetScenePanelSessionKey("RectW"), sceneDebugPanelRect.width),
                SessionState.GetFloat(GetScenePanelSessionKey("RectH"), sceneDebugPanelRect.height));
            sceneDebugPanelRect.width = 340f;
            sceneDebugPanelRect.height = 620f;
        }

        void SaveScenePanelSessionState()
        {
            SessionState.SetInt(GetScenePanelSessionKey("EditSection"), sceneEditSectionIndex);
            SessionState.SetFloat(GetScenePanelSessionKey("RectX"), sceneDebugPanelRect.x);
            SessionState.SetFloat(GetScenePanelSessionKey("RectY"), sceneDebugPanelRect.y);
            SessionState.SetFloat(GetScenePanelSessionKey("RectW"), sceneDebugPanelRect.width);
            SessionState.SetFloat(GetScenePanelSessionKey("RectH"), sceneDebugPanelRect.height);
        }

        void DrawEditorSection(string title, Action drawFields, Action drawExtras = null, bool compact = false, float bottomSpacing = 6f)
        {
            EditorGUILayout.LabelField(title, compact ? EditorStyles.miniBoldLabel : EditorStyles.boldLabel);
            drawFields?.Invoke();
            drawExtras?.Invoke();
            if (bottomSpacing > 0f)
                EditorGUILayout.Space(bottomSpacing);
        }

        void DrawBasicContourPropertyFields(Action<string> drawProperty)
        {
            drawProperty("closedContour");
            drawProperty("useSpline");
        }

        void DrawAdvancedContourPropertyFields(Action<string> drawProperty)
        {
            drawProperty("samplesPerSegment");
            drawProperty("linearSubdivisionsPerSegment");
            drawProperty("boundarySnapStep");
            drawProperty("clockwiseWinding");
            drawProperty("meshZ");
            drawProperty("controlPoints");
        }

        void DrawBasicSilhouettePropertyFields(Action<string> drawProperty)
        {
            drawProperty("silhouetteSource");
        }

        void DrawAdvancedSilhouettePropertyFields(Action<string> drawProperty)
        {
            drawProperty("silhouetteAlphaThreshold");
            drawProperty("silhouettePixelsPerUnit");
            drawProperty("silhouetteSimplifyDistance");
            drawProperty("silhouetteMaxSegmentLength");
            drawProperty("silhouettePickLargestContour");
            drawProperty("silhouetteCenterOnImport");
            drawProperty("silhouetteOffset");
        }

        void DrawTriangulationPropertyFields(Action<string> drawProperty)
        {
            drawProperty("useDelaunayFill");
            drawProperty("interiorPointSpacing");
            drawProperty("maxInteriorPoints");
        }

        void DrawRuntimePropertyFields(Action<string> drawProperty)
        {
            drawProperty("applyToMeshCollider");
            drawProperty("disableTriGridGenerator");
            drawProperty("rebuildOnValidate");
        }

        void DrawBasicBrushPropertyFields(Action<string> drawProperty)
        {
            drawProperty("enableMaterialBrush");
            drawProperty("brushMaterialId");
            drawProperty("materialBrushToolMode");
            drawProperty("materialBrushRadius");
        }

        void DrawAdvancedBrushPropertyFields(Action<string> drawProperty)
        {
            drawProperty("regionBrushMinDragPixels");
            drawProperty("floodFillMatchSeedMaterial");
            drawProperty("preserveMaterialIdsOnRebuild");
            drawProperty("showMaterialOverlayInScene");
            drawProperty("materialOverlayAlpha");
            drawProperty("materialBrushPreviewDepthOffset");
            drawProperty("materialBrushShowIdLabels");
        }

        void DrawPointEditShortcutLabels()
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Point Edit Keys", "\u70b9\u7f16\u8f91\u6309\u952e"), EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Ctrl + Left Click: Add contour point", "Ctrl + \u5de6\u952e\uff1a\u6dfb\u52a0\u8f6e\u5ed3\u70b9"));
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Shift + Left Click (near point): Remove contour point", "Shift + \u5de6\u952e\uff08\u9760\u8fd1\u70b9\uff09\uff1a\u5220\u9664\u8f6e\u5ed3\u70b9"));
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Drag point handles: Move contour point", "\u62d6\u62fd\u70b9\u53e5\u67c4\uff1a\u79fb\u52a8\u8f6e\u5ed3\u70b9"));
        }

        void DrawBrushShortcutLabels()
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Brush Keys", "\u753b\u7b14\u6309\u952e"), EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("B: Toggle brush mode", "B\uff1a\u5207\u6362\u753b\u7b14\u6a21\u5f0f"));
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("1~9: Switch brush material ID", "1~9\uff1a\u5207\u6362\u753b\u7b14\u6750\u8d28 ID"));
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("C / X / L / G: Circle / Box / Lasso / FloodFill", "C / X / L / G\uff1a\u5706\u5f62 / \u6846\u9009 / \u5957\u7d22 / \u6d2a\u6cdb"));
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Alt + Left Click: Eyedropper", "Alt + \u5de6\u952e\uff1a\u5438\u7ba1"));
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Shift + Left Click/Drag: Erase (materialId = 0)", "Shift + \u5de6\u952e/\u62d6\u62fd\uff1a\u64e6\u9664\uff08materialId = 0\uff09"));
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("F2: Toggle panel", "F2\uff1a\u5f00\u5173\u9762\u677f"));
        }

        void DrawSceneShortcutsHelpBox()
        {
            EditorGUILayout.HelpBox(TriVoxelEditorUiConfig.OperationGuide, MessageType.Info);
        }

        static void DrawPropertyWithoutDecorators(SerializedProperty property, GUIContent label, bool includeChildren)
        {
            if (property == null)
                return;

            float height = EditorGUI.GetPropertyHeight(property, label, includeChildren);
            Rect rect = EditorGUILayout.GetControlRect(true, height);
            if (label == null)
                EditorGUI.PropertyField(rect, property, includeChildren);
            else
                EditorGUI.PropertyField(rect, property, label, includeChildren);
        }

        void DrawShapeEditSubsection(Action<string> drawProperty, bool compact)
        {
            bool isActive = authoring != null && !authoring.enableMaterialBrush;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    isActive
                        ? TriVoxelEditorUiConfig.Text("Contour (Active)", "\u8f6e\u5ed3\uff08\u5f53\u524d\uff09")
                        : TriVoxelEditorUiConfig.Text("Contour", "\u8f6e\u5ed3"),
                    EditorStyles.miniBoldLabel);
                if (isActive)
                    EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Point editing is currently active.", "\u5f53\u524d\u5904\u4e8e\u8f6e\u5ed3\u70b9\u7f16\u8f91\u6a21\u5f0f\u3002"), EditorStyles.miniLabel);
                DrawBasicContourPropertyFields(drawProperty);
                if (compact)
                {
                    EditorGUILayout.Space(2f);
                    DrawPointEditShortcutLabels();
                }
            }
        }

        void DrawMaterialPaintSubsection(Action<string> drawProperty, bool compact)
        {
            bool isActive = authoring != null && authoring.enableMaterialBrush;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    isActive
                        ? TriVoxelEditorUiConfig.Text("Material Brush (Active)", "\u6750\u8d28\u753b\u7b14\uff08\u5f53\u524d\uff09")
                        : TriVoxelEditorUiConfig.Text("Material Brush", "\u6750\u8d28\u753b\u7b14"),
                    EditorStyles.miniBoldLabel);
                if (isActive)
                    EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Brush painting is currently active.", "\u5f53\u524d\u5904\u4e8e\u6750\u8d28\u753b\u7b14\u6a21\u5f0f\u3002"), EditorStyles.miniLabel);
                DrawBasicBrushPropertyFields(drawProperty);
                if (compact)
                {
                    EditorGUILayout.Space(2f);
                    DrawBrushShortcutLabels();
                }
            }
        }

        void DrawBrushPaletteQuickEditor(bool compact)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    compact
                        ? TriVoxelEditorUiConfig.Text("Palette", "\u8c03\u8272\u677f")
                        : TriVoxelEditorUiConfig.Text("Brush Palette", "\u753b\u7b14\u8c03\u8272\u677f"),
                    EditorStyles.miniBoldLabel);
                EditorGUILayout.HelpBox(
                    TriVoxelEditorUiConfig.Text(
                        "This palette only controls editor brush/overlay colors. Configure each materialId's gameplay behavior in TriDestructionConfig.materialProfiles.",
                        "\u8fd9\u91cc\u7684\u8c03\u8272\u677f\u53ea\u63a7\u5236\u7f16\u8f91\u5668\u4e2d\u7684\u753b\u7b14/\u8986\u76d6\u989c\u8272\u3002\u6bcf\u4e2a materialId \u7684\u73a9\u6cd5\u5c5e\u6027\u8bf7\u5728 TriDestructionConfig.materialProfiles \u4e2d\u914d\u7f6e\u3002"),
                    MessageType.None);
                DrawDestructionConfigShortcut();

                if (!authoring || !authoring.exportAsset)
                {
                    EditorGUILayout.HelpBox(
                        TriVoxelEditorUiConfig.Text(
                            "Assign an export asset in Publish Terrain to edit brush colors here.",
                            "\u8bf7\u5148\u5728 Publish Terrain \u4e2d\u7ed1\u5b9a\u5bfc\u51fa\u8d44\u6e90\uff0c\u624d\u80fd\u5728\u8fd9\u91cc\u7f16\u8f91\u753b\u7b14\u989c\u8272\u3002"),
                        MessageType.None);
                    return;
                }

                List<TriMaterialBrushPaletteEntry> palette = authoring.exportAsset.materialBrushPalette;
                if (palette == null)
                {
                    TriEditorObjectUtility.ExecuteUndoableAction(authoring.exportAsset, "Initialize Brush Palette", () =>
                    {
                        authoring.exportAsset.materialBrushPalette = new List<TriMaterialBrushPaletteEntry>();
                    });
                    palette = authoring.exportAsset.materialBrushPalette;
                }

                for (int i = 0; i < palette.Count; i++)
                {
                    TriMaterialBrushPaletteEntry entry = palette[i];
                    EditorGUILayout.BeginHorizontal();
                    EditorGUI.BeginChangeCheck();
                    int newId = Mathf.Max(0, EditorGUILayout.IntField(
                        compact ? TriVoxelEditorUiConfig.Text("ID", "\u7f16\u53f7") : TriVoxelEditorUiConfig.Text("Material ID", "\u6750\u8d28 ID"),
                        entry.materialId));
                    Color newColor = EditorGUILayout.ColorField(
                        GUIContent.none,
                        entry.color,
                        true,
                        true,
                        false,
                        GUILayout.Width(compact ? 56f : 72f));
                    bool remove = GUILayout.Button("-", GUILayout.Width(24f));
                    EditorGUILayout.EndHorizontal();

                    if (EditorGUI.EndChangeCheck())
                    {
                        int rowIndex = i;
                        TriEditorObjectUtility.ExecuteUndoableAction(authoring.exportAsset, "Edit Brush Palette Entry", () =>
                        {
                            TriMaterialBrushPaletteEntry updated = palette[rowIndex];
                            updated.materialId = newId;
                            updated.color = newColor;
                            palette[rowIndex] = updated;
                        });
                        SceneView.RepaintAll();
                    }

                    if (remove)
                    {
                        int rowIndex = i;
                        TriEditorObjectUtility.ExecuteUndoableAction(authoring.exportAsset, "Remove Brush Palette Entry", () =>
                        {
                            palette.RemoveAt(rowIndex);
                        });
                        SceneView.RepaintAll();
                        return;
                    }
                }

                if (GUILayout.Button(compact
                        ? TriVoxelEditorUiConfig.Text("Add Palette Entry", "\u6dfb\u52a0\u8c03\u8272\u9879")
                        : TriVoxelEditorUiConfig.Text("Add Brush Palette Entry", "\u6dfb\u52a0\u753b\u7b14\u8c03\u8272\u9879")))
                {
                    int nextMaterialId = 0;
                    for (int i = 0; i < palette.Count; i++)
                        nextMaterialId = Mathf.Max(nextMaterialId, palette[i].materialId + 1);

                    Color defaultColor = authoring.ResolveMaterialColor(nextMaterialId);
                    TriEditorObjectUtility.ExecuteUndoableAction(authoring.exportAsset, "Add Brush Palette Entry", () =>
                    {
                        palette.Add(new TriMaterialBrushPaletteEntry
                        {
                            materialId = nextMaterialId,
                            color = defaultColor,
                        });
                    });
                    SceneView.RepaintAll();
                }
            }
        }

        void DrawDestructionConfigShortcut()
        {
            TriDestructionConfig config = ResolveCurrentDestructionConfig();
            using (new EditorGUI.DisabledScope(!config))
            {
                if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Ping Current Destruction Config", "\u5b9a\u4f4d\u5f53\u524d\u7834\u574f\u914d\u7f6e")))
                {
                    EditorGUIUtility.PingObject(config);
                    Selection.activeObject = config;
                }
            }

            if (config)
            {
                EditorGUILayout.LabelField(
                    $"{TriVoxelEditorUiConfig.Text("Current config", "\u5f53\u524d\u914d\u7f6e")}: {config.name}",
                    EditorStyles.miniLabel);
            }
        }

        TriDestructionConfig ResolveCurrentDestructionConfig()
        {
            if (authoring)
            {
                TriDestructionOrchestrator orchestrator = authoring.GetComponent<TriDestructionOrchestrator>();
                if (orchestrator)
                {
                    TriDestructionConfig resolved = TriConfigProvider.Resolve(orchestrator.tuning);
                    if (resolved)
                        return resolved;
                }
            }

            return TriConfigProvider.Resolve(null);
        }

        void DrawFoldoutSubsection(ref bool expanded, string title, Action drawContent)
        {
            expanded = EditorGUILayout.Foldout(expanded, title, true);
            if (!expanded)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                drawContent?.Invoke();
            }
        }

        static string GetScenePropertyLabel(string propertyName)
        {
            switch (propertyName)
            {
                case "controlPoints": return TriVoxelEditorUiConfig.Text("Control Points", "\u63a7\u5236\u70b9");
                case "closedContour": return TriVoxelEditorUiConfig.Text("Closed Contour", "\u95ed\u5408\u8f6e\u5ed3");
                case "useSpline": return TriVoxelEditorUiConfig.Text("Use Spline", "\u4f7f\u7528\u6837\u6761");
                case "samplesPerSegment": return TriVoxelEditorUiConfig.Text("Samples Per Segment", "\u6bcf\u6bb5\u91c7\u6837\u6570");
                case "linearSubdivisionsPerSegment": return TriVoxelEditorUiConfig.Text("Linear Subdivisions Per Segment", "\u6bcf\u6bb5\u7ebf\u6027\u7ec6\u5206");
                case "boundarySnapStep": return TriVoxelEditorUiConfig.Text("Boundary Snap Step", "\u8fb9\u754c\u5438\u9644\u6b65\u957f");
                case "clockwiseWinding": return TriVoxelEditorUiConfig.Text("Clockwise Winding", "\u987a\u65f6\u9488\u9876\u70b9\u987a\u5e8f");
                case "meshZ": return TriVoxelEditorUiConfig.Text("Mesh Z", "Mesh Z");
                case "useDelaunayFill": return TriVoxelEditorUiConfig.Text("Use Delaunay Fill", "\u4f7f\u7528 Delaunay \u586b\u5145");
                case "interiorPointSpacing": return TriVoxelEditorUiConfig.Text("Interior Point Spacing", "\u5185\u90e8\u70b9\u95f4\u8ddd");
                case "maxInteriorPoints": return TriVoxelEditorUiConfig.Text("Max Interior Points", "\u5185\u90e8\u70b9\u4e0a\u9650");
                case "enableMaterialBrush": return TriVoxelEditorUiConfig.Text("Enable Material Brush", "\u542f\u7528\u6750\u8d28\u753b\u7b14");
                case "brushMaterialId": return TriVoxelEditorUiConfig.Text("Brush Material ID", "\u753b\u7b14\u6750\u8d28 ID");
                case "materialBrushToolMode": return TriVoxelEditorUiConfig.Text("Brush Tool Mode", "\u753b\u7b14\u5de5\u5177\u6a21\u5f0f");
                case "materialBrushRadius": return TriVoxelEditorUiConfig.Text("Brush Radius", "\u753b\u7b14\u534a\u5f84");
                case "regionBrushMinDragPixels": return TriVoxelEditorUiConfig.Text("Region Brush Min Drag Pixels", "\u533a\u57df\u753b\u7b14\u6700\u5c0f\u62d6\u62fd\u50cf\u7d20");
                case "floodFillMatchSeedMaterial": return TriVoxelEditorUiConfig.Text("Flood Fill Match Seed Material", "\u6d2a\u6cdb\u5339\u914d\u79cd\u5b50\u6750\u8d28");
                case "preserveMaterialIdsOnRebuild": return TriVoxelEditorUiConfig.Text("Preserve Material IDs On Rebuild", "\u91cd\u5efa\u65f6\u4fdd\u7559\u6750\u8d28 ID");
                case "showMaterialOverlayInScene": return TriVoxelEditorUiConfig.Text("Show Material Overlay In Scene", "\u5728 Scene \u4e2d\u663e\u793a\u6750\u8d28\u8986\u76d6");
                case "materialOverlayAlpha": return TriVoxelEditorUiConfig.Text("Material Overlay Alpha", "\u6750\u8d28\u8986\u76d6\u900f\u660e\u5ea6");
                case "materialBrushPreviewDepthOffset": return TriVoxelEditorUiConfig.Text("Brush Preview Depth Offset", "\u753b\u7b14\u9884\u89c8\u6df1\u5ea6\u504f\u79fb");
                case "materialBrushShowIdLabels": return TriVoxelEditorUiConfig.Text("Show Material ID Labels", "\u663e\u793a\u6750\u8d28 ID \u6807\u7b7e");
                default: return null;
            }
        }

        bool IsContourReady()
        {
            return authoring && authoring.controlPoints != null && authoring.controlPoints.Count >= 3;
        }

        bool IsScenePreviewBuilt()
        {
            return authoring && authoring.TryGetCurrentMeshData(out _, out _);
        }

        bool HasAssignedTerrainAsset()
        {
            return authoring && authoring.exportAsset != null;
        }

        bool HasAssignedSilhouette()
        {
            return authoring && authoring.silhouetteSource != null;
        }

        bool CanSaveTerrainAsset(out string reason)
        {
            if (!IsContourReady())
            {
                reason = TriVoxelEditorUiConfig.Text(
                    "At least 3 contour points are required before saving a terrain asset.",
                    "\u4fdd\u5b58\u5730\u5f62\u8d44\u6e90\u524d\uff0c\u81f3\u5c11\u9700\u8981 3 \u4e2a\u8f6e\u5ed3\u70b9\u3002");
                return false;
            }

            if (!IsScenePreviewBuilt())
            {
                reason = TriVoxelEditorUiConfig.Text(
                    "Build the scene preview before saving the terrain asset.",
                    "\u4fdd\u5b58\u5730\u5f62\u8d44\u6e90\u524d\uff0c\u8bf7\u5148\u751f\u6210\u573a\u666f\u9884\u89c8\u3002");
                return false;
            }

            if (!HasAssignedTerrainAsset())
            {
                reason = TriVoxelEditorUiConfig.Text(
                    "Assign an export asset in Publish Terrain before saving.",
                    "\u4fdd\u5b58\u524d\uff0c\u8bf7\u5148\u5728 Publish Terrain \u4e2d\u7ed1\u5b9a\u5bfc\u51fa\u8d44\u6e90\u3002");
                return false;
            }

            reason = null;
            return true;
        }

        bool CanPublishToBatch(out string reason)
        {
            if (!CanSaveTerrainAsset(out reason))
                return false;

            if (GetAvailableSceneBatchManagers().Count <= 0)
            {
                reason = TriVoxelEditorUiConfig.Text(
                    "Add a usable TriTerrainBatchManager to the scene before publishing to a batch.",
                    "\u53d1\u5e03\u5230\u6279\u6b21\u524d\uff0c\u8bf7\u5148\u5728\u573a\u666f\u4e2d\u6dfb\u52a0\u53ef\u7528\u7684 TriTerrainBatchManager\u3002");
                return false;
            }

            reason = null;
            return true;
        }

        bool CanGenerateFromImage(out string reason)
        {
            if (!HasAssignedSilhouette())
            {
                reason = TriVoxelEditorUiConfig.Text(
                    "Assign a silhouette image to enable terrain generation.",
                    "\u8bf7\u5148\u6307\u5b9a\u8f6e\u5ed3\u56fe\u7247\uff0c\u624d\u80fd\u751f\u6210\u5730\u5f62\u3002");
                return false;
            }

            reason = null;
            return true;
        }

        void RequestMeshRebuild(MeshRebuildRequestMode mode)
        {
            switch (mode)
            {
                case MeshRebuildRequestMode.Immediate:
                    pendingRebuild = false;
                    nextRebuildAt = 0d;
                    ExecuteMeshRebuild();
                    break;
                case MeshRebuildRequestMode.Deferred:
                    QueueMeshRebuild(EditorApplication.timeSinceStartup);
                    break;
                case MeshRebuildRequestMode.DragDebounced:
                    QueueMeshRebuild(EditorApplication.timeSinceStartup + DragRebuildInterval);
                    break;
                default:
                    QueueMeshRebuild(EditorApplication.timeSinceStartup);
                    break;
            }
        }

        void QueueMeshRebuild(double executeAt)
        {
            pendingRebuild = true;
            nextRebuildAt = executeAt;
            MarkAuthoringDirty();
        }

        bool ExecuteMeshRebuild(bool repaintScene = true)
        {
            if (!authoring)
                return false;

            bool rebuilt = authoring.RebuildMesh();
            if (!rebuilt)
                return false;

            MarkAuthoringDirty();
            if (repaintScene)
                SceneView.RepaintAll();

            return true;
        }
    }

}