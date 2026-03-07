using NUnit.Framework;
using TriVoxel.Runtime;
using TriVoxel.Runtime.Application.Presentation;
using UnityEngine;

namespace TriVoxel.Tests.EditMode
{
    public class TriDigPreviewPresenterTests
    {
        [Test]
        public void Show_CreatesAndEnablesLineRenderer()
        {
            GameObject owner = new GameObject("PreviewOwner");
            try
            {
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

                TriDigPreviewPresenter presenter = new TriDigPreviewPresenter();
                presenter.Prime(owner.transform);
                presenter.Show(owner.transform, context, 0, 0.1f, Color.yellow, -0.01f);

                LineRenderer line = owner.GetComponentInChildren<LineRenderer>();
                Assert.That(line, Is.Not.Null);
                Assert.That(line.enabled, Is.True);
                Assert.That(line.positionCount, Is.EqualTo(4));
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }
    }
}
