using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TriTerrainBatchManager))]
public class TriTerrainBatchManagerEditor : Editor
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
        List<TriContourTerrainLoader> selectedLoaders = GatherSelectedTerrainLoaders();
        List<TriContourTerrainLoader> rootLoaders = GatherRootTerrainLoaders(manager);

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

    static void DrawPreviewSection(string title, TriTerrainBatchManager manager, List<TriContourTerrainLoader> loaders)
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
            TriContourTerrainLoader loader = loaders[i];
            TriTerrainBatchEntry previewEntry = BuildEntry(loader, referenceRoot, i);
            string finalId = TriTerrainBatchEditorUtility.MakeUniqueId(previewEntry.id, previewIds);
            string assetName = previewEntry.terrainAsset ? previewEntry.terrainAsset.name : "(missing)";
            EditorGUILayout.LabelField($"{finalId}  <-  {loader.name} [{assetName}]");
        }

        if (loaders.Count > PreviewRowLimit)
            EditorGUILayout.LabelField($"... +{loaders.Count - PreviewRowLimit} more");
    }

    static void DrawPreviewStats(TriTerrainBatchManager manager, List<TriContourTerrainLoader> loaders, Transform referenceRoot)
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

    static CollectionPreviewStats BuildPreviewStats(TriTerrainBatchManager manager, List<TriContourTerrainLoader> loaders, Transform referenceRoot)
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
            TriTerrainBatchEntry previewEntry = BuildEntry(loaders[i], referenceRoot, i);
            string rawId = string.IsNullOrWhiteSpace(previewEntry.id) ? $"terrain_{i}" : previewEntry.id.Trim();
            if (!seenIds.Add(rawId))
                stats.appendIdConflictsBeforeUniquify++;
        }

        return stats;
    }

    static List<TriContourTerrainLoader> GatherSelectedTerrainLoaders()
    {
        GameObject[] selectedObjects = Selection.gameObjects;
        List<TriContourTerrainLoader> results = new List<TriContourTerrainLoader>(selectedObjects.Length);
        HashSet<int> seen = new HashSet<int>();

        for (int i = 0; i < selectedObjects.Length; i++)
        {
            GameObject selected = selectedObjects[i];
            if (!selected || !selected.scene.IsValid())
                continue;

            TriContourTerrainLoader[] loaders = selected.GetComponentsInChildren<TriContourTerrainLoader>(true);
            for (int j = 0; j < loaders.Length; j++)
            {
                TriContourTerrainLoader loader = loaders[j];
                if (!loader || !loader.terrainAsset)
                    continue;

                int id = loader.gameObject.GetInstanceID();
                if (!seen.Add(id))
                    continue;

                results.Add(loader);
            }
        }

        return results;
    }

    static List<TriContourTerrainLoader> GatherRootTerrainLoaders(TriTerrainBatchManager manager)
    {
        if (!manager)
            return new List<TriContourTerrainLoader>();

        Transform root = manager.terrainRoot ? manager.terrainRoot : manager.transform;
        if (!root)
            return new List<TriContourTerrainLoader>();

        TriContourTerrainLoader[] loaders = root.GetComponentsInChildren<TriContourTerrainLoader>(true);
        List<TriContourTerrainLoader> results = new List<TriContourTerrainLoader>(loaders.Length);
        for (int i = 0; i < loaders.Length; i++)
        {
            TriContourTerrainLoader loader = loaders[i];
            if (!loader || !loader.terrainAsset)
                continue;

            results.Add(loader);
        }

        return results;
    }

    static void ApplyCollectedEntries(TriTerrainBatchManager manager, List<TriContourTerrainLoader> loaders, bool append)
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
                TriContourTerrainLoader loader = loaders[i];
                TriTerrainBatchEntry entry = BuildEntry(loader, referenceRoot, batchAsset.entries.Count);
                entry.id = TriTerrainBatchEditorUtility.MakeUniqueId(entry.id, usedIds);
                batchAsset.entries.Add(entry);
            }
        }, true);
    }

    static TriTerrainBatchEntry BuildEntry(TriContourTerrainLoader loader, Transform referenceRoot, int fallbackIndex)
    {
        Transform source = loader.transform;

        TriTerrainBatchEntry entry = new TriTerrainBatchEntry();
        entry.id = BuildDefaultId(source, fallbackIndex);
        entry.terrainAsset = loader.terrainAsset;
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
