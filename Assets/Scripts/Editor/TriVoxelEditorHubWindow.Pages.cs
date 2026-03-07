using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    public partial class TriVoxelEditorHubWindow
    {
        void DrawTerrainPage()
        {
            EditorGUILayout.HelpBox(
                TriVoxelEditorUiConfig.Text(
                    "Use this page as the main terrain workspace. Create terrain here, use the Scene Edit Tool for direct editing, then publish from this page.",
                    "\u6b64\u9875\u9762\u662f\u4e3b\u5730\u5f62\u5de5\u4f5c\u53f0\uff1a\u5728\u8fd9\u91cc\u521b\u5efa\u5730\u5f62\uff0c\u4f7f\u7528 Scene Edit Tool \u8fdb\u884c\u76f4\u63a5\u7f16\u8f91\uff0c\u7136\u540e\u5728\u8fd9\u91cc\u53d1\u5e03\u3002"),
                MessageType.Info);

            DrawSection(TriVoxelEditorUiConfig.Text("Create", "\u521b\u5efa"), () =>
            {
                GameObject preferredParent = ResolvePreferredTerrainParent();
                EditorGUILayout.LabelField(
                    $"{TriVoxelEditorUiConfig.Text("New terrain parent", "\u65b0\u5730\u5f62\u7236\u8282\u70b9")}: {(preferredParent ? preferredParent.name : TriVoxelEditorUiConfig.Text("Scene Root", "\u573a\u666f\u6839\u8282\u70b9"))}",
                    EditorStyles.miniLabel);

                if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Create New TriGround", "\u521b\u5efa\u65b0\u7684 TriGround")))
                {
                    GameObject created = TriContourTerrainCreationMenu.CreateNewTriGround(new MenuCommand(preferredParent));
                    if (created)
                    {
                        Selection.activeGameObject = created;
                        EditorGUIUtility.PingObject(created);
                    }
                }
            });

            DrawSection(TriVoxelEditorUiConfig.Text("Current Terrain", "\u5f53\u524d\u5730\u5f62"), () =>
            {
                TriContourTerrainAuthoring authoring = GetSelectedAuthoring();
                if (!authoring)
                {
                    EditorGUILayout.HelpBox(
                        TriVoxelEditorUiConfig.Text(
                            "Select a TriGround with TriContourTerrainAuthoring to work with terrain-specific actions here.",
                            "\u8bf7\u9009\u62e9\u5e26\u6709 TriContourTerrainAuthoring \u7684 TriGround\uff0c\u4ee5\u5728\u8fd9\u91cc\u6267\u884c\u5730\u5f62\u76f8\u5173\u64cd\u4f5c\u3002"),
                        MessageType.None);
                    return;
                }

                DrawTerrainWorkflowStatus(authoring);
                DrawTerrainSummary(authoring);
                EditorGUILayout.Space(4f);
                DrawTerrainSetup(authoring);
                EditorGUILayout.Space(4f);
                DrawTerrainImageTools(authoring);
                EditorGUILayout.Space(4f);
                DrawTerrainPrimaryActions(authoring);

                if (!string.IsNullOrEmpty(terrainPageMessage))
                    EditorGUILayout.HelpBox(terrainPageMessage, terrainPageMessageType);
            });

            DrawSection(TriVoxelEditorUiConfig.Text("Publish", "\u53d1\u5e03"), () =>
            {
                TriContourTerrainAuthoring authoring = GetSelectedAuthoring();
                if (!authoring)
                {
                    EditorGUILayout.HelpBox(TriVoxelEditorUiConfig.Text("Select a TriGround before publishing.", "\u53d1\u5e03\u524d\u8bf7\u5148\u9009\u62e9\u4e00\u4e2a TriGround\u3002"), MessageType.None);
                    return;
                }

                List<TriTerrainBatchManager> managers = GetSceneBatchManagers();
                bool hasBatchTarget = managers.Count > 0;
                if (hasBatchTarget)
                {
                    levelBatchIndex = Mathf.Clamp(levelBatchIndex, 0, managers.Count - 1);
                    levelBatchIndex = EditorGUILayout.Popup(TriVoxelEditorUiConfig.Text("Target Batch", "\u76ee\u6807\u6279\u6b21"), levelBatchIndex, BuildBatchManagerLabels(managers));
                }

                bool canSave = CanSaveSelectedTerrain(authoring, out string saveReason);
                string primaryPublishReason = null;
                bool canPrimaryPublish = hasBatchTarget ? CanPublishSelectedTerrainToBatch(authoring, out primaryPublishReason) : canSave;
                string primaryPublishLabel = hasBatchTarget
                    ? TriVoxelEditorUiConfig.Text("Publish Terrain", "\u53d1\u5e03\u5730\u5f62")
                    : TriVoxelEditorUiConfig.Text("Publish Terrain (Save Asset)", "\u53d1\u5e03\u5730\u5f62\uff08\u4ec5\u4fdd\u5b58\u8d44\u6e90\uff09");
                string primaryPublishReasonText = hasBatchTarget ? primaryPublishReason : saveReason;

                using (new EditorGUI.DisabledScope(!canPrimaryPublish))
                {
                    if (GUILayout.Button(primaryPublishLabel))
                        PublishSelectedTerrain(authoring, managers);
                }
                if (!canPrimaryPublish && !string.IsNullOrEmpty(primaryPublishReasonText))
                    EditorGUILayout.HelpBox(primaryPublishReasonText, MessageType.None);
                if (!hasBatchTarget)
                    EditorGUILayout.HelpBox(
                        TriVoxelEditorUiConfig.Text(
                            "No TriTerrainBatchManager is available in the current scene. Publish Terrain will save the terrain asset only.",
                            "\u5f53\u524d\u573a\u666f\u6ca1\u6709\u53ef\u7528\u7684 TriTerrainBatchManager\uff0cPublish Terrain \u5c06\u53ea\u4fdd\u5b58\u5730\u5f62\u8d44\u6e90\u3002"),
                        MessageType.None);
            });

            DrawSection(TriVoxelEditorUiConfig.Text("Utilities", "\u5de5\u5177"), () =>
            {
                TriContourTerrainAuthoring authoring = GetSelectedAuthoring();
                if (!authoring)
                {
                    EditorGUILayout.HelpBox(
                        TriVoxelEditorUiConfig.Text(
                            "Select a TriGround to use maintenance tools here.",
                            "\u8bf7\u5148\u9009\u62e9\u4e00\u4e2a TriGround\uff0c\u624d\u80fd\u5728\u8fd9\u91cc\u4f7f\u7528\u7ef4\u62a4\u5de5\u5177\u3002"),
                        MessageType.None);
                    return;
                }

                showTerrainUtilities = EditorGUILayout.Foldout(
                    showTerrainUtilities,
                    TriVoxelEditorUiConfig.Text("Show Utilities", "\u663e\u793a\u5de5\u5177"),
                    true);
                if (showTerrainUtilities)
                    DrawTerrainUtilities(authoring);
            });
        }

        void DrawConfigPage()
        {
            DrawSection(TriVoxelEditorUiConfig.Text("Config", "\u914d\u7f6e"), () =>
            {
                TriVoxelEditorUiConfig.HubLanguage newLanguage = (TriVoxelEditorUiConfig.HubLanguage)EditorGUILayout.EnumPopup(
                    TriVoxelEditorUiConfig.Text("Hub Language", "Hub \u8bed\u8a00"),
                    TriVoxelEditorUiConfig.CurrentLanguage);
                if (newLanguage != TriVoxelEditorUiConfig.CurrentLanguage)
                {
                    TriVoxelEditorUiConfig.CurrentLanguage = newLanguage;
                    SetTerrainPageMessage(
                        TriVoxelEditorUiConfig.Text(
                            "Hub language changed. Scene Edit Tool labels were updated too.",
                            "Hub \u8bed\u8a00\u5df2\u5207\u6362\uff0cScene \u7f16\u8f91\u5de5\u5177\u6587\u6848\u4e5f\u5df2\u540c\u6b65\u66f4\u65b0\u3002"),
                        MessageType.Info);
                    Repaint();
                    SceneView.RepaintAll();
                }

                EditorGUILayout.HelpBox(
                    TriVoxelEditorUiConfig.Text(
                        "This language setting affects the Hub and the Scene Edit Tool shared labels.",
                        "\u8fd9\u4e2a\u8bed\u8a00\u8bbe\u7f6e\u4f1a\u540c\u65f6\u5f71\u54cd Hub \u4e0e Scene \u7f16\u8f91\u5de5\u5177\u7684\u5171\u4eab\u6587\u6848\u3002"),
                    MessageType.None);
            });

            DrawSection(TriVoxelEditorUiConfig.Text("How To Use", "\u5982\u4f55\u4f7f\u7528"), () =>
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    GUIStyle stepBodyStyle = new GUIStyle(EditorStyles.wordWrappedLabel);
                    stepBodyStyle.fontSize = 12;
                    GUIStyle stepIndexStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel);
                    stepIndexStyle.alignment = TextAnchor.MiddleCenter;
                    stepIndexStyle.fontStyle = FontStyle.Bold;
                    stepIndexStyle.fontSize = 12;
                    string[] guideLines = TriVoxelEditorUiConfig.OperationGuide.Split('\n');
                    for (int i = 0; i < guideLines.Length; i++)
                    {
                        string line = guideLines[i].Trim();
                        if (string.IsNullOrWhiteSpace(line))
                            continue;

                        string stepIndex = string.Empty;
                        string stepText = line;
                        int markerIndex = line.IndexOf(". ", StringComparison.Ordinal);
                        if (markerIndex > 0)
                        {
                            stepIndex = line.Substring(0, markerIndex + 1);
                            stepText = line.Substring(markerIndex + 2);
                        }

                        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                        {
                            using (new EditorGUILayout.HorizontalScope())
                            {
                                Rect badgeRect = EditorGUILayout.GetControlRect(false, 34f, GUILayout.Width(34f));
                                GUI.Box(badgeRect, GUIContent.none, EditorStyles.helpBox);
                                EditorGUI.LabelField(badgeRect, stepIndex, stepIndexStyle);

                                using (new EditorGUILayout.VerticalScope())
                                {
                                    EditorGUILayout.Space(2f);
                                    EditorGUILayout.LabelField(stepText, stepBodyStyle);
                                }
                            }
                        }

                        EditorGUILayout.Space(4f);
                    }
                }
            });
        }

        void DrawRulesPage()
        {
            EditorGUILayout.HelpBox(
                TriVoxelEditorUiConfig.Text(
                    "Rules config controls materialProfiles, damage, stress propagation, and anchors.",
                    "\u89c4\u5219\u914d\u7f6e\u63a7\u5236 materialProfiles\u3001\u4f24\u5bb3\u3001\u5e94\u529b\u4f20\u64ad\u3001\u951a\u5b9a\u4e0e\u788e\u7247\u884c\u4e3a\u3002"),
                MessageType.Info);

            TriDestructionConfig config = ResolveCurrentDestructionConfig();
            DrawSection(TriVoxelEditorUiConfig.Text("Current Rules Config", "\u5f53\u524d\u89c4\u5219\u914d\u7f6e"), () =>
            {
                DrawRulesConfigContext();
                if (!config)
                {
                    EditorGUILayout.HelpBox(
                        TriVoxelEditorUiConfig.Text(
                            "No TriDestructionConfig could be resolved from the current selection or Resources/TriDestructionConfig.",
                            "\u65e0\u6cd5\u4ece\u5f53\u524d\u9009\u62e9\u6216 Resources/TriDestructionConfig \u89e3\u6790\u5230 TriDestructionConfig\u3002"),
                        MessageType.Warning);
                    return;
                }

                EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Config", "\u914d\u7f6e"), config.name);
                EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Material Profiles", "\u6750\u8d28\u914d\u7f6e"), config.materialProfiles != null ? config.materialProfiles.Length.ToString() : "0");
                DrawUsedMaterialIdsSummary();
                DrawMaterialProfileSummary(config);
                DrawQuickEditUsedProfiles(config);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Select Config", "\u9009\u4e2d\u914d\u7f6e")))
                        Selection.activeObject = config;

                    if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Ping Config", "\u5b9a\u4f4d\u914d\u7f6e")))
                        EditorGUIUtility.PingObject(config);
                }
            });
        }

        void DrawPresentationPage()
        {
            EditorGUILayout.HelpBox(
                TriVoxelEditorUiConfig.Text(
                    "Presentation config controls dig/explosion previews, camera shake, and player support presentation.",
                    "\u8868\u73b0\u914d\u7f6e\u63a7\u5236\u6316\u6398/\u7206\u70b8\u9884\u89c8\u3001\u955c\u5934\u6296\u52a8\u548c\u73a9\u5bb6\u652f\u6491\u8868\u73b0\u3002"),
                MessageType.Info);

            TriGameplayPresentationConfig config = ResolveCurrentPresentationConfig();
            DrawSection(TriVoxelEditorUiConfig.Text("Current Presentation Config", "\u5f53\u524d\u8868\u73b0\u914d\u7f6e"), () =>
            {
                DrawPresentationConfigContext();
                if (!config)
                {
                    EditorGUILayout.HelpBox(
                        TriVoxelEditorUiConfig.Text(
                            "Select a TriGround with TriDestructionOrchestrator.gameplayPresentationConfig assigned to inspect it here.",
                            "\u8bf7\u9009\u62e9\u4e00\u4e2a\u5df2\u7ed1\u5b9a TriDestructionOrchestrator.gameplayPresentationConfig \u7684 TriGround\uff0c\u4ee5\u5728\u8fd9\u91cc\u67e5\u770b\u3002"),
                        MessageType.Warning);
                    return;
                }

                EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Config", "\u914d\u7f6e"), config.name);
                DrawPresentationSummary(config);
                DrawPresentationQuickEdit(config);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Select Config", "\u9009\u4e2d\u914d\u7f6e")))
                        Selection.activeObject = config;

                    if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Ping Config", "\u5b9a\u4f4d\u914d\u7f6e")))
                        EditorGUIUtility.PingObject(config);
                }
            });
        }

        void DrawLevelPage()
        {
            EditorGUILayout.HelpBox(
                TriVoxelEditorUiConfig.Text(
                    "Use this page as the level assembly workspace: inspect batch state, adjust the active manager, and run load or streaming actions.",
                    "\u6b64\u9875\u9762\u7528\u4e8e\u5173\u5361\u88c5\u914d\uff1a\u67e5\u770b\u6279\u6b21\u72b6\u6001\u3001\u8c03\u6574\u5f53\u524d\u7ba1\u7406\u5668\uff0c\u5e76\u6267\u884c\u52a0\u8f7d\u6216\u6d41\u5f0f\u64cd\u4f5c\u3002"),
                MessageType.Info);

            List<TriTerrainBatchManager> managers = GetSceneBatchManagers();
            DrawSection(TriVoxelEditorUiConfig.Text("Scene Batch Managers", "\u573a\u666f\u6279\u6b21\u7ba1\u7406\u5668"), () =>
            {
                if (managers.Count <= 0)
                {
                    EditorGUILayout.HelpBox(
                        TriVoxelEditorUiConfig.Text(
                            "No TriTerrainBatchManager was found in the current scene.",
                            "\u5f53\u524d\u573a\u666f\u4e2d\u6ca1\u6709\u627e\u5230 TriTerrainBatchManager\u3002"),
                        MessageType.Warning);
                    return;
                }

                levelBatchIndex = Mathf.Clamp(levelBatchIndex, 0, managers.Count - 1);
                levelBatchIndex = EditorGUILayout.Popup(TriVoxelEditorUiConfig.Text("Active Batch Manager", "\u5f53\u524d\u6279\u6b21\u7ba1\u7406\u5668"), levelBatchIndex, BuildBatchManagerLabels(managers));

                TriTerrainBatchManager selectedManager = managers[levelBatchIndex];
                DrawLevelManagerSummary(selectedManager);
                DrawLevelManagerBindings(selectedManager);
                DrawLevelManagerStreaming(selectedManager);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Select Manager", "\u9009\u4e2d\u7ba1\u7406\u5668")))
                        Selection.activeGameObject = selectedManager.gameObject;

                    using (new EditorGUI.DisabledScope(!selectedManager.batchAsset))
                    {
                        if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Select Batch Asset", "\u9009\u4e2d\u6279\u6b21\u8d44\u6e90")))
                            Selection.activeObject = selectedManager.batchAsset;
                    }

                    using (new EditorGUI.DisabledScope(!selectedManager.terrainPrefab))
                    {
                        if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Ping Terrain Prefab", "\u5b9a\u4f4d\u5730\u5f62 Prefab")))
                            EditorGUIUtility.PingObject(selectedManager.terrainPrefab);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Load All", "\u5168\u90e8\u52a0\u8f7d")))
                        selectedManager.LoadAll();

                    if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Unload All", "\u5168\u90e8\u5378\u8f7d")))
                        selectedManager.UnloadAll();
                }

                if (selectedManager.enableDistanceStreaming)
                {
                    if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Refresh Streaming Now", "\u7acb\u5373\u5237\u65b0\u6d41\u5f0f\u52a0\u8f7d")))
                        selectedManager.RefreshStreamingNow();
                }
            });
        }
    }
}
