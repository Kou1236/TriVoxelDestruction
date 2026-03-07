using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Tests.EditMode
{
    public class TriAnchorClassificationServiceTests
    {
        [Test]
        public void ApplyAnchors_AnchorsSingleBoundaryTriangle()
        {
            TriDestructionConfig config = ScriptableObject.CreateInstance<TriDestructionConfig>();
            try
            {
                TriangleCell cell = new TriangleCell
                {
                    id = 0,
                    v0 = 0,
                    v1 = 1,
                    v2 = 2,
                    alive = true
                };
                cell.incidentEdges.Add(0);
                cell.incidentEdges.Add(1);
                cell.incidentEdges.Add(2);

                TriangleCell[] cells = { cell };
                List<EdgeConnection> edges = new List<EdgeConnection>
                {
                    new EdgeConnection { id = 0, vA = 0, vB = 1, tA = 0, tB = -1 },
                    new EdgeConnection { id = 1, vA = 1, vB = 2, tA = 0, tB = -1 },
                    new EdgeConnection { id = 2, vA = 2, vB = 0, tA = 0, tB = -1 }
                };
                Vector3[] vertices =
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(1f, 0f, 0f),
                    new Vector3(0f, 1f, 0f)
                };

                int anchoredCount = TriAnchorClassificationService.ApplyAnchors(
                    cells,
                    edges,
                    vertices,
                    config,
                    out float anchorMaxY);

                Assert.AreEqual(1, anchoredCount);
                Assert.IsTrue(cells[0].anchored);
                Assert.GreaterOrEqual(anchorMaxY, 0f);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
