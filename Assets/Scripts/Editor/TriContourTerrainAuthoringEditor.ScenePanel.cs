using System;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    public partial class TriContourTerrainAuthoringEditor
    {
        static Rect sceneDebugPanelRect = new Rect(12f, 12f, 340f, 620f);
        static bool sceneDebugPanelVisible = false;
        static int sceneEditSectionIndex;
        const int SceneDebugPanelWindowId = 0x54A2C11;

        Vector2 sceneDebugPanelScroll;
        Vector2 lastSceneMousePos;
        bool sceneDebugPanelDragging;
        Vector2 sceneDebugPanelDragOffset;

        bool DrawSceneDebugPanel()
        {
            if (!sceneDebugPanelVisible)
                return false;

            Event e = Event.current;
            if (e.isMouse || e.type == EventType.ScrollWheel)
                lastSceneMousePos = e.mousePosition;

            Rect previousRect = sceneDebugPanelRect;
            Rect panelDragRectGlobal = new Rect(sceneDebugPanelRect.x, sceneDebugPanelRect.y, sceneDebugPanelRect.width, 22f);
            if (e.type == EventType.MouseDown && e.button == 0 && panelDragRectGlobal.Contains(e.mousePosition))
            {
                sceneDebugPanelDragging = true;
                sceneDebugPanelDragOffset = e.mousePosition - sceneDebugPanelRect.position;
                e.Use();
            }
            else if (sceneDebugPanelDragging && e.type == EventType.MouseDrag)
            {
                sceneDebugPanelRect.position = e.mousePosition - sceneDebugPanelDragOffset;
                if (sceneDebugPanelRect.x < 0f)
                    sceneDebugPanelRect.x = 0f;
                if (sceneDebugPanelRect.y < 0f)
                    sceneDebugPanelRect.y = 0f;
                SceneView.RepaintAll();
                e.Use();
            }
            else if (sceneDebugPanelDragging && (e.rawType == EventType.MouseUp || e.type == EventType.MouseUp))
            {
                sceneDebugPanelDragging = false;
                SaveScenePanelSessionState();
                e.Use();
            }

            if (e.type == EventType.Layout)
            {
                Vector2 probe = lastSceneMousePos;
                if (sceneDebugPanelRect.Contains(probe) || sceneDebugPanelDragging)
                    HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            }

            Handles.BeginGUI();
            sceneDebugPanelRect = GUI.Window(SceneDebugPanelWindowId, sceneDebugPanelRect, DrawSceneDebugPanelWindow, TriVoxelEditorUiConfig.SceneEditToolTitle);
            Handles.EndGUI();

            if (previousRect != sceneDebugPanelRect)
                SaveScenePanelSessionState();

            bool pointerOverAfterDraw = sceneDebugPanelRect.Contains(e.mousePosition);
            bool guiInteracting = sceneDebugPanelDragging;
            return pointerOverAfterDraw || guiInteracting;
        }

        void DrawSceneDebugPanelWindow(int id)
        {
            if (!authoring)
                return;

            string[] sectionNames = TriVoxelEditorUiConfig.SceneEditSectionNames;
            sceneEditSectionIndex = GUILayout.Toolbar(
                Mathf.Clamp(sceneEditSectionIndex, 0, sectionNames.Length - 1),
                sectionNames);

            bool oldClosedContour = authoring.closedContour;
            bool oldUseSpline = authoring.useSpline;
            int oldSamples = authoring.samplesPerSegment;
            int oldLinearSub = authoring.linearSubdivisionsPerSegment;
            float oldBoundarySnap = authoring.boundarySnapStep;
            bool oldClockwise = authoring.clockwiseWinding;
            float oldMeshZ = authoring.meshZ;
            bool oldUseDelaunay = authoring.useDelaunayFill;
            float oldInteriorSpacing = authoring.interiorPointSpacing;
            int oldMaxInterior = authoring.maxInteriorPoints;
            int oldControlPointsHash = ComputeControlPointsHash(authoring.controlPoints);

            sceneDebugPanelScroll = EditorGUILayout.BeginScrollView(sceneDebugPanelScroll);
            serializedObject.Update();

            DrawSceneEditSection();

            bool changed = serializedObject.ApplyModifiedProperties();
            if (changed)
            {
                MarkAuthoringDirty();
                bool meshParamsChanged =
                    oldClosedContour != authoring.closedContour ||
                    oldUseSpline != authoring.useSpline ||
                    oldSamples != authoring.samplesPerSegment ||
                    oldLinearSub != authoring.linearSubdivisionsPerSegment ||
                    !Mathf.Approximately(oldBoundarySnap, authoring.boundarySnapStep) ||
                    oldClockwise != authoring.clockwiseWinding ||
                    !Mathf.Approximately(oldMeshZ, authoring.meshZ) ||
                    oldUseDelaunay != authoring.useDelaunayFill ||
                    !Mathf.Approximately(oldInteriorSpacing, authoring.interiorPointSpacing) ||
                    oldMaxInterior != authoring.maxInteriorPoints ||
                    oldControlPointsHash != ComputeControlPointsHash(authoring.controlPoints);
                if (meshParamsChanged)
                    RequestMeshRebuild(MeshRebuildRequestMode.Deferred);
            }

            EditorGUILayout.EndScrollView();
        }

        public static void ToggleSceneEditTool()
        {
            sceneDebugPanelVisible = !sceneDebugPanelVisible;
            SceneView.RepaintAll();
        }

        public static bool IsSceneEditToolVisible()
        {
            return sceneDebugPanelVisible;
        }

        void DrawSceneEditSection()
        {
            EditorGUILayout.Space(4f);

            switch (sceneEditSectionIndex)
            {
                case 0:
                    DrawShapeEditSubsection(DrawSceneProperty, true);
                    EditorGUILayout.Space(4f);
                    DrawFoldoutSubsection(ref showAdvancedShapeSettings, TriVoxelEditorUiConfig.Text("Contour Advanced", "\u8f6e\u5ed3\u8fdb\u9636"), () =>
                    {
                        DrawAdvancedContourPropertyFields(DrawSceneProperty);
                    });
                    DrawFoldoutSubsection(ref showAdvancedTriangulationSettings, TriVoxelEditorUiConfig.Text("Triangulation", "\u4e09\u89d2\u5316"), () =>
                    {
                        DrawTriangulationPropertyFields(DrawSceneProperty);
                    });
                    break;

                case 1:
                    DrawMaterialPaintSubsection(DrawSceneProperty, true);
                    EditorGUILayout.Space(4f);
                    DrawFoldoutSubsection(ref showAdvancedBrushSettings, TriVoxelEditorUiConfig.Text("Material Brush Advanced", "\u6750\u8d28\u753b\u7b14\u8fdb\u9636"), () =>
                    {
                        DrawAdvancedBrushPropertyFields(DrawSceneProperty);
                    });
                    break;

                case 2:
                    DrawBrushPaletteQuickEditor(true);
                    break;
            }
        }

        void DrawSceneProperty(string propertyName)
        {
            SerializedProperty p = serializedObject.FindProperty(propertyName);
            if (p == null)
                return;

            string label = GetScenePropertyLabel(propertyName);
            if (TryDrawScenePropertyManual(propertyName, p, label))
                return;

            if (string.IsNullOrEmpty(label))
                DrawPropertyWithoutDecorators(p, null, true);
            else
                DrawPropertyWithoutDecorators(p, new GUIContent(label), true);
        }

        static bool TryDrawScenePropertyManual(string propertyName, SerializedProperty property, string label)
        {
            string displayName = string.IsNullOrEmpty(label) ? property.displayName : label;

            switch (propertyName)
            {
                case "closedContour":
                case "useSpline":
                case "useDelaunayFill":
                case "clockwiseWinding":
                case "enableMaterialBrush":
                case "floodFillMatchSeedMaterial":
                case "preserveMaterialIdsOnRebuild":
                case "showMaterialOverlayInScene":
                case "materialBrushShowIdLabels":
                {
                    bool newValue = EditorGUILayout.Toggle(displayName, property.boolValue);
                    if (newValue != property.boolValue)
                        property.boolValue = newValue;
                    return true;
                }

                case "samplesPerSegment":
                {
                    int newValue = EditorGUILayout.IntSlider(displayName, property.intValue, 1, 64);
                    if (newValue != property.intValue)
                        property.intValue = newValue;
                    return true;
                }

                case "linearSubdivisionsPerSegment":
                {
                    int newValue = EditorGUILayout.IntSlider(displayName, property.intValue, 1, 12);
                    if (newValue != property.intValue)
                        property.intValue = newValue;
                    return true;
                }

                case "maxInteriorPoints":
                {
                    int newValue = EditorGUILayout.IntSlider(displayName, property.intValue, 0, 20000);
                    if (newValue != property.intValue)
                        property.intValue = newValue;
                    return true;
                }

                case "materialOverlayAlpha":
                {
                    float newValue = EditorGUILayout.Slider(displayName, property.floatValue, 0f, 1f);
                    if (!Mathf.Approximately(newValue, property.floatValue))
                        property.floatValue = newValue;
                    return true;
                }

                case "brushMaterialId":
                {
                    int newValue = Mathf.Max(0, EditorGUILayout.IntField(displayName, property.intValue));
                    if (newValue != property.intValue)
                        property.intValue = newValue;
                    return true;
                }

                case "boundarySnapStep":
                case "interiorPointSpacing":
                {
                    float newValue = Mathf.Max(0f, EditorGUILayout.FloatField(displayName, property.floatValue));
                    if (!Mathf.Approximately(newValue, property.floatValue))
                        property.floatValue = newValue;
                    return true;
                }

                case "materialBrushRadius":
                {
                    float newValue = Mathf.Max(0.01f, EditorGUILayout.FloatField(displayName, property.floatValue));
                    if (!Mathf.Approximately(newValue, property.floatValue))
                        property.floatValue = newValue;
                    return true;
                }

                case "regionBrushMinDragPixels":
                {
                    float newValue = Mathf.Max(2f, EditorGUILayout.FloatField(displayName, property.floatValue));
                    if (!Mathf.Approximately(newValue, property.floatValue))
                        property.floatValue = newValue;
                    return true;
                }

                case "meshZ":
                case "materialBrushPreviewDepthOffset":
                {
                    float newValue = EditorGUILayout.FloatField(displayName, property.floatValue);
                    if (!Mathf.Approximately(newValue, property.floatValue))
                        property.floatValue = newValue;
                    return true;
                }

                case "materialBrushToolMode":
                {
                    Enum currentEnum = (TriMaterialBrushToolMode)property.enumValueIndex;
                    Enum newEnum = EditorGUILayout.EnumPopup(displayName, currentEnum);
                    int newValue = Convert.ToInt32(newEnum);
                    if (newValue != property.enumValueIndex)
                        property.enumValueIndex = newValue;
                    return true;
                }
            }

            return false;
        }

        void DrawSceneWorkflowStatusSummary()
        {
            bool contourReady = IsContourReady();
            bool meshReady = IsScenePreviewBuilt();
            bool hasExportAsset = HasAssignedTerrainAsset();
            string publishTarget = GetCurrentPublishTargetLabel();

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Status", "\u72b6\u6001"), EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Contour", "\u8f6e\u5ed3")}: {(contourReady ? TriVoxelEditorUiConfig.Text("Ready", "\u5df2\u5c31\u7eea") : TriVoxelEditorUiConfig.Text("Incomplete", "\u4e0d\u5b8c\u6574"))}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Preview", "\u9884\u89c8")}: {(meshReady ? TriVoxelEditorUiConfig.Text("Built", "\u5df2\u751f\u6210") : TriVoxelEditorUiConfig.Text("Missing", "\u7f3a\u5931"))}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Asset", "\u8d44\u6e90")}: {(hasExportAsset ? TriVoxelEditorUiConfig.Text("Assigned", "\u5df2\u7ed1\u5b9a") : TriVoxelEditorUiConfig.Text("Missing", "\u7f3a\u5931"))}",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField($"{TriVoxelEditorUiConfig.Text("Publish Target", "\u53d1\u5e03\u76ee\u6807")}: {publishTarget}", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }

        static int ComputeControlPointsHash(System.Collections.Generic.List<Vector2> points)
        {
            if (points == null)
                return 0;

            unchecked
            {
                int hash = 17;
                hash = hash * 31 + points.Count;
                for (int i = 0; i < points.Count; i++)
                {
                    hash = hash * 31 + points[i].x.GetHashCode();
                    hash = hash * 31 + points[i].y.GetHashCode();
                }

                return hash;
            }
        }
    }


}