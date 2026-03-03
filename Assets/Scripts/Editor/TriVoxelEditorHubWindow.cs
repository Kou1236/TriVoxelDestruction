using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class TriVoxelEditorHubWindow : EditorWindow
{
    enum HubPage
    {
        Config = 0,
        Terrain = 1,
        Rules = 2,
        Presentation = 3,
        Level = 4,
    }

    HubPage currentPage;
    Vector2 scrollPosition;
    int levelBatchIndex;
    string terrainPageMessage;
    MessageType terrainPageMessageType = MessageType.None;
    bool showTerrainUtilities;
    bool showTerrainImageImportSettings;

    [MenuItem("Window/TriVoxel/Editor Hub")]
    public static void OpenWindow()
    {
        TriVoxelEditorHubWindow window = GetWindow<TriVoxelEditorHubWindow>(TriVoxelEditorUiConfig.HubTitle);
        window.minSize = new Vector2(420f, 360f);
    }

    void OnGUI()
    {
        DrawHeader();

        titleContent = new GUIContent(TriVoxelEditorUiConfig.HubTitle);
        currentPage = (HubPage)GUILayout.Toolbar((int)currentPage, TriVoxelEditorUiConfig.HubPageNames);
        EditorGUILayout.Space(6f);

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        switch (currentPage)
        {
            case HubPage.Terrain:
                DrawTerrainPage();
                break;
            case HubPage.Rules:
                DrawRulesPage();
                break;
            case HubPage.Presentation:
                DrawPresentationPage();
                break;
            case HubPage.Level:
                DrawLevelPage();
                break;
            case HubPage.Config:
                DrawConfigPage();
                break;
        }

        EditorGUILayout.EndScrollView();
    }

    void DrawHeader()
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.HubTitle, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                TriVoxelEditorUiConfig.HubSubtitle,
                EditorStyles.wordWrappedMiniLabel);
        }
    }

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

    void DrawSection(string title, System.Action drawContent)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            drawContent?.Invoke();
        }

        EditorGUILayout.Space(6f);
    }

    TriContourTerrainAuthoring GetSelectedAuthoring()
    {
        GameObject active = Selection.activeGameObject;
        return active ? active.GetComponentInParent<TriContourTerrainAuthoring>() : null;
    }

    TriDestructionOrchestrator GetSelectedOrchestrator()
    {
        TriContourTerrainAuthoring authoring = GetSelectedAuthoring();
        if (authoring)
        {
            TriDestructionOrchestrator onAuthoring = authoring.GetComponent<TriDestructionOrchestrator>();
            if (onAuthoring)
                return onAuthoring;
        }

        GameObject active = Selection.activeGameObject;
        return active ? active.GetComponentInParent<TriDestructionOrchestrator>() : null;
    }

    TriDestructionConfig ResolveCurrentDestructionConfig()
    {
        TriDestructionOrchestrator orchestrator = GetSelectedOrchestrator();
        return TriConfigProvider.Resolve(orchestrator ? orchestrator.tuning : null);
    }

    TriGameplayPresentationConfig ResolveCurrentPresentationConfig()
    {
        TriDestructionOrchestrator orchestrator = GetSelectedOrchestrator();
        return orchestrator ? orchestrator.gameplayPresentationConfig : null;
    }

    List<TriTerrainBatchManager> GetSceneBatchManagers()
    {
        TriTerrainBatchManager[] found = UnityEngine.Object.FindObjectsOfType<TriTerrainBatchManager>();
        List<TriTerrainBatchManager> managers = new List<TriTerrainBatchManager>(found.Length);
        for (int i = 0; i < found.Length; i++)
        {
            if (found[i])
                managers.Add(found[i]);
        }

        managers.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return managers;
    }

    string[] BuildBatchManagerLabels(List<TriTerrainBatchManager> managers)
    {
        string[] labels = new string[managers.Count];
        for (int i = 0; i < managers.Count; i++)
        {
            TriTerrainBatchManager manager = managers[i];
            labels[i] = manager.batchAsset ? $"{manager.batchAsset.name} ({manager.name})" : manager.name;
        }

        return labels;
    }

    GameObject ResolvePreferredTerrainParent()
    {
        List<TriTerrainBatchManager> managers = GetSceneBatchManagers();
        if (managers.Count <= 0)
            return null;

        TriContourTerrainAuthoring authoring = GetSelectedAuthoring();
        if (authoring)
        {
            Transform current = authoring.transform;
            for (int i = 0; i < managers.Count; i++)
            {
                TriTerrainBatchManager manager = managers[i];
                Transform root = manager.terrainRoot ? manager.terrainRoot : manager.transform;
                if (root && current.IsChildOf(root))
                    return root.gameObject;
            }
        }

        levelBatchIndex = Mathf.Clamp(levelBatchIndex, 0, managers.Count - 1);
        TriTerrainBatchManager selectedManager = managers[levelBatchIndex];
        Transform preferredRoot = selectedManager.terrainRoot ? selectedManager.terrainRoot : selectedManager.transform;
        return preferredRoot ? preferredRoot.gameObject : null;
    }

    void DrawTerrainPublishTargetSummary()
    {
        List<TriTerrainBatchManager> managers = GetSceneBatchManagers();
        if (managers.Count <= 0)
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Publish Target", "\u53d1\u5e03\u76ee\u6807"), TriVoxelEditorUiConfig.Text("Not Available", "\u4e0d\u53ef\u7528"));
            return;
        }

        levelBatchIndex = Mathf.Clamp(levelBatchIndex, 0, managers.Count - 1);
        TriTerrainBatchManager selectedManager = managers[levelBatchIndex];
        string label = selectedManager.batchAsset ? selectedManager.batchAsset.name : selectedManager.name;
        EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Publish Target", "\u53d1\u5e03\u76ee\u6807"), label);
    }

    void DrawTerrainWorkflowStatus(TriContourTerrainAuthoring authoring)
    {
        bool contourReady = authoring && authoring.controlPoints != null && authoring.controlPoints.Count >= 3;
        bool previewBuilt = authoring && authoring.TryGetCurrentMeshData(out _, out _);
        bool assetAssigned = authoring && authoring.exportAsset;
        bool imageAssigned = authoring && authoring.silhouetteSource;

        string nextStep;
        MessageType nextStepType;
        if (!contourReady && !imageAssigned)
        {
            nextStep = TriVoxelEditorUiConfig.Text(
                "Next step: create a blank terrain or assign an image source, then generate or edit the contour.",
                "\u4e0b\u4e00\u6b65\uff1a\u521b\u5efa\u7a7a\u767d\u5730\u5f62\uff0c\u6216\u5148\u6307\u5b9a\u56fe\u7247\u6e90\uff0c\u7136\u540e\u751f\u6210\u6216\u7f16\u8f91\u8f6e\u5ed3\u3002");
            nextStepType = MessageType.Warning;
        }
        else if (!contourReady && imageAssigned)
        {
            nextStep = TriVoxelEditorUiConfig.Text(
                "Next step: generate terrain from the current image, or edit the contour until it has at least 3 points.",
                "\u4e0b\u4e00\u6b65\uff1a\u6839\u636e\u5f53\u524d\u56fe\u7247\u751f\u6210\u5730\u5f62\uff0c\u6216\u7ee7\u7eed\u7f16\u8f91\u8f6e\u5ed3\u76f4\u5230\u81f3\u5c11\u6709 3 \u4e2a\u70b9\u3002");
            nextStepType = MessageType.Warning;
        }
        else if (!previewBuilt)
        {
            nextStep = TriVoxelEditorUiConfig.Text(
                "Next step: rebuild or regenerate the terrain so the scene preview is valid.",
                "\u4e0b\u4e00\u6b65\uff1a\u91cd\u65b0\u751f\u6210\u6216\u91cd\u5efa\u5730\u5f62\uff0c\u4f7f\u573a\u666f\u9884\u89c8\u6709\u6548\u3002");
            nextStepType = MessageType.Warning;
        }
        else if (!assetAssigned)
        {
            nextStep = TriVoxelEditorUiConfig.Text(
                "Next step: create or assign an export asset, or use Publish Terrain to create one during publish.",
                "\u4e0b\u4e00\u6b65\uff1a\u521b\u5efa\u6216\u6307\u5b9a\u5bfc\u51fa\u8d44\u6e90\uff0c\u6216\u8005\u5728\u53d1\u5e03\u65f6\u8ba9 Publish Terrain \u81ea\u52a8\u521b\u5efa\u3002");
            nextStepType = MessageType.Info;
        }
        else
        {
            nextStep = TriVoxelEditorUiConfig.Text(
                "Next step: save the terrain asset or publish it directly to the selected batch.",
                "\u4e0b\u4e00\u6b65\uff1a\u4fdd\u5b58\u5730\u5f62\u8d44\u6e90\uff0c\u6216\u76f4\u63a5\u53d1\u5e03\u5230\u5f53\u524d\u9009\u4e2d\u7684\u6279\u6b21\u3002");
            nextStepType = MessageType.Info;
        }

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Workflow Status", "\u5de5\u4f5c\u6d41\u72b6\u6001"), EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Contour", "\u8f6e\u5ed3")}: {(contourReady ? TriVoxelEditorUiConfig.Text("Ready", "\u5df2\u5c31\u7eea") : TriVoxelEditorUiConfig.Text("Missing", "\u7f3a\u5931"))}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Preview", "\u9884\u89c8")}: {(previewBuilt ? TriVoxelEditorUiConfig.Text("Built", "\u5df2\u751f\u6210") : TriVoxelEditorUiConfig.Text("Missing", "\u7f3a\u5931"))}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Asset", "\u8d44\u6e90")}: {(assetAssigned ? TriVoxelEditorUiConfig.Text("Assigned", "\u5df2\u7ed1\u5b9a") : TriVoxelEditorUiConfig.Text("Missing", "\u7f3a\u5931"))}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Image", "\u56fe\u7247")}: {(imageAssigned ? TriVoxelEditorUiConfig.Text("Assigned", "\u5df2\u7ed1\u5b9a") : TriVoxelEditorUiConfig.Text("Missing", "\u7f3a\u5931"))}",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.HelpBox(nextStep, nextStepType);
        }
    }

    void DrawTerrainSummary(TriContourTerrainAuthoring authoring)
    {
        TriDestructionOrchestrator orchestrator = authoring.GetComponent<TriDestructionOrchestrator>();
        TriDestructionConfig rulesConfig = TriConfigProvider.Resolve(orchestrator ? orchestrator.tuning : null);
        TriGameplayPresentationConfig presentationConfig = orchestrator ? orchestrator.gameplayPresentationConfig : null;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Object", "\u5bf9\u8c61"), authoring.gameObject.name);
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Control Points", "\u63a7\u5236\u70b9"), authoring.controlPoints != null ? authoring.controlPoints.Count.ToString() : "0");
            DrawTerrainPublishTargetSummary();
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Rules", "\u89c4\u5219"), rulesConfig ? rulesConfig.name : TriVoxelEditorUiConfig.Text("Not Resolved", "\u672a\u89e3\u6790"), EditorStyles.miniLabel);
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Presentation", "\u8868\u73b0"), presentationConfig ? presentationConfig.name : TriVoxelEditorUiConfig.Text("Not Assigned", "\u672a\u7ed1\u5b9a"), EditorStyles.miniLabel);
        }
    }

    void DrawTerrainPrimaryActions(TriContourTerrainAuthoring authoring)
    {
        string sceneToolLabel = TriContourTerrainAuthoringEditor.IsSceneEditToolVisible()
            ? TriVoxelEditorUiConfig.Text("Close Scene Edit Tool", "\u5173\u95ed\u573a\u666f\u7f16\u8f91\u5de5\u5177")
            : TriVoxelEditorUiConfig.Text("Open Scene Edit Tool", "\u6253\u5f00\u573a\u666f\u7f16\u8f91\u5de5\u5177");
        if (GUILayout.Button(sceneToolLabel))
        {
            Selection.activeGameObject = authoring.gameObject;
            TriContourTerrainAuthoringEditor.ToggleSceneEditTool();
        }
    }

    void DrawTerrainSetup(TriContourTerrainAuthoring authoring)
    {
        TriDestructionOrchestrator orchestrator = authoring.GetComponent<TriDestructionOrchestrator>();
        TriDestructionConfig rulesConfig = TriConfigProvider.Resolve(orchestrator ? orchestrator.tuning : null);
        TriGameplayPresentationConfig presentationConfig = orchestrator ? orchestrator.gameplayPresentationConfig : null;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Setup", "\u8bbe\u7f6e"), EditorStyles.miniBoldLabel);

            TriContourTerrainAsset newExportAsset = (TriContourTerrainAsset)EditorGUILayout.ObjectField(
                TriVoxelEditorUiConfig.Text("Export Asset", "\u5bfc\u51fa\u8d44\u6e90"),
                authoring.exportAsset,
                typeof(TriContourTerrainAsset),
                false);
            if (newExportAsset != authoring.exportAsset)
            {
                TriEditorObjectUtility.ExecuteUndoableAction(authoring, "Assign Export Asset", () =>
                {
                    authoring.exportAsset = newExportAsset;
                });
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!rulesConfig))
                {
                    if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Open Rules", "\u6253\u5f00\u89c4\u5219\u914d\u7f6e")))
                        Selection.activeObject = rulesConfig;
                }

                using (new EditorGUI.DisabledScope(!presentationConfig))
                {
                    if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Open Presentation", "\u6253\u5f00\u8868\u73b0\u914d\u7f6e")))
                        Selection.activeObject = presentationConfig;
                }
            }

            using (new EditorGUI.DisabledScope(authoring.exportAsset != null))
            {
                if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Create and Assign Export Asset", "\u521b\u5efa\u5e76\u7ed1\u5b9a\u5bfc\u51fa\u8d44\u6e90")))
                    CreateAndAssignExportAsset(authoring);
            }
        }
    }

    void DrawTerrainImageTools(TriContourTerrainAuthoring authoring)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Image", "\u56fe\u7247"), EditorStyles.miniBoldLabel);

            Texture2D newSilhouette = (Texture2D)EditorGUILayout.ObjectField(
                TriVoxelEditorUiConfig.Text("Image Source", "\u56fe\u7247\u6e90"),
                authoring.silhouetteSource,
                typeof(Texture2D),
                false);
            if (newSilhouette != authoring.silhouetteSource)
            {
                TriEditorObjectUtility.ExecuteUndoableAction(authoring, "Assign Silhouette Source", () =>
                {
                    authoring.silhouetteSource = newSilhouette;
                    authoring.ApplySilhouetteTextureToMaterial();
                });
            }

            showTerrainImageImportSettings = EditorGUILayout.Foldout(
                showTerrainImageImportSettings,
                TriVoxelEditorUiConfig.Text("Image Import Settings", "\u56fe\u7247\u5bfc\u5165\u8bbe\u7f6e"),
                true);
            if (showTerrainImageImportSettings)
            {
                EditorGUI.BeginChangeCheck();
                float newAlphaThreshold = EditorGUILayout.Slider(TriVoxelEditorUiConfig.Text("Alpha Threshold", "\u900f\u660e\u9608\u503c"), authoring.silhouetteAlphaThreshold, 0f, 1f);
                float newPixelsPerUnit = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Pixels Per Unit", "\u6bcf\u5355\u4f4d\u50cf\u7d20"), authoring.silhouettePixelsPerUnit);
                float newSimplify = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Simplify Distance", "\u7b80\u5316\u8ddd\u79bb"), authoring.silhouetteSimplifyDistance);
                float newMaxSegment = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Max Segment Length", "\u6700\u5927\u8fb9\u957f"), authoring.silhouetteMaxSegmentLength);

                if (EditorGUI.EndChangeCheck())
                {
                    TriEditorObjectUtility.ExecuteUndoableAction(authoring, "Edit Image Import Settings", () =>
                    {
                        authoring.silhouetteAlphaThreshold = Mathf.Clamp01(newAlphaThreshold);
                        authoring.silhouettePixelsPerUnit = Mathf.Max(1f, newPixelsPerUnit);
                        authoring.silhouetteSimplifyDistance = Mathf.Max(0f, newSimplify);
                        authoring.silhouetteMaxSegmentLength = Mathf.Max(0f, newMaxSegment);
                        authoring.ApplySilhouetteTextureToMaterial();
                    });
                }
            }

            bool canGenerate = authoring.silhouetteSource != null;
            using (new EditorGUI.DisabledScope(!canGenerate))
            {
                if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Generate Terrain From Current Image", "\u6839\u636e\u5f53\u524d\u56fe\u7247\u751f\u6210\u5730\u5f62")))
                    GenerateTerrainFromCurrentImage(authoring);
            }
            if (!canGenerate)
            {
                EditorGUILayout.HelpBox(
                    TriVoxelEditorUiConfig.Text(
                        "Assign an Image Source to generate terrain from the current texture.",
                        "\u8bf7\u5148\u6307\u5b9a\u56fe\u7247\u6e90\uff0c\u624d\u80fd\u6839\u636e\u5f53\u524d\u8d34\u56fe\u751f\u6210\u5730\u5f62\u3002"),
                    MessageType.None);
            }
        }
    }

    void DrawTerrainUtilities(TriContourTerrainAuthoring authoring)
    {
        if (!authoring)
            return;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(
                TriVoxelEditorUiConfig.Text(
                    "Use these tools only when material state or palette data is out of sync. This is the same maintenance layer that used to live only in the embedded advanced inspector.",
                    "\u4ec5\u5728\u6750\u8d28\u72b6\u6001\u6216\u8c03\u8272\u677f\u6570\u636e\u4e0d\u540c\u6b65\u65f6\u4f7f\u7528\u8fd9\u4e9b\u5de5\u5177\u3002\u8fd9\u662f\u4e0e\u5d4c\u5165\u5f0f\u9ad8\u7ea7 Inspector \u76f8\u540c\u7684\u7ef4\u62a4\u5c42\u3002"),
                EditorStyles.wordWrappedMiniLabel);

            bool hasDuplicate = authoring.HasDuplicatePaletteIdsOnExportAsset(out int duplicateCount);
            if (hasDuplicate)
            {
                EditorGUILayout.HelpBox(
                    TriVoxelEditorUiConfig.Text(
                        $"Palette has duplicate materialId entries: {duplicateCount}.",
                        $"\u8c03\u8272\u677f\u4e2d\u5b58\u5728\u91cd\u590d\u7684 materialId \u6761\u76ee\uff1a{duplicateCount}\u3002"),
                    MessageType.Warning);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Normalize Local Material IDs", "\u89c4\u8303\u672c\u5730\u6750\u8d28 ID")))
                {
                    bool changed = false;
                    TriEditorObjectUtility.ExecuteUndoableAction(authoring, "Normalize Local Material IDs", () =>
                    {
                        changed = authoring.NormalizeLocalTriangleMaterialLengthToMesh();
                    });
                    if (changed)
                        SetTerrainPageMessage(
                            TriVoxelEditorUiConfig.Text(
                                "Local material IDs normalized to current mesh.",
                                "\u5df2\u5c06\u672c\u5730\u6750\u8d28 ID \u89c4\u8303\u5316\u5230\u5f53\u524d Mesh\u3002"),
                            MessageType.Info);
                    SceneView.RepaintAll();
                }

                using (new EditorGUI.DisabledScope(authoring.exportAsset == null))
                {
                    if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Fix Palette Duplicates", "\u4fee\u590d\u8c03\u8272\u677f\u91cd\u590d\u9879")))
                    {
                        int removed = 0;
                        TriEditorObjectUtility.ExecuteUndoableAction(authoring.exportAsset, "Fix Palette Duplicates", () =>
                        {
                            removed = authoring.RemoveDuplicatePaletteEntriesOnExportAsset();
                        }, true);
                        SetTerrainPageMessage(
                            removed > 0
                                ? TriVoxelEditorUiConfig.Text($"Removed {removed} duplicate palette entries.", $"\u5df2\u79fb\u9664 {removed} \u4e2a\u91cd\u590d\u7684\u8c03\u8272\u677f\u6761\u76ee\u3002")
                                : TriVoxelEditorUiConfig.Text("No duplicate palette entries were found.", "\u6ca1\u6709\u627e\u5230\u91cd\u590d\u7684\u8c03\u8272\u677f\u6761\u76ee\u3002"),
                            MessageType.Info);
                        SceneView.RepaintAll();
                    }
                }
            }

            using (new EditorGUI.DisabledScope(authoring.exportAsset == null))
            {
                if (GUILayout.Button(TriVoxelEditorUiConfig.Text("Auto Fill Missing Palette IDs", "\u81ea\u52a8\u8865\u5168\u7f3a\u5931\u7684\u8c03\u8272\u677f ID")))
                {
                    int added = 0;
                    TriEditorObjectUtility.ExecuteUndoableAction(authoring.exportAsset, "Auto Fill Missing Palette IDs", () =>
                    {
                        added = authoring.AutoFillMissingPaletteIdsOnExportAsset();
                    }, true);
                    SetTerrainPageMessage(
                        added > 0
                            ? TriVoxelEditorUiConfig.Text($"Added {added} missing palette entries.", $"\u5df2\u6dfb\u52a0 {added} \u4e2a\u7f3a\u5931\u7684\u8c03\u8272\u677f\u6761\u76ee\u3002")
                            : TriVoxelEditorUiConfig.Text("Palette already covers all currently used material IDs.", "\u8c03\u8272\u677f\u5df2\u7ecf\u8986\u76d6\u4e86\u5f53\u524d\u4f7f\u7528\u7684\u6240\u6709 material ID\u3002"),
                        MessageType.Info);
                    SceneView.RepaintAll();
                }
            }
        }
    }

    void DrawLevelManagerSummary(TriTerrainBatchManager manager)
    {
        if (!manager)
            return;

        int entryCount = manager.batchAsset != null && manager.batchAsset.entries != null
            ? manager.batchAsset.entries.Count
            : 0;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Summary", "\u6982\u8981"), EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Manager", "\u7ba1\u7406\u5668"), manager.name);
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Batch Asset", "\u6279\u6b21\u8d44\u6e90"), manager.batchAsset ? manager.batchAsset.name : TriVoxelEditorUiConfig.Text("Not Assigned", "\u672a\u7ed1\u5b9a"));
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Terrain Root", "\u5730\u5f62 Root"), manager.terrainRoot ? manager.terrainRoot.name : manager.transform.name);
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Terrain Prefab", "\u5730\u5f62 Prefab"), manager.terrainPrefab ? manager.terrainPrefab.name : TriVoxelEditorUiConfig.Text("Not Assigned", "\u672a\u7ed1\u5b9a"));
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Entries", "\u6761\u76ee")}: {entryCount}  |  {TriVoxelEditorUiConfig.Text("Spawned", "\u5df2\u751f\u6210")}: {manager.SpawnedCount}",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Load On Awake", "\u542f\u52a8\u65f6\u52a0\u8f7d")}: {manager.loadOnAwake}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Clear Before Load", "\u52a0\u8f7d\u524d\u6e05\u7406")}: {manager.clearBeforeLoad}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Hide Source Terrains", "\u9690\u85cf\u6e90\u5730\u5f62")}: {manager.disableExistingSourceTerrainsOnLoad}",
                EditorStyles.wordWrappedMiniLabel);
        }
    }

    void DrawLevelManagerBindings(TriTerrainBatchManager manager)
    {
        if (!manager)
            return;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Bindings", "\u7ed1\u5b9a"), EditorStyles.miniBoldLabel);

            TriTerrainBatchAsset newBatchAsset = (TriTerrainBatchAsset)EditorGUILayout.ObjectField(TriVoxelEditorUiConfig.Text("Batch Asset", "\u6279\u6b21\u8d44\u6e90"), manager.batchAsset, typeof(TriTerrainBatchAsset), false);
            GameObject newTerrainPrefab = (GameObject)EditorGUILayout.ObjectField(TriVoxelEditorUiConfig.Text("Terrain Prefab", "\u5730\u5f62 Prefab"), manager.terrainPrefab, typeof(GameObject), false);
            Transform newTerrainRoot = (Transform)EditorGUILayout.ObjectField(TriVoxelEditorUiConfig.Text("Terrain Root", "\u5730\u5f62 Root"), manager.terrainRoot, typeof(Transform), true);

            if (newBatchAsset != manager.batchAsset || newTerrainPrefab != manager.terrainPrefab || newTerrainRoot != manager.terrainRoot)
            {
                TriEditorObjectUtility.ExecuteUndoableAction(manager, "Edit Batch Manager Bindings", () =>
                {
                    manager.batchAsset = newBatchAsset;
                    manager.terrainPrefab = newTerrainPrefab;
                    manager.terrainRoot = newTerrainRoot;
                });
            }

            EditorGUI.BeginChangeCheck();
            bool newLoadOnAwake = EditorGUILayout.Toggle(TriVoxelEditorUiConfig.Text("Load On Awake", "\u542f\u52a8\u65f6\u52a0\u8f7d"), manager.loadOnAwake);
            bool newClearBeforeLoad = EditorGUILayout.Toggle(TriVoxelEditorUiConfig.Text("Clear Before Load", "\u52a0\u8f7d\u524d\u6e05\u7406"), manager.clearBeforeLoad);
            bool newHideSources = EditorGUILayout.Toggle(TriVoxelEditorUiConfig.Text("Hide Source Terrains", "\u9690\u85cf\u6e90\u5730\u5f62"), manager.disableExistingSourceTerrainsOnLoad);
            if (EditorGUI.EndChangeCheck())
            {
                TriEditorObjectUtility.ExecuteUndoableAction(manager, "Edit Batch Manager Settings", () =>
                {
                    manager.loadOnAwake = newLoadOnAwake;
                    manager.clearBeforeLoad = newClearBeforeLoad;
                    manager.disableExistingSourceTerrainsOnLoad = newHideSources;
                });
            }
        }
    }

    void DrawLevelManagerStreaming(TriTerrainBatchManager manager)
    {
        if (!manager)
            return;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Streaming", "\u6d41\u5f0f\u52a0\u8f7d"), EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Enabled", "\u542f\u7528")}: {manager.enableDistanceStreaming}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Frustum", "\u89c6\u9525")}: {manager.streamingUseCameraFrustum}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Interval", "\u95f4\u9694")}: {manager.streamingUpdateInterval:0.##}",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Load/Unload", "\u52a0\u8f7d/\u5378\u8f7d")}: {manager.streamingLoadRadius:0.##} / {manager.streamingUnloadRadius:0.##}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Budget", "\u9884\u7b97")}: {manager.streamingLoadBudgetPerUpdate}",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Camera", "\u76f8\u673a")}: {(manager.streamingCamera ? manager.streamingCamera.name : (manager.autoFindMainCamera ? TriVoxelEditorUiConfig.Text("Auto MainCamera", "\u81ea\u52a8 MainCamera") : TriVoxelEditorUiConfig.Text("None", "\u65e0")))}",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Target", "\u76ee\u6807")}: {(manager.streamingTarget ? manager.streamingTarget.name : (manager.autoFindStreamingTargetByTag ? $"{TriVoxelEditorUiConfig.Text("Auto", "\u81ea\u52a8")} '{manager.streamingTargetTag}'" : TriVoxelEditorUiConfig.Text("None", "\u65e0")))}",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Startup Preload Entire Batch", "\u542f\u52a8\u65f6\u9884\u52a0\u8f7d\u6574\u4e2a Batch")}: {manager.streamingPreloadEntireBatchOnStartup}",
                EditorStyles.wordWrappedMiniLabel);

            EditorGUI.BeginChangeCheck();
            bool newEnableStreaming = EditorGUILayout.Toggle(TriVoxelEditorUiConfig.Text("Enable Streaming", "\u542f\u7528\u6d41\u5f0f\u52a0\u8f7d"), manager.enableDistanceStreaming);
            bool newUseFrustum = EditorGUILayout.Toggle(TriVoxelEditorUiConfig.Text("Use Camera Frustum", "\u4f7f\u7528\u76f8\u673a\u89c6\u9525"), manager.streamingUseCameraFrustum);
            bool newPreloadEntireBatch = EditorGUILayout.Toggle(
                TriVoxelEditorUiConfig.Text("Preload Entire Batch On Startup", "\u542f\u52a8\u65f6\u9884\u52a0\u8f7d\u6574\u4e2a Batch"),
                manager.streamingPreloadEntireBatchOnStartup);
            float newLoadRadius = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Load Radius", "\u52a0\u8f7d\u534a\u5f84"), manager.streamingLoadRadius);
            float newUnloadRadius = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Unload Radius", "\u5378\u8f7d\u534a\u5f84"), manager.streamingUnloadRadius);
            float newStartupDelay = EditorGUILayout.FloatField(
                TriVoxelEditorUiConfig.Text("Startup Delay", "\u542f\u52a8\u5ef6\u8fdf"),
                manager.streamingStartupDelay);
            float newUpdateInterval = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Update Interval", "\u5237\u65b0\u95f4\u9694"), manager.streamingUpdateInterval);
            int newLoadBudget = EditorGUILayout.IntField(
                TriVoxelEditorUiConfig.Text("Load Budget Per Update", "\u6bcf\u6b21\u5237\u65b0\u52a0\u8f7d\u9884\u7b97"),
                manager.streamingLoadBudgetPerUpdate);
            if (!newPreloadEntireBatch)
            {
                EditorGUILayout.Space(2f);
                EditorGUILayout.LabelField(
                    TriVoxelEditorUiConfig.Text("Fallback Nearby Prewarm", "\u9644\u8fd1\u9884\u70ed\uff08\u540e\u5907\uff09"),
                    EditorStyles.miniBoldLabel);
                bool newPrewarmOnStartup = EditorGUILayout.Toggle(
                    TriVoxelEditorUiConfig.Text("Enable Nearby Prewarm", "\u542f\u7528\u9644\u8fd1\u9884\u70ed"),
                    manager.streamingPrewarmOnStartup);
                float newPrewarmRadius = EditorGUILayout.FloatField(
                    TriVoxelEditorUiConfig.Text("Prewarm Radius", "\u9884\u70ed\u534a\u5f84"),
                    manager.streamingStartupPrewarmRadius);
                int newPrewarmBudget = EditorGUILayout.IntField(
                    TriVoxelEditorUiConfig.Text("Prewarm Budget", "\u9884\u70ed\u9884\u7b97"),
                    manager.streamingStartupPrewarmBudget);

                if (EditorGUI.EndChangeCheck())
                {
                    TriEditorObjectUtility.ExecuteUndoableAction(manager, "Edit Streaming Settings", () =>
                    {
                        manager.enableDistanceStreaming = newEnableStreaming;
                        manager.streamingUseCameraFrustum = newUseFrustum;
                        manager.streamingPreloadEntireBatchOnStartup = newPreloadEntireBatch;
                        manager.streamingLoadRadius = Mathf.Max(0.1f, newLoadRadius);
                        manager.streamingUnloadRadius = Mathf.Max(manager.streamingLoadRadius, newUnloadRadius);
                        manager.streamingStartupDelay = Mathf.Max(0.02f, newStartupDelay);
                        manager.streamingUpdateInterval = Mathf.Max(0.02f, newUpdateInterval);
                        manager.streamingLoadBudgetPerUpdate = Mathf.Max(1, newLoadBudget);
                        manager.streamingPrewarmOnStartup = newPrewarmOnStartup;
                        manager.streamingStartupPrewarmRadius = Mathf.Max(0f, newPrewarmRadius);
                        manager.streamingStartupPrewarmBudget = Mathf.Max(1, newPrewarmBudget);
                    });
                }
                return;
            }

            if (EditorGUI.EndChangeCheck())
            {
                TriEditorObjectUtility.ExecuteUndoableAction(manager, "Edit Streaming Settings", () =>
                {
                    manager.enableDistanceStreaming = newEnableStreaming;
                    manager.streamingUseCameraFrustum = newUseFrustum;
                    manager.streamingPreloadEntireBatchOnStartup = newPreloadEntireBatch;
                    manager.streamingLoadRadius = Mathf.Max(0.1f, newLoadRadius);
                    manager.streamingUnloadRadius = Mathf.Max(manager.streamingLoadRadius, newUnloadRadius);
                    manager.streamingStartupDelay = Mathf.Max(0.02f, newStartupDelay);
                    manager.streamingUpdateInterval = Mathf.Max(0.02f, newUpdateInterval);
                    manager.streamingLoadBudgetPerUpdate = Mathf.Max(1, newLoadBudget);
                });
            }
        }
    }

    bool CanSaveSelectedTerrain(TriContourTerrainAuthoring authoring, out string reason)
    {
        if (!authoring)
        {
            reason = TriVoxelEditorUiConfig.Text("Select a TriGround before saving.", "\u4fdd\u5b58\u524d\u8bf7\u5148\u9009\u62e9\u4e00\u4e2a TriGround\u3002");
            return false;
        }

        if (!CanExportTerrainContent(authoring, out reason))
            return false;

        reason = null;
        return true;
    }

    bool CanPublishSelectedTerrainToBatch(TriContourTerrainAuthoring authoring, out string reason)
    {
        if (!CanSaveSelectedTerrain(authoring, out reason))
            return false;

        if (GetSceneBatchManagers().Count <= 0)
        {
            reason = TriVoxelEditorUiConfig.Text("Add a TriTerrainBatchManager to the scene before publishing to a batch.", "\u53d1\u5e03\u5230\u6279\u6b21\u524d\uff0c\u8bf7\u5148\u5728\u573a\u666f\u4e2d\u6dfb\u52a0 TriTerrainBatchManager\u3002");
            return false;
        }

        reason = null;
        return true;
    }

    bool CanExportTerrainContent(TriContourTerrainAuthoring authoring, out string reason)
    {
        reason = null;
        if (!authoring)
        {
            reason = TriVoxelEditorUiConfig.Text("Select a TriGround before exporting.", "\u5bfc\u51fa\u524d\u8bf7\u5148\u9009\u62e9\u4e00\u4e2a TriGround\u3002");
            return false;
        }

        if (!authoring.TryGetCurrentMeshData(out _, out int[] meshTriangles))
        {
            reason = TriVoxelEditorUiConfig.Text("Current mesh data is missing. Generate or rebuild the terrain first.", "\u5f53\u524d Mesh \u6570\u636e\u7f3a\u5931\uff0c\u8bf7\u5148\u751f\u6210\u6216\u91cd\u5efa\u5730\u5f62\u3002");
            return false;
        }

        int meshTriCount = meshTriangles != null ? meshTriangles.Length / 3 : 0;
        if (meshTriCount <= 0)
        {
            reason = TriVoxelEditorUiConfig.Text("Current mesh data is missing. Generate or rebuild the terrain first.", "\u5f53\u524d Mesh \u6570\u636e\u7f3a\u5931\uff0c\u8bf7\u5148\u751f\u6210\u6216\u91cd\u5efa\u5730\u5f62\u3002");
            return false;
        }

        int localCount = authoring.TriangleMaterialCount;
        if (localCount != meshTriCount)
        {
            reason = TriVoxelEditorUiConfig.Text(
                $"Local triangle material data is out of sync (local={localCount}, mesh={meshTriCount}). Rebuild the terrain preview first.",
                $"\u672c\u5730\u4e09\u89d2\u5f62\u6750\u8d28\u6570\u636e\u4e0e Mesh \u4e0d\u540c\u6b65\uff08local={localCount}, mesh={meshTriCount}\uff09\u3002\u8bf7\u5148\u91cd\u5efa\u5730\u5f62\u9884\u89c8\u3002");
            return false;
        }

        if (authoring.exportAsset && authoring.HasDuplicatePaletteIdsOnExportAsset(out int duplicateCount))
        {
            reason = TriVoxelEditorUiConfig.Text(
                $"The export asset palette contains duplicate materialId entries ({duplicateCount}). Fix the palette before saving.",
                $"\u5bfc\u51fa\u8d44\u6e90\u7684\u8c03\u8272\u677f\u4e2d\u5b58\u5728\u91cd\u590d\u7684 materialId \u6761\u76ee\uff08{duplicateCount}\uff09\u3002\u8bf7\u5148\u4fee\u590d\u8c03\u8272\u677f\u518d\u4fdd\u5b58\u3002");
            return false;
        }

        return true;
    }

    void SaveSelectedTerrainAsset(TriContourTerrainAuthoring authoring)
    {
        if (!authoring)
            return;

        if (!authoring.exportAsset && !CreateAndAssignExportAsset(authoring))
            return;

        bool exported = false;
        TriEditorObjectUtility.ExecuteUndoableAction(authoring, "Export Contour Asset", () => exported = authoring.ExportToAsset(), true);
        SetTerrainPageMessage(
            exported
                ? TriVoxelEditorUiConfig.Text("Terrain asset saved.", "\u5730\u5f62\u8d44\u6e90\u5df2\u4fdd\u5b58\u3002")
                : TriVoxelEditorUiConfig.Text("Terrain asset save failed.", "\u5730\u5f62\u8d44\u6e90\u4fdd\u5b58\u5931\u8d25\u3002"),
            exported ? MessageType.Info : MessageType.Warning);
    }

    void GenerateTerrainFromCurrentImage(TriContourTerrainAuthoring authoring)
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
            SetTerrainPageMessage(error, MessageType.Warning);
            return;
        }

        bool rebuilt = false;
        TriEditorObjectUtility.ExecuteUndoableAction(authoring, "Generate Terrain From Image", () =>
        {
            authoring.ApplySilhouetteTextureToMaterial();
            authoring.controlPoints.Clear();
            authoring.controlPoints.AddRange(points);
            rebuilt = authoring.RebuildMesh();
        });

        SetTerrainPageMessage(
            rebuilt
                ? TriVoxelEditorUiConfig.Text(
                    $"Generated terrain from image. Imported {points.Count} contour points.",
                    $"\u5df2\u6839\u636e\u56fe\u7247\u751f\u6210\u5730\u5f62\uff0c\u5bfc\u5165\u4e86 {points.Count} \u4e2a\u8f6e\u5ed3\u70b9\u3002")
                : TriVoxelEditorUiConfig.Text("Terrain generation from image failed.", "\u6839\u636e\u56fe\u7247\u751f\u6210\u5730\u5f62\u5931\u8d25\u3002"),
            rebuilt ? MessageType.Info : MessageType.Warning);
        SceneView.RepaintAll();
    }

    void SaveSelectedTerrainToBatch(TriContourTerrainAuthoring authoring, TriTerrainBatchManager batchManager)
    {
        if (!authoring || !batchManager || !batchManager.batchAsset)
            return;

        if (!authoring.ExportToAsset())
        {
            SetTerrainPageMessage(
                TriVoxelEditorUiConfig.Text("Terrain asset save failed before batch publish.", "\u5728\u53d1\u5e03\u5230\u6279\u6b21\u524d\uff0c\u5730\u5f62\u8d44\u6e90\u4fdd\u5b58\u5931\u8d25\u3002"),
                MessageType.Warning);
            return;
        }

        TriTerrainBatchAsset batchAsset = batchManager.batchAsset;
        TriEditorObjectUtility.ExecuteUndoableAction(batchAsset, "Add Terrain To Batch", () =>
        {
            EnsureTerrainInBatch(authoring, batchManager, batchAsset);
        }, true);

        SetTerrainPageMessage(
            TriVoxelEditorUiConfig.Text(
                $"Terrain saved and added to batch: {batchAsset.name}.",
                $"\u5730\u5f62\u5df2\u4fdd\u5b58\u5e76\u52a0\u5165\u6279\u6b21\uff1a{batchAsset.name}\u3002"),
            MessageType.Info);
    }

    void PublishSelectedTerrain(TriContourTerrainAuthoring authoring, List<TriTerrainBatchManager> managers)
    {
        if (!authoring)
            return;

        if (!authoring.exportAsset && !CreateAndAssignExportAsset(authoring))
            return;

        if (managers == null || managers.Count <= 0)
        {
            SaveSelectedTerrainAsset(authoring);
            return;
        }

        levelBatchIndex = Mathf.Clamp(levelBatchIndex, 0, managers.Count - 1);
        TriTerrainBatchManager batchManager = managers[levelBatchIndex];
        if (!batchManager || !batchManager.batchAsset)
        {
            SaveSelectedTerrainAsset(authoring);
            return;
        }

        SaveSelectedTerrainToBatch(authoring, batchManager);
    }

    bool CreateAndAssignExportAsset(TriContourTerrainAuthoring authoring)
    {
        if (!authoring)
            return false;
        if (authoring.exportAsset)
            return true;

        string defaultName = string.IsNullOrWhiteSpace(authoring.gameObject.name)
            ? "TriContourTerrain"
            : authoring.gameObject.name;
        string assetPath = EditorUtility.SaveFilePanelInProject(
            TriVoxelEditorUiConfig.Text("Create Terrain Asset", "\u521b\u5efa\u5730\u5f62\u8d44\u6e90"),
            defaultName,
            "asset",
            TriVoxelEditorUiConfig.Text("Choose where to save the new TriContourTerrainAsset.", "\u9009\u62e9\u65b0\u7684 TriContourTerrainAsset \u7684\u4fdd\u5b58\u4f4d\u7f6e\u3002"));
        if (string.IsNullOrEmpty(assetPath))
        {
            SetTerrainPageMessage(
                TriVoxelEditorUiConfig.Text("Terrain asset creation was cancelled.", "\u5df2\u53d6\u6d88\u521b\u5efa\u5730\u5f62\u8d44\u6e90\u3002"),
                MessageType.None);
            return false;
        }

        TriContourTerrainAsset asset = ScriptableObject.CreateInstance<TriContourTerrainAsset>();
        AssetDatabase.CreateAsset(asset, assetPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        TriEditorObjectUtility.ExecuteUndoableAction(authoring, "Assign Export Asset", () =>
        {
            authoring.exportAsset = asset;
        });

        SetTerrainPageMessage(
            TriVoxelEditorUiConfig.Text(
                $"Created and assigned export asset: {asset.name}.",
                $"\u5df2\u521b\u5efa\u5e76\u7ed1\u5b9a\u5bfc\u51fa\u8d44\u6e90\uff1a{asset.name}\u3002"),
            MessageType.Info);
        return true;
    }

    void EnsureTerrainInBatch(TriContourTerrainAuthoring authoring, TriTerrainBatchManager batchManager, TriTerrainBatchAsset batchAsset)
    {
        if (batchAsset.entries == null)
            batchAsset.entries = new List<TriTerrainBatchEntry>();

        int existingIndex = FindBatchEntryIndex(batchAsset.entries, authoring);
        TriTerrainBatchEntry entry;
        if (existingIndex >= 0)
        {
            entry = batchAsset.entries[existingIndex];
        }
        else
        {
            entry = new TriTerrainBatchEntry
            {
                id = BuildDefaultBatchEntryId(batchAsset.entries, authoring)
            };
            batchAsset.entries.Add(entry);
        }

        ApplyTerrainToBatchEntry(authoring, batchManager, entry);
    }

    int FindBatchEntryIndex(List<TriTerrainBatchEntry> entries, TriContourTerrainAuthoring authoring)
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

    string BuildDefaultBatchEntryId(List<TriTerrainBatchEntry> entries, TriContourTerrainAuthoring authoring)
    {
        string baseId = authoring ? TriTerrainBatchEditorUtility.NormalizeText(authoring.gameObject.name) : "terrain";
        if (string.IsNullOrEmpty(baseId))
            baseId = "terrain";

        HashSet<string> usedIds = TriTerrainBatchEditorUtility.BuildUsedIdSet(entries);
        return TriTerrainBatchEditorUtility.MakeUniqueId(baseId, usedIds);
    }

    void ApplyTerrainToBatchEntry(TriContourTerrainAuthoring authoring, TriTerrainBatchManager batchManager, TriTerrainBatchEntry entry)
    {
        Transform root = batchManager && batchManager.terrainRoot ? batchManager.terrainRoot : (batchManager ? batchManager.transform : null);
        Transform current = authoring.transform;

        entry.terrainAsset = authoring.exportAsset;
        entry.localPosition = root ? root.InverseTransformPoint(current.position) : current.position;
        entry.localEulerAngles = root ? (Quaternion.Inverse(root.rotation) * current.rotation).eulerAngles : current.eulerAngles;
        entry.localScale = ComputeRelativeScale(root, current);
        MeshRenderer renderer = authoring.GetComponent<MeshRenderer>();
        if (renderer && renderer.sharedMaterial)
            entry.materialOverride = renderer.sharedMaterial;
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

    void SetTerrainPageMessage(string message, MessageType messageType)
    {
        terrainPageMessage = message;
        terrainPageMessageType = messageType;
        Repaint();
    }

    void DrawRulesConfigContext()
    {
        TriContourTerrainAuthoring authoring = GetSelectedAuthoring();
        if (authoring)
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Source Terrain", "\u6e90\u5730\u5f62"), authoring.gameObject.name, EditorStyles.miniLabel);
        else
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Source Terrain", "\u6e90\u5730\u5f62"), TriVoxelEditorUiConfig.Text("No terrain selected (using fallback lookup)", "\u672a\u9009\u4e2d\u5730\u5f62\uff08\u4f7f\u7528\u56de\u9000\u67e5\u627e\uff09"), EditorStyles.miniLabel);
    }

    void DrawUsedMaterialIdsSummary()
    {
        TriContourTerrainAuthoring authoring = GetSelectedAuthoring();
        if (!authoring)
            return;

        List<int> usedIds = CollectUsedMaterialIds(authoring);
        if (usedIds.Count <= 0)
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Used materialIds", "\u5df2\u4f7f\u7528\u7684 materialIds"), TriVoxelEditorUiConfig.Text("None", "\u65e0"), EditorStyles.miniLabel);
            return;
        }

        EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Used materialIds", "\u5df2\u4f7f\u7528\u7684 materialIds"), string.Join(", ", usedIds), EditorStyles.miniLabel);
    }

    void DrawMaterialProfileSummary(TriDestructionConfig config)
    {
        if (!config || config.materialProfiles == null || config.materialProfiles.Length <= 0)
            return;

        List<int> usedIds = GetSelectedAuthoring() ? CollectUsedMaterialIds(GetSelectedAuthoring()) : null;
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Profile Summary", "\u914d\u7f6e\u6982\u8981"), EditorStyles.miniBoldLabel);
            for (int i = 0; i < config.materialProfiles.Length; i++)
            {
                TriMaterialProfile profile = config.materialProfiles[i];
                bool isUsed = usedIds != null && usedIds.Contains(i);
                string usedMarker = isUsed ? TriVoxelEditorUiConfig.Text(" [Used]", " [\u5df2\u4f7f\u7528]") : string.Empty;
                string label = $"[{i}] {GetMaterialProfileDisplayName(profile, i)}{usedMarker}";
                EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField(
                    $"{TriVoxelEditorUiConfig.Text("Diggable", "\u53ef\u6316\u6398")}: {profile.diggable}  |  " +
                    $"{TriVoxelEditorUiConfig.Text("Explosive", "\u53ef\u7206\u7834")}: {profile.explosionDestructible}  |  " +
                    $"{TriVoxelEditorUiConfig.Text("Blast", "\u7206\u7834")}: {profile.blastResistance:0.##}  |  " +
                    $"{TriVoxelEditorUiConfig.Text("Dig", "\u6316\u6398")}: {profile.digResistance:0.##}",
                    EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.LabelField(
                    $"{TriVoxelEditorUiConfig.Text("Damage", "\u4f24\u5bb3")}: {profile.damageMultiplier:0.##}  |  " +
                    $"{TriVoxelEditorUiConfig.Text("Stress", "\u5e94\u529b")}: {profile.stressConductivity:0.##}  |  " +
                    $"{TriVoxelEditorUiConfig.Text("Edge", "\u8fb9")}: {profile.edgeStrengthMultiplier:0.##}  |  " +
                    $"{TriVoxelEditorUiConfig.Text("Anchor", "\u951a\u5b9a")}: {profile.anchorOverride}",
                    EditorStyles.wordWrappedMiniLabel);
                if (i < config.materialProfiles.Length - 1)
                    EditorGUILayout.Space(2f);
            }
        }
    }

    void DrawQuickEditUsedProfiles(TriDestructionConfig config)
    {
        if (!config || config.materialProfiles == null || config.materialProfiles.Length <= 0)
            return;

        List<int> usedIds = GetSelectedAuthoring() ? CollectUsedMaterialIds(GetSelectedAuthoring()) : null;
        if (usedIds == null || usedIds.Count <= 0)
            return;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Quick Edit Used Profiles", "\u5feb\u901f\u7f16\u8f91\u5df2\u4f7f\u7528\u914d\u7f6e"), EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(
                TriVoxelEditorUiConfig.Text(
                    "Edit only the materialIds currently used by the selected terrain.",
                    "\u53ea\u7f16\u8f91\u5f53\u524d\u9009\u4e2d\u5730\u5f62\u6b63\u5728\u4f7f\u7528\u7684 materialIds\u3002"),
                EditorStyles.wordWrappedMiniLabel);

            for (int i = 0; i < usedIds.Count; i++)
            {
                int materialId = usedIds[i];
                if (materialId < 0 || materialId >= config.materialProfiles.Length)
                    continue;

                TriMaterialProfile profile = config.materialProfiles[materialId];
                EditorGUILayout.Space(2f);
                EditorGUILayout.LabelField($"{TriVoxelEditorUiConfig.Text("materialId", "materialId")} {materialId}: {GetMaterialProfileDisplayName(profile, materialId)}", EditorStyles.miniBoldLabel);

                EditorGUI.BeginChangeCheck();
                bool newDiggable = EditorGUILayout.Toggle(TriVoxelEditorUiConfig.Text("Diggable", "\u53ef\u6316\u6398"), profile.diggable);
                bool newExplosive = EditorGUILayout.Toggle(TriVoxelEditorUiConfig.Text("Explosion Destructible", "\u53ef\u7206\u7834"), profile.explosionDestructible);
                float newBlast = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Blast Resistance", "\u7206\u7834\u6297\u6027"), profile.blastResistance);
                float newDig = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Dig Resistance", "\u6316\u6398\u6297\u6027"), profile.digResistance);
                float newDamage = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Damage Multiplier", "\u4f24\u5bb3\u500d\u7387"), profile.damageMultiplier);
                float newStress = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Stress Conductivity", "\u5e94\u529b\u4f20\u5bfc"), profile.stressConductivity);
                float newEdge = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Edge Strength Multiplier", "\u8fb9\u5f3a\u5ea6\u500d\u7387"), profile.edgeStrengthMultiplier);

                if (EditorGUI.EndChangeCheck())
                {
                    int capturedMaterialId = materialId;
                    TriEditorObjectUtility.ExecuteUndoableAction(config, "Edit Material Profile", () =>
                    {
                        TriMaterialProfile updated = config.materialProfiles[capturedMaterialId];
                        updated.diggable = newDiggable;
                        updated.explosionDestructible = newExplosive;
                        updated.blastResistance = Mathf.Max(0f, newBlast);
                        updated.digResistance = Mathf.Max(0f, newDig);
                        updated.damageMultiplier = Mathf.Max(0f, newDamage);
                        updated.stressConductivity = Mathf.Max(0f, newStress);
                        updated.edgeStrengthMultiplier = Mathf.Max(0f, newEdge);
                        config.materialProfiles[capturedMaterialId] = updated;
                    }, true);
                }
            }
        }
    }

    static string GetMaterialProfileDisplayName(TriMaterialProfile profile, int index)
    {
        if (!string.IsNullOrEmpty(profile.name))
            return profile.name;
        return TriVoxelEditorUiConfig.Text($"Material {index}", $"\u6750\u8d28 {index}");
    }

    List<int> CollectUsedMaterialIds(TriContourTerrainAuthoring authoring)
    {
        List<int> usedIds = new List<int>();
        if (!authoring)
            return usedIds;

        int triangleCount = authoring.TriangleMaterialCount;
        for (int i = 0; i < triangleCount; i++)
        {
            int materialId = authoring.GetTriangleMaterialId(i);
            if (!usedIds.Contains(materialId))
                usedIds.Add(materialId);
        }

        usedIds.Sort();
        return usedIds;
    }

    void DrawPresentationConfigContext()
    {
        TriContourTerrainAuthoring authoring = GetSelectedAuthoring();
        if (authoring)
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Source Terrain", "\u6e90\u5730\u5f62"), authoring.gameObject.name, EditorStyles.miniLabel);
        else
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Source Terrain", "\u6e90\u5730\u5f62"), TriVoxelEditorUiConfig.Text("No terrain selected", "\u672a\u9009\u4e2d\u5730\u5f62"), EditorStyles.miniLabel);
    }

    void DrawPresentationSummary(TriGameplayPresentationConfig config)
    {
        if (!config)
            return;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Dig", "\u6316\u6398"), EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Enabled", "\u542f\u7528")}: {config.enableLeftClickDig}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Range", "\u8303\u56f4")}: {config.digRange:0.##}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Hold", "\u6309\u4f4f")}: {config.digHoldInterval:0.##}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Cone", "\u6247\u5f62")}: {config.digConeAngle:0.#}",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Auto Find", "\u81ea\u52a8\u67e5\u627e")}: {config.autoFindDigReferenceByTag}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Tag", "\u6807\u7b7e")}: {config.digReferenceTag}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Cone Selection", "\u6247\u5f62\u9009\u62e9")}: {config.digUseConeSelection}",
                EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Preview", "\u9884\u89c8"), EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Dig Preview", "\u6316\u6398\u9884\u89c8")}: {config.showDigPreview}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Toggle", "\u5f00\u5173")}: {config.allowDigPreviewToggle} ({config.digPreviewToggleKey})",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Explosion Preview", "\u7206\u70b8\u9884\u89c8")}: {config.showExplosionPreview}",
                EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Camera Shake", "\u955c\u5934\u6296\u52a8"), EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Enabled", "\u542f\u7528")}: {config.enableCameraShake}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Frequency", "\u9891\u7387")}: {config.cameraShakeFrequency:0.##}",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Dig Amp/Duration", "\u6316\u6398\u5f3a\u5ea6/\u65f6\u957f")}: {config.digShakeAmplitude:0.###} / {config.digShakeDuration:0.###}",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Explosion Amp/Duration", "\u7206\u70b8\u5f3a\u5ea6/\u65f6\u957f")}: {config.explosionShakeBaseAmplitude:0.###} / {config.explosionShakeDuration:0.###}",
                EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Player Support 2D", "\u73a9\u5bb6\u652f\u6491 2D"), EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Generate", "\u751f\u6210")}: {config.generatePlayerSupportCollider}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Update After Fracture", "\u7834\u88c2\u540e\u66f4\u65b0")}: {config.updatePlayerSupportAfterFracture}",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(
                $"{TriVoxelEditorUiConfig.Text("Support Layer", "\u652f\u6491\u5c42")}: {config.supportLayerName}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Player Layer", "\u73a9\u5bb6\u5c42")}: {config.playerLayerName}  |  " +
                $"{TriVoxelEditorUiConfig.Text("Projectile Layer", "\u6295\u5c04\u7269\u5c42")}: {config.projectileLayerName}",
                EditorStyles.wordWrappedMiniLabel);
        }
    }

    void DrawPresentationQuickEdit(TriGameplayPresentationConfig config)
    {
        if (!config)
            return;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(TriVoxelEditorUiConfig.Text("Quick Edit", "\u5feb\u901f\u7f16\u8f91"), EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(
                TriVoxelEditorUiConfig.Text(
                    "Adjust the most commonly toggled presentation options without leaving the hub.",
                    "\u65e0\u9700\u79bb\u5f00 Hub\uff0c\u5373\u53ef\u8c03\u6574\u6700\u5e38\u7528\u7684\u8868\u73b0\u5f00\u5173\u548c\u53c2\u6570\u3002"),
                EditorStyles.wordWrappedMiniLabel);

            EditorGUI.BeginChangeCheck();
            bool newShowDigPreview = EditorGUILayout.Toggle(TriVoxelEditorUiConfig.Text("Show Dig Preview", "\u663e\u793a\u6316\u6398\u9884\u89c8"), config.showDigPreview);
            bool newShowExplosionPreview = EditorGUILayout.Toggle(TriVoxelEditorUiConfig.Text("Show Explosion Preview", "\u663e\u793a\u7206\u70b8\u9884\u89c8"), config.showExplosionPreview);
            bool newEnableCameraShake = EditorGUILayout.Toggle(TriVoxelEditorUiConfig.Text("Enable Camera Shake", "\u542f\u7528\u955c\u5934\u6296\u52a8"), config.enableCameraShake);
            bool newGenerateSupport = EditorGUILayout.Toggle(TriVoxelEditorUiConfig.Text("Generate Player Support", "\u751f\u6210\u73a9\u5bb6\u652f\u6491"), config.generatePlayerSupportCollider);
            bool newUpdateSupport = EditorGUILayout.Toggle(TriVoxelEditorUiConfig.Text("Update Support After Fracture", "\u7834\u88c2\u540e\u66f4\u65b0\u652f\u6491"), config.updatePlayerSupportAfterFracture);
            float newDigRange = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Dig Range", "\u6316\u6398\u8303\u56f4"), config.digRange);
            float newDigHold = EditorGUILayout.FloatField(TriVoxelEditorUiConfig.Text("Dig Hold Interval", "\u6316\u6398\u6309\u4f4f\u95f4\u9694"), config.digHoldInterval);

            if (EditorGUI.EndChangeCheck())
            {
                TriEditorObjectUtility.ExecuteUndoableAction(config, "Edit Presentation Config", () =>
                {
                    config.showDigPreview = newShowDigPreview;
                    config.showExplosionPreview = newShowExplosionPreview;
                    config.enableCameraShake = newEnableCameraShake;
                    config.generatePlayerSupportCollider = newGenerateSupport;
                    config.updatePlayerSupportAfterFracture = newUpdateSupport;
                    config.digRange = Mathf.Max(0.01f, newDigRange);
                    config.digHoldInterval = Mathf.Max(0.01f, newDigHold);
                }, true);
            }
        }
    }
}
