using System.Collections.Generic;
using NUnit.Framework;
using TriVoxel.Runtime;
using TriVoxel.Runtime.Application.Destruction;
using UnityEngine;

namespace TriVoxel.Tests.EditMode
{
    public class TriCollapseChunkGeometryBuilderTests
    {
        [Test]
        public void TryBuild_BuildsDetachedMeshAndColliderPaths()
        {
            GameObject owner = new GameObject("CollapseChunkOwner");
            Mesh sourceMesh = null;
            Mesh runtimeMesh = null;
            try
            {
                owner.transform.position = new Vector3(2f, 3f, 0f);
                TriVoxelMeshContext context = owner.AddComponent<TriVoxelMeshContext>();
                context.vertices = new[]
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(1f, 0f, 0f),
                    new Vector3(0f, 1f, 0f),
                };
                context.cells = new[]
                {
                    new TriangleCell
                    {
                        v0 = 0,
                        v1 = 1,
                        v2 = 2,
                        alive = true,
                    }
                };

                sourceMesh = new Mesh
                {
                    vertices = context.vertices,
                    triangles = new[] { 0, 1, 2 },
                    uv = new[]
                    {
                        new Vector2(0f, 0f),
                        new Vector2(1f, 0f),
                        new Vector2(0f, 1f),
                    }
                };

                bool built = TriCollapseChunkGeometryBuilder.TryBuild(
                    owner.transform,
                    context,
                    sourceMesh,
                    new[] { 0 },
                    out TriCollapseChunkGeometry geometry);

                Assert.That(built, Is.True);
                Assert.That(geometry.Area, Is.EqualTo(0.5f).Within(0.0001f));
                Assert.That(geometry.LocalVertices.Length, Is.EqualTo(3));
                Assert.That(geometry.LocalTriangles.Length, Is.EqualTo(3));
                Assert.That(geometry.WorldCenter.x, Is.EqualTo(2f + (1f / 3f)).Within(0.0001f));
                Assert.That(geometry.WorldCenter.y, Is.EqualTo(3f + (1f / 3f)).Within(0.0001f));
                Assert.That(geometry.Mesh, Is.Not.Null);

                runtimeMesh = geometry.Mesh;
                var colliderPaths = new List<Vector2[]>();
                bool builtCollider = TriCollapseChunkGeometryBuilder.TryBuildColliderPaths(
                    geometry.LocalVertices,
                    geometry.LocalTriangles,
                    colliderPaths);

                Assert.That(builtCollider, Is.True);
                Assert.That(colliderPaths.Count, Is.EqualTo(1));
                Assert.That(colliderPaths[0].Length, Is.EqualTo(3));
            }
            finally
            {
                if (runtimeMesh)
                    Object.DestroyImmediate(runtimeMesh);
                if (sourceMesh)
                    Object.DestroyImmediate(sourceMesh);
                Object.DestroyImmediate(owner);
            }
        }
    }
}
