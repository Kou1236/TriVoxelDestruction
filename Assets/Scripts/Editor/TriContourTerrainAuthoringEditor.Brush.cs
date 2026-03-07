using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    public partial class TriContourTerrainAuthoringEditor
    {
        void HandleMaterialBrush(Transform tr, float z)
        {
            Event e = Event.current;
            if (e == null)
                return;

            HandleBrushMaterialIdShortcut(e);
            HandleBrushToolModeShortcut(e);
            if (brushStrokeActive && (e.rawType == EventType.MouseUp || e.type == EventType.MouseUp))
            {
                EndBrushUndoGroup();
                brushStrokeActive = false;
            }
            if (brushStrokeActive && authoring.materialBrushToolMode != TriMaterialBrushToolMode.Circle)
            {
                EndBrushUndoGroup();
                brushStrokeActive = false;
            }

            bool hasWorld = TryGetMouseWorldOnPlane(tr, z, e.mousePosition, out Vector3 world);
            if (hasWorld && IsEyedropperEvent(e))
            {
                HandleEyedropperAtWorld(world, e);
                return;
            }

            switch (authoring.materialBrushToolMode)
            {
                case TriMaterialBrushToolMode.Box:
                    HandleBoxSelectionBrush(tr, e);
                    break;
                case TriMaterialBrushToolMode.Lasso:
                    HandleLassoSelectionBrush(tr, e);
                    break;
                case TriMaterialBrushToolMode.FloodFill:
                    if (hasWorld)
                        HandleFloodFillBrush(tr, world, e);
                    break;
                case TriMaterialBrushToolMode.Circle:
                default:
                    if (hasWorld)
                        HandleCircleBrush(tr, world, e);
                    break;
            }
        }

        void HandleCircleBrush(Transform tr, Vector3 world, Event e)
        {
            int previewMaterialId = ResolveTargetMaterialId(e);
            DrawBrushPreview(tr, world, previewMaterialId);

            if (e.alt || e.control || e.command || e.button != 0)
                return;

            if (e.type == EventType.MouseDown)
            {
                BeginBrushUndoGroup(previewMaterialId == 0 ? "Erase Triangle Material Stroke" : "Paint Triangle Material Stroke");
                ApplyCircleBrushPaint(world, previewMaterialId);
                brushStrokeActive = true;
                e.Use();
                SceneView.RepaintAll();
                return;
            }

            if (e.type == EventType.MouseDrag && brushStrokeActive)
            {
                ApplyCircleBrushPaint(world, previewMaterialId);
                e.Use();
                SceneView.RepaintAll();
                return;
            }

            if (e.type == EventType.MouseUp && brushStrokeActive)
            {
                EndBrushUndoGroup();
                brushStrokeActive = false;
                e.Use();
                SceneView.RepaintAll();
            }
        }

        void ApplyCircleBrushPaint(Vector3 world, int targetMaterialId)
        {
            int changed = authoring.PaintMaterialAtWorld(
                world,
                Mathf.Max(0.01f, authoring.materialBrushRadius),
                Mathf.Max(0, targetMaterialId),
                true);
            if (changed > 0)
                MarkAuthoringDirty();
        }

        void HandleFloodFillBrush(Transform tr, Vector3 world, Event e)
        {
            DrawFloodFillPreview(tr, world);

            if (e.type != EventType.MouseDown || e.button != 0)
                return;
            if (e.alt || e.control || e.command)
                return;

            if (!authoring.TryPickNearestTriangleMaterialAtWorld(world, out _, out int seedTriId))
                return;

            int targetMaterialId = ResolveTargetMaterialId(e);
            BeginBrushUndoGroup(targetMaterialId == 0 ? "Flood Fill Erase Material" : "Flood Fill Material");
            int changed = authoring.FloodFillMaterialFromTriangle(seedTriId, targetMaterialId, authoring.floodFillMatchSeedMaterial);
            EndBrushUndoGroup();

            if (changed > 0)
                MarkAuthoringDirty();

            e.Use();
            SceneView.RepaintAll();
        }

        void DrawFloodFillPreview(Transform tr, Vector3 world)
        {
            if (!authoring.TryPickNearestTriangleMaterialAtWorld(world, out _, out int triId))
                return;
            if (!authoring.TryGetCurrentMeshData(out Vector3[] verts, out int[] tris))
                return;

            DrawTriangleWire(tr, verts, tris, triId, Color.white, 3f);
        }
    }
}