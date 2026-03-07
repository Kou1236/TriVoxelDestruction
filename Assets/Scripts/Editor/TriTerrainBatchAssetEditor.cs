using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;
using TriVoxel.Runtime.Application.Streaming;

namespace TriVoxel.Editor
{
    [CustomEditor(typeof(TriTerrainBatchAsset))]
    public class TriTerrainBatchAssetEditor : UnityEditor.Editor
    {
        const int IssueRowLimit = 5;
        int focusedEntryIndex = -1;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();

            TriTerrainBatchAsset batchAsset = (TriTerrainBatchAsset)target;

            if (focusedEntryIndex >= 0)
            {
                EditorGUILayout.HelpBox(
                    $"Focused entry index: {focusedEntryIndex}. The entries array has been expanded for quick inspection.",
                    MessageType.Info);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Batch Validation", EditorStyles.boldLabel);

            List<string> duplicateIds = TriTerrainBatchEditorUtility.FindDuplicateIds(batchAsset.entries);
            int emptySlots = TriTerrainBatchEditorUtility.CountEmptyEntries(batchAsset.entries);

            EditorGUILayout.LabelField("Entries", batchAsset.Count.ToString());
            EditorGUILayout.LabelField("Empty Slots", emptySlots.ToString());
            EditorGUILayout.LabelField("Duplicate Ids", duplicateIds.Count.ToString());

            if (duplicateIds.Count > 0)
            {
                EditorGUILayout.HelpBox(
                    "Duplicate ids detected: " + string.Join(", ", duplicateIds),
                    MessageType.Warning);
            }

            DrawIssueDetails(batchAsset, duplicateIds);
            DrawSceneLinkSection(batchAsset);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Batch Tools", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(batchAsset.entries == null || batchAsset.entries.Count == 0))
            {
                if (GUILayout.Button("Clean Empty Entries"))
                    CleanEmptyEntries(batchAsset);

                if (GUILayout.Button("Sort By Group Then Id"))
                    SortEntries(batchAsset);

                if (GUILayout.Button("Normalize Duplicate Ids"))
                    NormalizeDuplicateIds(batchAsset);
            }
        }

        void DrawIssueDetails(TriTerrainBatchAsset batchAsset, List<string> duplicateIds)
        {
            List<int> emptyIndices = TriTerrainBatchEditorUtility.CollectEmptyEntryIndices(batchAsset.entries, IssueRowLimit);
            if (emptyIndices.Count > 0)
            {
                EditorGUILayout.HelpBox(
                    "Empty or missing terrain asset entries at indices: " + string.Join(", ", emptyIndices),
                    MessageType.Warning);
            }

            List<TriTerrainBatchEditorUtility.DuplicateEntryInfo> duplicateEntries =
                TriTerrainBatchEditorUtility.CollectDuplicateEntryInfos(batchAsset.entries, IssueRowLimit);
            if (duplicateEntries.Count > 0)
            {
                EditorGUILayout.Space(2f);
                EditorGUILayout.LabelField("Duplicate Entry Details", EditorStyles.miniBoldLabel);
                for (int i = 0; i < duplicateEntries.Count; i++)
                    DrawDuplicateEntryRow(duplicateEntries[i]);

                int hiddenCount = TriTerrainBatchEditorUtility.CountDuplicateEntries(batchAsset.entries) - duplicateEntries.Count;
                if (hiddenCount > 0)
                    EditorGUILayout.LabelField($"... +{hiddenCount} more duplicate entries");
            }

            if (duplicateIds != null && duplicateIds.Count > IssueRowLimit)
                EditorGUILayout.LabelField($"... +{duplicateIds.Count - IssueRowLimit} more duplicate ids");
        }

        void DrawDuplicateEntryRow(TriTerrainBatchEditorUtility.DuplicateEntryInfo info)
        {
            string assetName = info.terrainAsset ? info.terrainAsset.name : "(missing asset)";
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"#{info.index}  id={info.id}  [{assetName}]", GUILayout.MinWidth(180f));
                if (GUILayout.Button("Reveal", GUILayout.Width(70f)))
                    RevealEntryIndex(info.index);
                using (new EditorGUI.DisabledScope(!info.terrainAsset))
                {
                    if (GUILayout.Button("Ping Asset", GUILayout.Width(80f)) && info.terrainAsset)
                        EditorGUIUtility.PingObject(info.terrainAsset);
                }
            }
        }

        void RevealEntryIndex(int index)
        {
            focusedEntryIndex = index;

            serializedObject.Update();
            SerializedProperty entriesProp = serializedObject.FindProperty("entries");
            if (entriesProp != null && entriesProp.isArray && index >= 0 && index < entriesProp.arraySize)
            {
                entriesProp.isExpanded = true;
                SerializedProperty elementProp = entriesProp.GetArrayElementAtIndex(index);
                if (elementProp != null)
                    elementProp.isExpanded = true;
            }

            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorGUIUtility.PingObject(target);
            Repaint();
        }

        static void DrawSceneLinkSection(TriTerrainBatchAsset batchAsset)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Scene Links", EditorStyles.boldLabel);

            List<MonoBehaviour> matches = TriTerrainBatchSceneLookupUtility.FindMatchingSceneTerrains(batchAsset);
            EditorGUILayout.LabelField("Matching Scene Terrains", matches.Count.ToString());

            if (matches.Count <= 0)
            {
                EditorGUILayout.HelpBox("No matching scene terrains found for this batch asset in currently loaded scenes.", MessageType.Info);
                return;
            }

            int rowCount = Mathf.Min(matches.Count, IssueRowLimit);
            for (int i = 0; i < rowCount; i++)
            {
                MonoBehaviour loaderComponent = matches[i];
                ITriTerrainRuntimeLoader loader = loaderComponent as ITriTerrainRuntimeLoader;
                string assetName = loader != null && loader.TerrainAssetObject ? loader.TerrainAssetObject.name : "(missing)";
                EditorGUILayout.LabelField($"{loaderComponent.name} [{assetName}]");
            }
            if (matches.Count > IssueRowLimit)
                EditorGUILayout.LabelField($"... +{matches.Count - IssueRowLimit} more");

            if (GUILayout.Button("Select Matching Scene Terrains"))
                TriTerrainBatchSceneLookupUtility.SelectLoaders(matches);
        }

        static void CleanEmptyEntries(TriTerrainBatchAsset batchAsset)
        {
            TriEditorObjectUtility.ExecuteUndoableAction(batchAsset, "Clean Empty Terrain Batch Entries", () =>
            {
                if (batchAsset.entries == null)
                    batchAsset.entries = new List<TriTerrainBatchEntry>();
                else
                    batchAsset.entries.RemoveAll(entry => !TriTerrainAssetUtility.HasTerrainAsset(entry));
            }, true);
        }

        static void SortEntries(TriTerrainBatchAsset batchAsset)
        {
            TriEditorObjectUtility.ExecuteUndoableAction(batchAsset, "Sort Terrain Batch Entries", () =>
            {
                if (batchAsset.entries == null)
                    batchAsset.entries = new List<TriTerrainBatchEntry>();

                batchAsset.entries.Sort(TriTerrainBatchEditorUtility.CompareEntries);
            }, true);
        }

        static void NormalizeDuplicateIds(TriTerrainBatchAsset batchAsset)
        {
            TriEditorObjectUtility.ExecuteUndoableAction(batchAsset, "Normalize Terrain Batch Ids", () =>
            {
                if (batchAsset.entries == null)
                    batchAsset.entries = new List<TriTerrainBatchEntry>();

                HashSet<string> usedIds = new HashSet<string>();
                for (int i = 0; i < batchAsset.entries.Count; i++)
                {
                    TriTerrainBatchEntry entry = batchAsset.entries[i];
                    if (entry == null)
                        continue;

                    string baseId = string.IsNullOrWhiteSpace(entry.id)
                        ? TriTerrainBatchEditorUtility.BuildFallbackId(entry, i)
                        : entry.id.Trim();
                    entry.id = TriTerrainBatchEditorUtility.MakeUniqueId(baseId, usedIds);
                }
            }, true);
        }
    }
}
