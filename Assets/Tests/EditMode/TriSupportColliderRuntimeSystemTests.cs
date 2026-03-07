using NUnit.Framework;
using System.Collections.Generic;
using TriVoxel.Runtime;
using TriVoxel.Runtime.Application.Support;
using UnityEngine;

namespace TriVoxel.Tests.EditMode
{
    public class TriSupportColliderRuntimeSystemTests
    {
        static void AssertSupportColliderOperational(PolygonCollider2D polygon, CompositeCollider2D composite)
        {
            Assert.That(polygon, Is.Not.Null);
            Assert.That(polygon.enabled, Is.True);
            Assert.That(polygon.usedByComposite, Is.False);
            if (composite)
                Assert.That(composite.enabled, Is.False);
        }

        [Test]
        public void GeometryCacheBuildsClockwiseTrianglePath()
        {
            TriangleCell[] cells =
            {
                new TriangleCell
                {
                    v0 = 0,
                    v1 = 2,
                    v2 = 1,
                    alive = true,
                }
            };
            Vector3[] verts =
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
            };

            TriSupportColliderGeometryCache cache = new TriSupportColliderGeometryCache();
            cache.Ensure(cells, verts);

            Vector2[] path = new Vector2[3];
            Assert.That(cache.TryFillTrianglePath(0, path), Is.True);
            Assert.That(path[0], Is.EqualTo(new Vector2(0f, 0f)));
            Assert.That(path[1], Is.EqualTo(new Vector2(1f, 0f)));
            Assert.That(path[2], Is.EqualTo(new Vector2(0f, 1f)));
        }

        [Test]
        public void RuntimeSystemCreatesSupportColliderObject()
        {
            GameObject owner = new GameObject("TerrainOwner");
            try
            {
                TriangleCell[] cells =
                {
                    new TriangleCell
                    {
                        v0 = 0,
                        v1 = 1,
                        v2 = 2,
                        alive = true,
                    }
                };
                Vector3[] verts =
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(1f, 0f, 0f),
                    new Vector3(0f, 1f, 0f),
                };

                TriSupportColliderRuntimeSystem runtimeSystem = new TriSupportColliderRuntimeSystem();
                runtimeSystem.ApplySettings(new TriSupportCollider2DSettings
                {
                    generatePlayerSupportCollider = true,
                    supportCompactionEnableFullRebuild = true,
                    supportCompactionRebuildCooldown = 0.1f,
                    supportDirtyProcessBudgetPerRebuild = 4,
                    isolateSupportLayerForPlayerOnly = false,
                    playerLayerName = "Player",
                    supportLayerName = "Default",
                    supportAlsoCollideWithSupport = true,
                    supportAlsoCollideWithProjectile = true,
                    projectileLayerName = "Default",
                    supportCompactionCollapsedThreshold = 8,
                    playerLayerFallback = 0,
                    supportLayerFallback = 0,
                    projectileLayerFallback = 0,
                });

                runtimeSystem.ForceFullRebuildImmediate(owner.transform, cells, verts, true);

                Transform supportRoot = owner.transform.Find("PlayerSupport2D");
                Assert.That(supportRoot, Is.Not.Null);

                PolygonCollider2D polygon = supportRoot.GetComponent<PolygonCollider2D>();
                CompositeCollider2D composite = supportRoot.GetComponent<CompositeCollider2D>();
                Assert.That(composite, Is.Not.Null);
                Assert.That(polygon.pathCount, Is.EqualTo(1));
                AssertSupportColliderOperational(polygon, composite);
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void RuntimeSystemRebuild_PerformsInitialFullBuildWithoutDirtyQueue()
        {
            GameObject owner = new GameObject("TerrainOwner");
            try
            {
                TriangleCell[] cells =
                {
                    new TriangleCell
                    {
                        v0 = 0,
                        v1 = 1,
                        v2 = 2,
                        alive = true,
                    }
                };
                Vector3[] verts =
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(1f, 0f, 0f),
                    new Vector3(0f, 1f, 0f),
                };

                TriSupportColliderRuntimeSystem runtimeSystem = new TriSupportColliderRuntimeSystem();
                runtimeSystem.ApplySettings(new TriSupportCollider2DSettings
                {
                    generatePlayerSupportCollider = true,
                    supportCompactionEnableFullRebuild = true,
                    supportCompactionRebuildCooldown = 0.1f,
                    supportDirtyProcessBudgetPerRebuild = 4,
                    isolateSupportLayerForPlayerOnly = false,
                    playerLayerName = "Player",
                    supportLayerName = "Default",
                    supportAlsoCollideWithSupport = true,
                    supportAlsoCollideWithProjectile = true,
                    projectileLayerName = "Default",
                    supportCompactionCollapsedThreshold = 8,
                    playerLayerFallback = 0,
                    supportLayerFallback = 0,
                    projectileLayerFallback = 0,
                });

                runtimeSystem.Rebuild(owner.transform, cells, verts);

                Transform supportRoot = owner.transform.Find("PlayerSupport2D");
                Assert.That(supportRoot, Is.Not.Null);

                PolygonCollider2D polygon = supportRoot.GetComponent<PolygonCollider2D>();
                CompositeCollider2D composite = supportRoot.GetComponent<CompositeCollider2D>();
                Assert.That(composite, Is.Not.Null);
                Assert.That(polygon.pathCount, Is.EqualTo(1));
                AssertSupportColliderOperational(polygon, composite);
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void CollapseDirtyTrianglesImmediate_RebuildsSupportPathsFromCurrentAliveState()
        {
            GameObject owner = new GameObject("TerrainOwner");
            try
            {
                TriangleCell[] cells =
                {
                    new TriangleCell
                    {
                        v0 = 0,
                        v1 = 1,
                        v2 = 2,
                        alive = true,
                    },
                    new TriangleCell
                    {
                        v0 = 3,
                        v1 = 4,
                        v2 = 5,
                        alive = true,
                    }
                };
                Vector3[] verts =
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(1f, 0f, 0f),
                    new Vector3(0f, 1f, 0f),
                    new Vector3(2f, 0f, 0f),
                    new Vector3(3f, 0f, 0f),
                    new Vector3(2f, 1f, 0f),
                };

                TriSupportColliderRuntimeSystem runtimeSystem = new TriSupportColliderRuntimeSystem();
                runtimeSystem.ApplySettings(new TriSupportCollider2DSettings
                {
                    generatePlayerSupportCollider = true,
                    supportCompactionEnableFullRebuild = true,
                    supportCompactionRebuildCooldown = 0.1f,
                    supportDirtyProcessBudgetPerRebuild = 4,
                    isolateSupportLayerForPlayerOnly = false,
                    playerLayerName = "Player",
                    supportLayerName = "Default",
                    supportAlsoCollideWithSupport = true,
                    supportAlsoCollideWithProjectile = true,
                    projectileLayerName = "Default",
                    supportCompactionCollapsedThreshold = 8,
                    playerLayerFallback = 0,
                    supportLayerFallback = 0,
                    projectileLayerFallback = 0,
                });

                runtimeSystem.ForceFullRebuildImmediate(owner.transform, cells, verts, true);

                Transform supportRoot = owner.transform.Find("PlayerSupport2D");
                Assert.That(supportRoot, Is.Not.Null);

                PolygonCollider2D polygon = supportRoot.GetComponent<PolygonCollider2D>();
                CompositeCollider2D composite = supportRoot.GetComponent<CompositeCollider2D>();
                Assert.That(polygon, Is.Not.Null);
                Assert.That(polygon.pathCount, Is.EqualTo(2));
                AssertSupportColliderOperational(polygon, composite);

                cells[0].alive = false;
                runtimeSystem.MarkTriangleDirty(0);
                runtimeSystem.CollapseDirtyTrianglesImmediate();

                Assert.That(polygon.pathCount, Is.EqualTo(1));
                Assert.That(runtimeSystem.HasPendingDirtyTriangles, Is.False);
                AssertSupportColliderOperational(polygon, composite);
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void ForceFullRebuildImmediate_RebuildsSupportColliderFromCurrentAliveState()
        {
            GameObject owner = new GameObject("TerrainOwner");
            try
            {
                TriangleCell[] cells =
                {
                    new TriangleCell
                    {
                        v0 = 0,
                        v1 = 1,
                        v2 = 2,
                        alive = true,
                    },
                    new TriangleCell
                    {
                        v0 = 3,
                        v1 = 4,
                        v2 = 5,
                        alive = true,
                    }
                };
                Vector3[] verts =
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(1f, 0f, 0f),
                    new Vector3(0f, 1f, 0f),
                    new Vector3(2f, 0f, 0f),
                    new Vector3(3f, 0f, 0f),
                    new Vector3(2f, 1f, 0f),
                };

                TriSupportColliderRuntimeSystem runtimeSystem = new TriSupportColliderRuntimeSystem();
                runtimeSystem.ApplySettings(new TriSupportCollider2DSettings
                {
                    generatePlayerSupportCollider = true,
                    supportCompactionEnableFullRebuild = true,
                    supportCompactionRebuildCooldown = 0.1f,
                    supportDirtyProcessBudgetPerRebuild = 4,
                    isolateSupportLayerForPlayerOnly = false,
                    playerLayerName = "Player",
                    supportLayerName = "Default",
                    supportAlsoCollideWithSupport = true,
                    supportAlsoCollideWithProjectile = true,
                    projectileLayerName = "Default",
                    supportCompactionCollapsedThreshold = 8,
                    playerLayerFallback = 0,
                    supportLayerFallback = 0,
                    projectileLayerFallback = 0,
                });

                runtimeSystem.ForceFullRebuildImmediate(owner.transform, cells, verts, true);

                Transform supportRoot = owner.transform.Find("PlayerSupport2D");
                Assert.That(supportRoot, Is.Not.Null);

                PolygonCollider2D polygon = supportRoot.GetComponent<PolygonCollider2D>();
                Assert.That(polygon, Is.Not.Null);
                Assert.That(polygon.pathCount, Is.EqualTo(2));

                cells[0].alive = false;
                runtimeSystem.ForceFullRebuildImmediate(owner.transform, cells, verts, true);

                Assert.That(polygon.pathCount, Is.EqualTo(1));
                Assert.That(runtimeSystem.HasPendingDirtyTriangles, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void ForceFullRebuildImmediate_MergesAdjacentTrianglesIntoSingleSupportContour()
        {
            GameObject owner = new GameObject("TerrainOwner");
            try
            {
                TriangleCell[] cells =
                {
                    new TriangleCell { v0 = 0, v1 = 1, v2 = 2, alive = true },
                    new TriangleCell { v0 = 2, v1 = 1, v2 = 3, alive = true },
                };
                Vector3[] verts =
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(1f, 0f, 0f),
                    new Vector3(0f, 1f, 0f),
                    new Vector3(1f, 1f, 0f),
                };

                TriSupportColliderRuntimeSystem runtimeSystem = new TriSupportColliderRuntimeSystem();
                runtimeSystem.ApplySettings(new TriSupportCollider2DSettings
                {
                    generatePlayerSupportCollider = true,
                    supportCompactionEnableFullRebuild = true,
                    supportCompactionRebuildCooldown = 0.1f,
                    supportDirtyProcessBudgetPerRebuild = 4,
                    isolateSupportLayerForPlayerOnly = false,
                    playerLayerName = "Player",
                    supportLayerName = "Default",
                    supportAlsoCollideWithSupport = true,
                    supportAlsoCollideWithProjectile = true,
                    projectileLayerName = "Default",
                    supportCompactionCollapsedThreshold = 8,
                    playerLayerFallback = 0,
                    supportLayerFallback = 0,
                    projectileLayerFallback = 0,
                });

                runtimeSystem.ForceFullRebuildImmediate(owner.transform, cells, verts, true);

                Transform supportRoot = owner.transform.Find("PlayerSupport2D");
                Assert.That(supportRoot, Is.Not.Null);

                PolygonCollider2D polygon = supportRoot.GetComponent<PolygonCollider2D>();
                CompositeCollider2D composite = supportRoot.GetComponent<CompositeCollider2D>();
                Assert.That(polygon, Is.Not.Null);
                Assert.That(polygon.pathCount, Is.EqualTo(1));
                AssertSupportColliderOperational(polygon, composite);

                List<Vector2> path = new List<Vector2>();
                polygon.GetPath(0, path);
                Assert.That(path.Count, Is.EqualTo(4));
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void CollapseDirtyTrianglesImmediate_LeavesOperationalPolygonSupportWhenPathsRemain()
        {
            GameObject owner = new GameObject("TerrainOwner");
            try
            {
                TriangleCell[] cells =
                {
                    new TriangleCell { v0 = 0, v1 = 1, v2 = 2, alive = true },
                    new TriangleCell { v0 = 3, v1 = 4, v2 = 5, alive = true },
                };
                Vector3[] verts =
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(1f, 0f, 0f),
                    new Vector3(0f, 1f, 0f),
                    new Vector3(2f, 0f, 0f),
                    new Vector3(3f, 0f, 0f),
                    new Vector3(2f, 1f, 0f),
                };

                TriSupportColliderRuntimeSystem runtimeSystem = new TriSupportColliderRuntimeSystem();
                runtimeSystem.ApplySettings(new TriSupportCollider2DSettings
                {
                    generatePlayerSupportCollider = true,
                    supportCompactionEnableFullRebuild = true,
                    supportCompactionRebuildCooldown = 0.1f,
                    supportDirtyProcessBudgetPerRebuild = 4,
                    isolateSupportLayerForPlayerOnly = false,
                    playerLayerName = "Player",
                    supportLayerName = "Default",
                    supportAlsoCollideWithSupport = true,
                    supportAlsoCollideWithProjectile = true,
                    projectileLayerName = "Default",
                    supportCompactionCollapsedThreshold = 8,
                    playerLayerFallback = 0,
                    supportLayerFallback = 0,
                    projectileLayerFallback = 0,
                });

                runtimeSystem.ForceFullRebuildImmediate(owner.transform, cells, verts, true);

                Transform supportRoot = owner.transform.Find("PlayerSupport2D");
                Assert.That(supportRoot, Is.Not.Null);

                PolygonCollider2D polygon = supportRoot.GetComponent<PolygonCollider2D>();
                CompositeCollider2D composite = supportRoot.GetComponent<CompositeCollider2D>();
                Assert.That(polygon, Is.Not.Null);
                Assert.That(composite, Is.Not.Null);
                AssertSupportColliderOperational(polygon, composite);

                cells[0].alive = false;
                runtimeSystem.MarkTriangleDirty(0);
                runtimeSystem.CollapseDirtyTrianglesImmediate();

                Assert.That(polygon.pathCount, Is.EqualTo(1));
                AssertSupportColliderOperational(polygon, composite);
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }

    }
}
