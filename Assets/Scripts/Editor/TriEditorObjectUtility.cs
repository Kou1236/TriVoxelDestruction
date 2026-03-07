using System;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    static class TriEditorObjectUtility
    {
        public static void ExecuteUndoableAction(UnityEngine.Object target, string undoName, Action action, bool saveAssets = false)
        {
            if (!target || action == null)
                return;

            Undo.RecordObject(target, undoName);
            action();
            MarkDirty(target, saveAssets);
        }

        public static void MarkDirty(UnityEngine.Object target, bool saveAssets = false)
        {
            if (!target)
                return;

            EditorUtility.SetDirty(target);
            if (saveAssets)
                AssetDatabase.SaveAssets();
        }

        public static bool ValidateOrShowDialog(bool isValid, string title, string message)
        {
            if (isValid)
                return true;

            EditorUtility.DisplayDialog(title, message, "OK");
            return false;
        }
    }
}