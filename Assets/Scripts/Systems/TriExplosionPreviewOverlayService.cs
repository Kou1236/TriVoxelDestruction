using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TriVoxel.Runtime
{
    public sealed class TriExplosionPreviewOverlayService : IDisposable
    {
        const string OverlayObjectName = "ExplosionPreviewOverlay";

        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private Mesh overlayMesh;
        private Material overlayMaterial;
        private readonly List<Vector3> vertexBuffer = new List<Vector3>(1024);
        private readonly List<int> indexBuffer = new List<int>(1024);

        public void Prime(Transform owner)
        {
            if (!owner)
                return;

            EnsureRenderer(owner);
            if (meshRenderer)
                meshRenderer.enabled = false;
        }

        public void Show(
            Transform owner,
            TriVoxelMeshContext context,
            IList<int> triangleIds,
            float depthOffset,
            Color color)
        {
            if (owner == null || context == null || context.cells == null || context.vertices == null ||
                triangleIds == null || triangleIds.Count == 0)
            {
                Clear();
                return;
            }

            EnsureRenderer(owner);
            if (!meshFilter || !meshRenderer || !overlayMesh)
                return;

            if (overlayMaterial)
                overlayMaterial.color = color;

            int triCount = triangleIds.Count;
            if (triCount <= 0)
            {
                Clear();
                return;
            }

            vertexBuffer.Clear();
            indexBuffer.Clear();
            Vector3 localOffset = new Vector3(0f, 0f, depthOffset);

            for (int i = 0; i < triCount; i++)
            {
                int triId = triangleIds[i];
                if (triId < 0 || triId >= context.cells.Length)
                    continue;

                TriangleCell c = context.cells[triId];
                if (c.v0 < 0 || c.v1 < 0 || c.v2 < 0 ||
                    c.v0 >= context.vertices.Length || c.v1 >= context.vertices.Length || c.v2 >= context.vertices.Length)
                    continue;

                int vBase = vertexBuffer.Count;
                vertexBuffer.Add(context.vertices[c.v0] + localOffset);
                vertexBuffer.Add(context.vertices[c.v1] + localOffset);
                vertexBuffer.Add(context.vertices[c.v2] + localOffset);
                indexBuffer.Add(vBase + 0);
                indexBuffer.Add(vBase + 1);
                indexBuffer.Add(vBase + 2);
            }

            if (indexBuffer.Count == 0)
            {
                Clear();
                return;
            }

            overlayMesh.Clear();
            overlayMesh.SetVertices(vertexBuffer);
            overlayMesh.SetIndices(indexBuffer, MeshTopology.Triangles, 0, false);
            overlayMesh.RecalculateBounds();
            meshFilter.sharedMesh = overlayMesh;
            meshRenderer.enabled = true;
        }

        public void Clear()
        {
            if (!meshRenderer)
                return;

            meshRenderer.enabled = false;
            if (overlayMesh)
                overlayMesh.Clear();
        }

        public void Dispose()
        {
            if (overlayMaterial)
                UnityEngine.Object.Destroy(overlayMaterial);
            overlayMaterial = null;

            if (overlayMesh)
                UnityEngine.Object.Destroy(overlayMesh);
            overlayMesh = null;

            meshFilter = null;
            meshRenderer = null;
        }

        void EnsureRenderer(Transform owner)
        {
            if (meshFilter && meshRenderer && overlayMesh)
                return;

            Transform child = owner.Find(OverlayObjectName);
            GameObject go;
            if (child)
            {
                go = child.gameObject;
            }
            else
            {
                go = new GameObject(OverlayObjectName);
                go.transform.SetParent(owner, false);
            }

            meshFilter = go.GetComponent<MeshFilter>();
            if (!meshFilter)
                meshFilter = go.AddComponent<MeshFilter>();

            meshRenderer = go.GetComponent<MeshRenderer>();
            if (!meshRenderer)
                meshRenderer = go.AddComponent<MeshRenderer>();

            if (!overlayMesh)
            {
                overlayMesh = new Mesh();
                overlayMesh.name = "ExplosionPreviewMesh";
            }
            meshFilter.sharedMesh = overlayMesh;

            Shader shader = Shader.Find("Sprites/Default");
            if (!shader)
                shader = Shader.Find("Unlit/Color");
            if (shader && !overlayMaterial)
                overlayMaterial = new Material(shader);
            if (overlayMaterial)
                meshRenderer.sharedMaterial = overlayMaterial;

            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            meshRenderer.enabled = false;
        }
    }
}