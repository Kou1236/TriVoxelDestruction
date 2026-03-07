using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    public partial class TriContourTerrainAuthoringEditor
    {
        static bool IsEyedropperEvent(Event e)
        {
            return e.type == EventType.MouseDown &&
                   e.button == 0 &&
                   e.alt &&
                   !e.shift &&
                   !e.control &&
                   !e.command;
        }

        void HandleEyedropperAtWorld(Vector3 world, Event e)
        {
            if (authoring.TryPickNearestTriangleMaterialAtWorld(world, out int pickedMaterialId, out _) &&
                pickedMaterialId != authoring.brushMaterialId)
            {
                Undo.RecordObject(authoring, "Pick Triangle Material");
                authoring.brushMaterialId = Mathf.Max(0, pickedMaterialId);
                MarkAuthoringDirty();
            }

            e.Use();
            SceneView.RepaintAll();
        }

        void HandleBrushToolModeShortcut(Event e)
        {
            if (e.type != EventType.KeyDown || e.alt || e.control || e.command)
                return;

            TriMaterialBrushToolMode mode;
            switch (e.keyCode)
            {
                case KeyCode.C:
                    mode = TriMaterialBrushToolMode.Circle;
                    break;
                case KeyCode.X:
                    mode = TriMaterialBrushToolMode.Box;
                    break;
                case KeyCode.L:
                    mode = TriMaterialBrushToolMode.Lasso;
                    break;
                case KeyCode.G:
                    mode = TriMaterialBrushToolMode.FloodFill;
                    break;
                default:
                    return;
            }

            if (authoring.materialBrushToolMode == mode)
                return;

            Undo.RecordObject(authoring, "Change Brush Tool Mode");
            authoring.materialBrushToolMode = mode;
            MarkAuthoringDirty();
            e.Use();
            SceneView.RepaintAll();
        }

        void HandleBrushMaterialIdShortcut(Event e)
        {
            if (e.type != EventType.KeyDown || e.alt || e.control || e.command)
                return;

            if (!TryMapBrushShortcutToMaterialId(e.keyCode, out int materialId))
                return;

            if (materialId != authoring.brushMaterialId)
            {
                Undo.RecordObject(authoring, "Change Brush Material ID");
                authoring.brushMaterialId = materialId;
                MarkAuthoringDirty();
            }

            e.Use();
            SceneView.RepaintAll();
        }

        static bool TryMapBrushShortcutToMaterialId(KeyCode key, out int materialId)
        {
            materialId = -1;
            switch (key)
            {
                case KeyCode.Alpha1:
                case KeyCode.Keypad1: materialId = 1; return true;
                case KeyCode.Alpha2:
                case KeyCode.Keypad2: materialId = 2; return true;
                case KeyCode.Alpha3:
                case KeyCode.Keypad3: materialId = 3; return true;
                case KeyCode.Alpha4:
                case KeyCode.Keypad4: materialId = 4; return true;
                case KeyCode.Alpha5:
                case KeyCode.Keypad5: materialId = 5; return true;
                case KeyCode.Alpha6:
                case KeyCode.Keypad6: materialId = 6; return true;
                case KeyCode.Alpha7:
                case KeyCode.Keypad7: materialId = 7; return true;
                case KeyCode.Alpha8:
                case KeyCode.Keypad8: materialId = 8; return true;
                case KeyCode.Alpha9:
                case KeyCode.Keypad9: materialId = 9; return true;
                default:
                    return false;
            }
        }

        int ResolveTargetMaterialId(Event e)
        {
            bool erasing = e != null && e.shift && !e.alt && !e.control && !e.command;
            return erasing ? 0 : Mathf.Max(0, authoring.brushMaterialId);
        }

        void ResetBrushTransientState()
        {
            if (brushStrokeActive)
            {
                EndBrushUndoGroup();
                brushStrokeActive = false;
            }

            boxSelectionActive = false;
            lassoSelectionActive = false;
            lassoPointsGui.Clear();
        }

        void BeginBrushUndoGroup(string actionName)
        {
            Undo.IncrementCurrentGroup();
            brushUndoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(actionName);
            Undo.RecordObject(authoring, actionName);
        }

        void EndBrushUndoGroup()
        {
            if (brushUndoGroup < 0)
                return;

            Undo.CollapseUndoOperations(brushUndoGroup);
            brushUndoGroup = -1;
        }
    }
}