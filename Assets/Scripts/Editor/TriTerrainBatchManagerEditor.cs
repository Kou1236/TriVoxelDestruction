using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    [CustomEditor(typeof(TriTerrainBatchManager))]
    public class TriTerrainBatchManagerEditor : UnityEditor.Editor
    {
        const int PreviewRowLimit = 5;

        struct CollectionPreviewStats
        {
            public int currentCount;
            public int incomingCount;
            public int replaceOverwriteCount;
            public int appendProjectedCount;
            public int appendIdConflictsBeforeUniquify;
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            TriTerrainBatchManager manager = (TriTerrainBatchManager)target;
            List<MonoBehaviour> selectedLoaders = GatherSelectedTerrainLoaders();
            List<MonoBehaviour> rootLoaders = GatherRootTerrainLoaders(manager);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Batch Tools", EditorStyles.boldLabel);

            EditorGUILayout.LabelField("Collectable In Selection", selectedLoaders.Count.ToString());
            EditorGUILayout.LabelField("Collectable Under Root", rootLoaders.Count.ToString());

            DrawPreviewSection("Selection Preview", manager, selectedLoaders);
            DrawPreviewSection("Root Preview", manager, rootLoaders);

            using (new EditorGUI.DisabledScope(selectedLoaders.Count <= 0))
            {
                if (GUILayout.Button("Ping Selection Sources"))
                    TriTerrainBatchSceneLookupUtility.SelectLoaders(selectedLoaders);
            }

            using (new EditorGUI.DisabledScope(rootLoaders.Count <= 0))
            {
                if (GUILayout.Button("Ping Root Sources"))
                    TriTerrainBatchSceneLookupUtility.SelectLoaders(rootLoaders);
            }

            if (!manager.batchAsset)
            {
                EditorGUILayout.HelpBox("Assign a batchAsset before collecting scene terrains.", MessageType.Info);
                return;
            }

            using (new EditorGUI.DisabledScope(selectedLoaders.Count <= 0))
            {
                if (GUILayout.Button("Replace From Selected"))
                    ApplyCollectedEntries(manager, selectedLoaders, false);

                if (GUILayout.Button("Append From Selected"))
                    ApplyCollectedEntries(manager, selectedLoaders, true);
            }

            using (new EditorGUI.DisabledScope(rootLoaders.Count <= 0))
            {
                if (GUILayout.Button("Replace From Root"))
                    ApplyCollectedEntries(manager, rootLoaders, false);

                if (GUILayout.Button("Append From Root"))
                    ApplyCollectedEntries(manager, rootLoaders, true);
            }
        }

        static void DrawPreviewSection(string title, TriTerrainBatchManager manager, List<MonoBehaviour> loaders)
        {
            EditorGUILayout.Space(2f);
            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);

            if (loaders == null || loaders.Count == 0)
            {
                EditorGUILayout.LabelField("(none)");
                return;
            }

            Transform referenceRoot = manager && manager.terrainRoot ? manager.terrainRoot : (manager ? manager.transform : null);
            DrawPreviewStats(manager, loaders, referenceRoot);

            HashSet<string> previewIds = new HashSet<string>();
            int rowCount = Mathf.Min(loaders.Count, PreviewRowLimit);
            for (int i = 0; i < rowCount; i++)
            {
                MonoBehaviour loaderComponent = loaders[i];
                ITriTerrainRuntimeLoader loader = loaderComponent as ITriTerrainRuntimeLoader;
                TriTerrainBatchEntry previewEntry = BuildEntry(loaderComponent, loader, referenceRoot, i);
                string finalId = TriTerrainBatchEditorUtility.MakeUniqueId(previewEntry.id, previewIds);
                string assetName = previewEntry.TerrainAssetName;
                EditorGUILayout.LabelField($"{finalId}  <-  {loaderComponent.name} [{assetName}]");
            }

            if (loaders.Count > PreviewRowLimit)
                EditorGUILayout.LabelField($"... +{loaders.Count - PreviewRowLimit} more");
        }

        static void DrawPreviewStats(TriTerrainBatchManager manager, List<MonoBehaviour> loaders, Transform referenceRoot)
        {
            CollectionPreviewStats stats = BuildPreviewStats(manager, loaders, referenceRoot);
            EditorGUILayout.LabelField(
                $"Replace: overwrite {stats.replaceOverwriteCount}, result {stats.incomingCount}");
            EditorGUILayout.LabelField(
                $"Append: add {stats.incomingCount}, projected total {stats.appendProjectedCount}");

            if (stats.appendIdConflictsBeforeUniquify > 0)
            {
                EditorGUILayout.HelpBox(
                    $"Append would cause {stats.appendIdConflictsBeforeUniquify} raw id conflict(s) before uniquify.",
                    MessageType.Warning);
            }
        }

        static CollectionPreviewStats BuildPreviewStats(TriTerrainBatchManager manager, List<MonoBehaviour> loaders, Transform referenceRoot)
        {
            CollectionPreviewStats stats = new CollectionPreviewStats();
            stats.incomingCount = loaders != null ? loaders.Count : 0;
            stats.currentCount = manager && manager.batchAsset ? manager.batchAsset.Count : 0;
            stats.replaceOverwriteCount = stats.currentCount;
            stats.appendProjectedCount = stats.currentCount + stats.incomingCount;

            HashSet<string> seenIds = new HashSet<string>();
            if (manager && manager.batchAsset && manager.batchAsset.entries != null)
            {
                seenIds = TriTerrainBatchEditorUtility.BuildUsedIdSet(manager.batchAsset.entries);
            }

            for (int i = 0; loaders != null && i < loaders.Count; i++)
            {
                MonoBehaviour loaderComponent = loaders[i];
                ITriTerrainRuntimeLoader loader = loaderComponent as ITriTerrainRuntimeLoader;
                TriTerrainBatchEntry previewEntry = BuildEntry(loaderComponent, loader, referenceRoot, i);
                string rawId = string.IsNullOrWhiteSpace(previewEntry.id) ? $"terrain_{i}" : previewEntry.id.Trim();
                if (!seenIds.Add(rawId))
                    stats.appendIdConflictsBeforeUniquify++;
            }

            return stats;
        }

        static List<MonoBehaviour> GatherSelectedTerrainLoaders()
        {
            GameObject[] selectedObjects = Selection.gameObjects;
            List<MonoBehaviour> results = new List<MonoBehaviour>(selectedObjects.Length);
            HashSet<int> seen = new HashSet<int>();

            for (int i = 0; i < selectedObjects.Length; i++)
            {
                GameObject selected = selectedObjects[i];
                if (!selected || !selected.scene.IsValid())
                    continue;

                MonoBehaviour[] loaders = selected.GetComponentsInChildren<MonoBehaviour>(true);
                for (int j = 0; j < loaders.Length; j++)
                {
                    MonoBehaviour loaderComponent = loaders[j];
                    if (!loaderComponent || !(loaderComponent is ITriTerrainRuntimeLoader loader) || !loader.TerrainAssetObject)
                        continue;

                    int id = loaderComponent.gameObject.GetInstanceID();
                    if (!seen.Add(id))
                        continue;

                    results.Add(loaderComponent);
                }
            }

            return results;
        }

        static List<MonoBehaviour> GatherRootTerrainLoaders(TriTerrainBatchManager manager)
        {
            if (!manager)
                return new List<MonoBehaviour>();

            Transform root = manager.terrainRoot ? manager.terrainRoot : manager.transform;
            if (!root)
                return new List<MonoBehaviour>();

            MonoBehaviour[] loaders = root.GetComponentsInChildren<MonoBehaviour>(true);
            List<MonoBehaviour> results = new List<MonoBehaviour>(loaders.Length);
            for (int i = 0; i < loaders.Length; i++)
            {
                MonoBehaviour loaderComponent = loaders[i];
                if (!loaderComponent || !(loaderComponent is ITriTerrainRuntimeLoader loader) || !loader.TerrainAssetObject)
                    continue;

                results.Add(loaderComponent);
            }

            return results;
        }

        static void ApplyCollectedEntries(TriTerrainBatchManager manager, List<MonoBehaviour> loaders, bool append)
        {
            if (loaders == null || loaders.Count == 0)
            {
                Debug.LogWarning("[TriTerrainBatchManagerEditor] No valid terrains available for collection.");
                return;
            }

            TriTerrainBatchAsset batchAsset = manager.batchAsset;
            string undoLabel = append ? "Append Terrain Batch Entries" : "Replace Terrain Batch Entries";
            TriEditorObjectUtility.ExecuteUndoableAction(batchAsset, undoLabel, () =>
            {
                if (!append || batchAsset.entries == null)
                    batchAsset.entries = new List<TriTerrainBatchEntry>(loaders.Count);

                Transform referenceRoot = manager.terrainRoot ? manager.terrainRoot : manager.transform;
                HashSet<string> usedIds = TriTerrainBatchEditorUtility.BuildUsedIdSet(batchAsset.entries);
                for (int i = 0; i < loaders.Count; i++)
                {
                    MonoBehaviour loaderComponent = loaders[i];
                    ITriTerrainRuntimeLoader loader = loaderComponent as ITriTerrainRuntimeLoader;
                    TriTerrainBatchEntry entry = BuildEntry(loaderComponent, loader, referenceRoot, batchAsset.entries.Count);
                    entry.id = TriTerrainBatchEditorUtility.MakeUniqueId(entry.id, usedIds);
                    batchAsset.entries.Add(entry);
                }
            }, true);
        }

        static TriTerrainBatchEntry BuildEntry(MonoBehaviour loaderComponent, ITriTerrainRuntimeLoader loader, Transform referenceRoot, int fallbackIndex)
        {
            Transform source = loaderComponent.transform;

            TriTerrainBatchEntry entry = new TriTerrainBatchEntry();
            entry.id = BuildDefaultId(source, fallbackIndex);
            entry.TerrainAssetObject = loader != null ? loader.TerrainAssetObject : null;
            entry.localPosition = referenceRoot ? referenceRoot.InverseTransformPoint(source.position) : source.position;
            entry.localEulerAngles = referenceRoot
                ? (Quaternion.Inverse(referenceRoot.rotation) * source.rotation).eulerAngles
                : source.rotation.eulerAngles;
            entry.localScale = referenceRoot ? ComputeRelativeScale(referenceRoot, source) : source.lossyScale;
            entry.activeOnLoad = source.gameObject.activeSelf;

            MeshRenderer renderer = source.GetComponent<MeshRenderer>();
            if (renderer)
                entry.materialOverride = renderer.sharedMaterial;

            return entry;
        }

        static string BuildDefaultId(Transform source, int fallbackIndex)
        {
            if (source && !string.IsNullOrWhiteSpace(source.name))
                return source.name.Trim();

            return $"terrain_{fallbackIndex}";
        }

        static Vector3 ComputeRelativeScale(Transform referenceRoot, Transform source)
        {
            Vector3 rootScale = referenceRoot ? referenceRoot.lossyScale : Vector3.one;
            Vector3 sourceScale = source ? source.lossyScale : Vector3.one;
            return new Vector3(
                SafeDivide(sourceScale.x, rootScale.x),
                SafeDivide(sourceScale.y, rootScale.y),
                SafeDivide(sourceScale.z, rootScale.z));
        }

        static float SafeDivide(float value, float divisor)
        {
            return Mathf.Abs(divisor) > 0.0001f ? value / divisor : value;
        }
    }
}
