using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    public partial class TriContourTerrainAuthoringEditor
    {
        void DrawBrushPreview(Transform tr, Vector3 worldCenter, int previewMaterialId)
        {
            float radius = Mathf.Max(0.01f, authoring.materialBrushRadius);
            Color color = authoring.ResolveMaterialColor(Mathf.Max(0, previewMaterialId));
            color.a = 0.95f;
            Handles.color = color;
            Handles.DrawWireDisc(worldCenter, tr.forward, radius);

            authoring.CollectTrianglesInBrushWorld(worldCenter, radius, brushPreviewTriangles, true);
            if (brushPreviewTriangles.Count <= 0 || !authoring.TryGetCurrentMeshData(out Vector3[] verts, out int[] tris))
                return;

            Vector3 depthOffset = tr.forward * authoring.materialBrushPreviewDepthOffset;
            for (int i = 0; i < brushPreviewTriangles.Count; i++)
            {
                int triId = brushPreviewTriangles[i];
                int baseIdx = triId * 3;
                if (baseIdx + 2 >= tris.Length)
                    continue;

                int i0 = tris[baseIdx];
                int i1 = tris[baseIdx + 1];
                int i2 = tris[baseIdx + 2];
                if (i0 < 0 || i1 < 0 || i2 < 0 || i0 >= verts.Length || i1 >= verts.Length || i2 >= verts.Length)
                    continue;

                Vector3 a = tr.TransformPoint(verts[i0]) + depthOffset;
                Vector3 b = tr.TransformPoint(verts[i1]) + depthOffset;
                Vector3 c = tr.TransformPoint(verts[i2]) + depthOffset;
                Handles.DrawAAPolyLine(2f, a, b, c, a);

                if (authoring.materialBrushShowIdLabels)
                {
                    int matId = authoring.GetTriangleMaterialId(triId);
                    Handles.Label((a + b + c) / 3f, matId.ToString());
                }
            }
        }

        void DrawTriangleWire(Transform tr, Vector3[] verts, int[] tris, int triId, Color color, float thickness)
        {
            int baseIdx = triId * 3;
            if (baseIdx + 2 >= tris.Length)
                return;

            int i0 = tris[baseIdx];
            int i1 = tris[baseIdx + 1];
            int i2 = tris[baseIdx + 2];
            if (i0 < 0 || i1 < 0 || i2 < 0 || i0 >= verts.Length || i1 >= verts.Length || i2 >= verts.Length)
                return;

            Vector3 depthOffset = tr.forward * authoring.materialBrushPreviewDepthOffset;
            Vector3 a = tr.TransformPoint(verts[i0]) + depthOffset;
            Vector3 b = tr.TransformPoint(verts[i1]) + depthOffset;
            Vector3 c = tr.TransformPoint(verts[i2]) + depthOffset;
            Handles.color = color;
            Handles.DrawAAPolyLine(thickness, a, b, c, a);
        }

        void DrawBoxSelectionPreview(Transform tr, Vector2 startGui, Vector2 currentGui, int targetMaterialId)
        {
            Rect rect = BuildGuiRect(startGui, currentGui);
            if (rect.width <= 0f || rect.height <= 0f)
                return;

            Handles.BeginGUI();
            Color c = authoring.ResolveMaterialColor(targetMaterialId);
            c.a = 0.16f;
            EditorGUI.DrawRect(rect, c);
            Handles.color = new Color(c.r, c.g, c.b, 0.95f);
            Handles.DrawAAPolyLine(2f, new Vector3(rect.xMin, rect.yMin), new Vector3(rect.xMax, rect.yMin), new Vector3(rect.xMax, rect.yMax), new Vector3(rect.xMin, rect.yMax), new Vector3(rect.xMin, rect.yMin));
            Handles.EndGUI();

            CollectTrianglesInScreenRegion(tr, rect, null, regionPreviewTriangles);
            DrawTrianglePreviewById(tr, regionPreviewTriangles, targetMaterialId);
        }

        void DrawLassoSelectionPreview(Transform tr, List<Vector2> lassoGui, int targetMaterialId)
        {
            if (lassoGui == null || lassoGui.Count < 2)
                return;

            Handles.BeginGUI();
            Color c = authoring.ResolveMaterialColor(targetMaterialId);
            c.a = 0.1f;
            Handles.color = c;
            Vector3[] guiPoints = new Vector3[lassoGui.Count + 1];
            for (int i = 0; i < lassoGui.Count; i++)
                guiPoints[i] = lassoGui[i];
            guiPoints[guiPoints.Length - 1] = guiPoints[0];

            Handles.color = new Color(c.r, c.g, c.b, 0.95f);
            Handles.DrawAAPolyLine(2f, guiPoints);
            Handles.EndGUI();

            if (lassoGui.Count >= 3)
            {
                CollectTrianglesInScreenRegion(tr, default, lassoGui, regionPreviewTriangles);
                DrawTrianglePreviewById(tr, regionPreviewTriangles, targetMaterialId);
            }
        }

        void DrawTrianglePreviewById(Transform tr, List<int> triIds, int targetMaterialId)
        {
            if (triIds == null || triIds.Count == 0)
                return;
            if (!authoring.TryGetCurrentMeshData(out Vector3[] verts, out int[] tris))
                return;

            Color c = authoring.ResolveMaterialColor(targetMaterialId);
            c.a = 0.95f;
            for (int i = 0; i < triIds.Count; i++)
                DrawTriangleWire(tr, verts, tris, triIds[i], c, 2.5f);
        }
    }
}