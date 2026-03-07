using UnityEngine;

namespace TriVoxel.Runtime.Application.Presentation
{
    public sealed class TriDigPreviewPresenter
    {
        const string PreviewObjectName = "DigPreviewLine";

        LineRenderer lineRenderer;
        Material previewMaterial;

        public bool Enabled { get; private set; } = true;

        public void Prime(Transform owner)
        {
            if (!owner)
                return;

            EnsureLine(owner);
            Clear();
        }

        public void SetEnabled(bool enabled)
        {
            Enabled = enabled;
            if (!enabled)
                Clear();
        }

        public void ToggleEnabled()
        {
            SetEnabled(!Enabled);
        }

        public void Show(
            Transform owner,
            TriVoxelMeshContext context,
            int triangleId,
            float lineWidth,
            Color color,
            float depthOffset)
        {
            if (!Enabled || !owner || context == null || context.cells == null || context.vertices == null || triangleId < 0)
            {
                Clear();
                return;
            }

            EnsureLine(owner);
            if (!lineRenderer || triangleId >= context.cells.Length)
            {
                Clear();
                return;
            }

            TriangleCell cell = context.cells[triangleId];
            if (cell == null || !cell.alive)
            {
                Clear();
                return;
            }

            Vector3 offset = owner.forward * depthOffset;
            Vector3 a = owner.TransformPoint(context.vertices[cell.v0]) + offset;
            Vector3 b = owner.TransformPoint(context.vertices[cell.v1]) + offset;
            Vector3 c = owner.TransformPoint(context.vertices[cell.v2]) + offset;

            lineRenderer.startWidth = lineWidth;
            lineRenderer.endWidth = lineWidth;
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            lineRenderer.positionCount = 4;
            lineRenderer.SetPosition(0, a);
            lineRenderer.SetPosition(1, b);
            lineRenderer.SetPosition(2, c);
            lineRenderer.SetPosition(3, a);
            lineRenderer.enabled = true;
        }

        public void Clear()
        {
            if (lineRenderer)
                lineRenderer.enabled = false;
        }

        public void Dispose()
        {
            if (previewMaterial)
                DestroyRuntimeObject(previewMaterial);

            previewMaterial = null;
            lineRenderer = null;
        }

        void EnsureLine(Transform owner)
        {
            if (lineRenderer)
                return;

            Transform child = owner.Find(PreviewObjectName);
            GameObject go = child ? child.gameObject : new GameObject(PreviewObjectName);
            if (!child)
                go.transform.SetParent(owner, false);

            lineRenderer = go.GetComponent<LineRenderer>();
            if (!lineRenderer)
                lineRenderer = go.AddComponent<LineRenderer>();

            Shader shader = Shader.Find("Sprites/Default");
            if (!shader)
                shader = Shader.Find("Unlit/Color");
            if (shader && !previewMaterial)
                previewMaterial = new Material(shader);
            if (previewMaterial)
                lineRenderer.material = previewMaterial;

            lineRenderer.useWorldSpace = true;
            lineRenderer.loop = false;
            lineRenderer.positionCount = 4;
            lineRenderer.numCornerVertices = 2;
            lineRenderer.numCapVertices = 2;
            lineRenderer.sortingOrder = 5000;
            lineRenderer.enabled = false;
        }

        static void DestroyRuntimeObject(Object obj)
        {
            if (!obj)
                return;

            if (UnityEngine.Application.isPlaying)
                Object.Destroy(obj);
            else
                Object.DestroyImmediate(obj);
        }
    }
}
