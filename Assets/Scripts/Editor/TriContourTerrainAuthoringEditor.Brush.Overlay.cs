using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    public partial class TriContourTerrainAuthoringEditor
    {
        void DrawMaterialOverlay(Transform tr)
        {
            if (!authoring.showMaterialOverlayInScene)
                return;
            if (!authoring.TryGetCurrentMeshData(out Vector3[] verts, out int[] tris))
                return;

            float alpha = Mathf.Clamp01(authoring.materialOverlayAlpha);
            if (alpha <= 0.0001f)
                return;

            Vector3 depthOffset = tr.forward * authoring.materialBrushPreviewDepthOffset;
            int triCount = tris.Length / 3;

            for (int triId = 0; triId < triCount; triId++)
            {
                int baseIdx = triId * 3;
                if (baseIdx + 2 >= tris.Length)
                    continue;

                int i0 = tris[baseIdx];
                int i1 = tris[baseIdx + 1];
                int i2 = tris[baseIdx + 2];
                if (i0 < 0 || i1 < 0 || i2 < 0 || i0 >= verts.Length || i1 >= verts.Length || i2 >= verts.Length)
                    continue;

                int matId = authoring.GetTriangleMaterialId(triId);
                Color fill = authoring.ResolveMaterialColor(matId);
                fill.a = alpha;

                Vector3 a = tr.TransformPoint(verts[i0]) + depthOffset;
                Vector3 b = tr.TransformPoint(verts[i1]) + depthOffset;
                Vector3 c = tr.TransformPoint(verts[i2]) + depthOffset;

                Handles.color = fill;
                Handles.DrawAAConvexPolygon(a, b, c);

                if (authoring.materialBrushShowIdLabels)
                {
                    Handles.color = Color.white;
                    Handles.Label((a + b + c) / 3f, matId.ToString());
                }
            }
        }
    }
}