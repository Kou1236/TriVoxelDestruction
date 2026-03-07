using System.Collections.Generic;
using NUnit.Framework;
using TriVoxel.Runtime;
using UnityEngine;

namespace TriVoxel.Tests.EditMode
{
    public class TriExplosionPreviewPredictionServiceTests
    {
        [Test]
        public void BuildPreviewTriangles_DetachedChunkMode_DoesNotColorWholeChunkForMinorDamage()
        {
            RunMinorDamagePreviewTest(detachedChunkMode: true, expectedCount: 0);
        }

        [Test]
        public void BuildPreviewTriangles_RegularMode_ColorsWholeFloatingChunkForMinorDamage()
        {
            RunMinorDamagePreviewTest(detachedChunkMode: false, expectedCount: 2);
        }

        static void RunMinorDamagePreviewTest(bool detachedChunkMode, int expectedCount)
        {
            GameObject owner = null;
            GameObject previewOrigin = null;
            try
            {
                owner = new GameObject("DetachedPreviewChunk");
                MeshFilter meshFilter = owner.AddComponent<MeshFilter>();
                TriVoxelMeshContext context = owner.AddComponent<TriVoxelMeshContext>();
                Mesh mesh = new Mesh
                {
                    vertices = new[]
                    {
                        new Vector3(0f, 0f, 0f),
                        new Vector3(1f, 0f, 0f),
                        new Vector3(0f, 1f, 0f),
                        new Vector3(1f, 1f, 0f),
                    },
                    triangles = new[] { 0, 1, 2, 2, 1, 3 }
                };
                mesh.RecalculateBounds();
                mesh.RecalculateNormals();
                meshFilter.sharedMesh = mesh;
                context.InitializeFromMesh();

                for (int i = 0; i < context.cells.Length; i++)
                    context.cells[i].anchored = false;

                previewOrigin = new GameObject("ExplosionOrigin");
                previewOrigin.transform.position = owner.transform.TransformPoint(new Vector3(0.2f, 0.2f, 0f));

                TriStressPropagationService stressService = new TriStressPropagationService
                {
                    useStressPropagation = false
                };
                TriExplosionPreviewPredictionService service = new TriExplosionPreviewPredictionService();
                List<int> results = new List<int>();

                service.BuildPreviewTriangles(
                    context,
                    owner.transform,
                    stressService,
                    previewOrigin.transform.position,
                    0.35f,
                    0.6f,
                    1f,
                    detachedChunkMode,
                    results);

                Assert.That(results.Count, Is.EqualTo(expectedCount));
            }
            finally
            {
                if (previewOrigin)
                    Object.DestroyImmediate(previewOrigin);
                if (owner)
                    Object.DestroyImmediate(owner);
            }
        } 
    }
}
