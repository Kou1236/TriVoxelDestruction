using System.Collections.Generic;
using NUnit.Framework;
using TriVoxel.Runtime;
using TriVoxel.Runtime.Application.Destruction;
using UnityEngine;

namespace TriVoxel.Tests.EditMode
{
    public class TriDetachedChunkComponentResolverTests
    {
        [Test]
        public void BuildAliveComponents_SeparatesDisconnectedGroupsAndFindsLargest()
        {
            TriangleCell[] cells =
            {
                new TriangleCell
                {
                    v0 = 0,
                    v1 = 1,
                    v2 = 2,
                    alive = true,
                    neighbors = new List<int> { 1 }
                },
                new TriangleCell
                {
                    v0 = 2,
                    v1 = 1,
                    v2 = 3,
                    alive = true,
                    neighbors = new List<int> { 0 }
                },
                new TriangleCell
                {
                    v0 = 4,
                    v1 = 5,
                    v2 = 6,
                    alive = true,
                    neighbors = new List<int>()
                }
            };

            Vector3[] vertices =
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
                new Vector3(1f, 1f, 0f),
                new Vector3(3f, 0f, 0f),
                new Vector3(4f, 0f, 0f),
                new Vector3(3f, 1f, 0f),
            };

            var components = new List<List<int>>();
            var componentAreas = new List<float>();
            int componentCount = TriDetachedChunkComponentResolver.BuildAliveComponents(
                cells,
                vertices,
                (a, b) => (a == 0 && b == 1) || (a == 1 && b == 0),
                components,
                componentAreas);

            Assert.That(componentCount, Is.EqualTo(2));
            Assert.That(components[0].Count, Is.EqualTo(2));
            Assert.That(components[1].Count, Is.EqualTo(1));

            int keepIndex = TriDetachedChunkComponentResolver.FindKeepIndex(components, componentAreas);
            Assert.That(keepIndex, Is.EqualTo(0));
        }
    }
}
