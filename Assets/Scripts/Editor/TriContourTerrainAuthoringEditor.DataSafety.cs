using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    public partial class TriContourTerrainAuthoringEditor
    {
        void DrawMaterialDataSafetyTools()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Material Data Safety", EditorStyles.boldLabel);

            bool hasDuplicate = authoring.HasDuplicatePaletteIdsOnExportAsset(out int duplicateCount);
            if (hasDuplicate)
            {
                EditorGUILayout.HelpBox(
                    $"Palette has duplicate materialId entries: {duplicateCount}.",
                    MessageType.Warning);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Normalize Local Material IDs"))
                {
                    Undo.RecordObject(authoring, "Normalize Local Material IDs");
                    bool changed = authoring.NormalizeLocalTriangleMaterialLengthToMesh();
                    if (changed)
                        EditorUtility.SetDirty(authoring);
                    SceneView.RepaintAll();
                }

                using (new EditorGUI.DisabledScope(authoring.exportAsset == null))
                {
                    if (GUILayout.Button("Fix Palette Duplicates"))
                    {
                        Undo.RecordObject(authoring.exportAsset, "Fix Palette Duplicates");
                        int removed = authoring.RemoveDuplicatePaletteEntriesOnExportAsset();
                        if (removed > 0)
                            EditorUtility.SetDirty(authoring.exportAsset);
                        SceneView.RepaintAll();
                    }
                }
            }

            using (new EditorGUI.DisabledScope(authoring.exportAsset == null))
            {
                if (GUILayout.Button("Auto Fill Missing Palette IDs"))
                {
                    Undo.RecordObject(authoring.exportAsset, "Auto Fill Missing Palette IDs");
                    int added = authoring.AutoFillMissingPaletteIdsOnExportAsset();
                    if (added > 0)
                        EditorUtility.SetDirty(authoring.exportAsset);
                    SceneView.RepaintAll();
                }
            }
        }
    }
}