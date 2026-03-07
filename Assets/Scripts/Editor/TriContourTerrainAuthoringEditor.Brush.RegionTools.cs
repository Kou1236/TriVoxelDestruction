using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    public partial class TriContourTerrainAuthoringEditor
    {
        void HandleBoxSelectionBrush(Transform tr, Event e)
        {
            if (e.isMouse && e.button != 0)
                return;
            if (e.isMouse && (e.alt || e.control || e.command))
                return;

            float minDrag = Mathf.Max(2f, authoring.regionBrushMinDragPixels);
            if (e.type == EventType.MouseDown)
            {
                boxSelectionActive = true;
                boxStartGui = e.mousePosition;
                boxCurrentGui = e.mousePosition;
                boxTargetMaterialId = ResolveTargetMaterialId(e);
                e.Use();
                SceneView.RepaintAll();
                return;
            }

            if (!boxSelectionActive)
                return;

            if (e.type == EventType.MouseDrag)
            {
                boxCurrentGui = e.mousePosition;
                e.Use();
                SceneView.RepaintAll();
                return;
            }

            if (e.type == EventType.Repaint)
            {
                DrawBoxSelectionPreview(tr, boxStartGui, boxCurrentGui, boxTargetMaterialId);
                return;
            }

            if (e.type == EventType.MouseUp)
            {
                Rect rect = BuildGuiRect(boxStartGui, boxCurrentGui);
                if (rect.size.sqrMagnitude >= minDrag * minDrag)
                    ApplyRegionMaterial(rect, null, boxTargetMaterialId);

                boxSelectionActive = false;
                e.Use();
                SceneView.RepaintAll();
            }
        }

        void HandleLassoSelectionBrush(Transform tr, Event e)
        {
            if (e.isMouse && e.button != 0)
                return;
            if (e.isMouse && (e.alt || e.control || e.command))
                return;

            if (e.type == EventType.MouseDown)
            {
                lassoSelectionActive = true;
                lassoTargetMaterialId = ResolveTargetMaterialId(e);
                lassoPointsGui.Clear();
                lassoPointsGui.Add(e.mousePosition);
                e.Use();
                SceneView.RepaintAll();
                return;
            }

            if (!lassoSelectionActive)
                return;

            if (e.type == EventType.MouseDrag)
            {
                Vector2 p = e.mousePosition;
                if (lassoPointsGui.Count == 0 || Vector2.Distance(lassoPointsGui[lassoPointsGui.Count - 1], p) > 2f)
                    lassoPointsGui.Add(p);
                e.Use();
                SceneView.RepaintAll();
                return;
            }

            if (e.type == EventType.Repaint)
            {
                DrawLassoSelectionPreview(tr, lassoPointsGui, lassoTargetMaterialId);
                return;
            }

            if (e.type == EventType.MouseUp)
            {
                if (lassoPointsGui.Count >= 3)
                    ApplyRegionMaterial(new Rect(), lassoPointsGui, lassoTargetMaterialId);

                lassoSelectionActive = false;
                lassoPointsGui.Clear();
                e.Use();
                SceneView.RepaintAll();
            }
        }

        void ApplyRegionMaterial(Rect rectGui, List<Vector2> lassoGui, int targetMaterialId)
        {
            CollectTrianglesInScreenRegion(authoring.transform, rectGui, lassoGui, regionPreviewTriangles);
            if (regionPreviewTriangles.Count <= 0)
                return;

            BeginBrushUndoGroup(targetMaterialId == 0 ? "Erase Triangle Material Region" : "Paint Triangle Material Region");
            int changed = authoring.PaintMaterialByTriangleIds(regionPreviewTriangles, targetMaterialId);
            EndBrushUndoGroup();

            if (changed > 0)
                MarkAuthoringDirty();
        }

        void CollectTrianglesInScreenRegion(Transform tr, Rect rectGui, List<Vector2> lassoGui, List<int> results)
        {
            results.Clear();
            if (!authoring.TryGetCurrentMeshData(out Vector3[] verts, out int[] tris))
                return;

            int triCount = tris.Length / 3;
            bool useRect = lassoGui == null || lassoGui.Count < 3;
            for (int triId = 0; triId < triCount; triId++)
            {
                int baseIdx = triId * 3;
                int i0 = tris[baseIdx];
                int i1 = tris[baseIdx + 1];
                int i2 = tris[baseIdx + 2];
                if (i0 < 0 || i1 < 0 || i2 < 0 || i0 >= verts.Length || i1 >= verts.Length || i2 >= verts.Length)
                    continue;

                Vector3 worldCenter = tr.TransformPoint((verts[i0] + verts[i1] + verts[i2]) / 3f);
                Vector2 gui = HandleUtility.WorldToGUIPoint(worldCenter);
                bool inside = useRect ? rectGui.Contains(gui) : IsPointInsidePolygon(gui, lassoGui);
                if (inside)
                    results.Add(triId);
            }
        }

        static Rect BuildGuiRect(Vector2 a, Vector2 b)
        {
            float xMin = Mathf.Min(a.x, b.x);
            float xMax = Mathf.Max(a.x, b.x);
            float yMin = Mathf.Min(a.y, b.y);
            float yMax = Mathf.Max(a.y, b.y);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        static bool IsPointInsidePolygon(Vector2 p, List<Vector2> polygon)
        {
            if (polygon == null || polygon.Count < 3)
                return false;

            bool inside = false;
            int j = polygon.Count - 1;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 pi = polygon[i];
                Vector2 pj = polygon[j];
                float denom = pj.y - pi.y;
                if (Mathf.Abs(denom) < 0.00001f)
                    denom = denom >= 0f ? 0.00001f : -0.00001f;
                bool intersect = ((pi.y > p.y) != (pj.y > p.y))
                                 && (p.x < (pj.x - pi.x) * (p.y - pi.y) / denom + pi.x);
                if (intersect)
                    inside = !inside;
                j = i;
            }

            return inside;
        }
    }
}