using NUnit.Framework;
using TriVoxel.Runtime;
using TriVoxel.Runtime.Application.Streaming;
using UnityEngine;

namespace TriVoxel.Tests.EditMode
{
    public class TriTerrainLoaderContractTests
    {
        [Test]
        public void ContourLoaderRejectsNonContourAsset()
        {
            GameObject go = new GameObject("LoaderHost");
            TriDestructionConfig wrongAsset = ScriptableObject.CreateInstance<TriDestructionConfig>();
            try
            {
                TriContourTerrainLoader loader = go.AddComponent<TriContourTerrainLoader>();

                Assert.That(loader.CanLoadAsset(wrongAsset), Is.False);
                Assert.That(TriTerrainSpawnService.TryAssignTerrainAsset(loader, wrongAsset, go), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(wrongAsset);
            }
        }

        [Test]
        public void TerrainAssetUtilityComputesBoundsFromGenericEntryAsset()
        {
            TriContourTerrainAsset terrainAsset = ScriptableObject.CreateInstance<TriContourTerrainAsset>();
            try
            {
                terrainAsset.vertices = new[]
                {
                    new Vector3(-2f, -1f, 0f),
                    new Vector3(3f, -1f, 0f),
                    new Vector3(-2f, 4f, 0f),
                };
                terrainAsset.triangles = new[] { 0, 1, 2 };

                TriTerrainBatchEntry entry = new TriTerrainBatchEntry
                {
                    TerrainAssetObject = terrainAsset,
                };

                Assert.That(TriTerrainAssetUtility.HasTerrainAsset(entry), Is.True);

                Bounds bounds = TriTerrainAssetUtility.ComputeLocalBounds(entry.TerrainAssetObject);
                Assert.That(bounds.min.x, Is.EqualTo(-2f));
                Assert.That(bounds.min.y, Is.EqualTo(-1f));
                Assert.That(bounds.max.x, Is.EqualTo(3f));
                Assert.That(bounds.max.y, Is.EqualTo(4f));
            }
            finally
            {
                Object.DestroyImmediate(terrainAsset);
            }
        }
    }
}
