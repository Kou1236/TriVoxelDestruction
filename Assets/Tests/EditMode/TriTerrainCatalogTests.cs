using NUnit.Framework;
using TriVoxel.Runtime;
using TriVoxel.Runtime.Application.Streaming;
using UnityEngine;

namespace TriVoxel.Tests.EditMode
{
    public class TriTerrainCatalogTests
    {
        [Test]
        public void UsesCustomIdsAndGeneratesFallbackIds()
        {
            TriTerrainBatchAsset batchAsset = ScriptableObject.CreateInstance<TriTerrainBatchAsset>();
            try
            {
                batchAsset.entries.Add(new TriTerrainBatchEntry
                {
                    id = " custom_id ",
                });
                batchAsset.entries.Add(new TriTerrainBatchEntry
                {
                    id = "",
                });

                TriTerrainCatalog catalog = new TriTerrainCatalog(batchAsset);

                Assert.That(catalog.BuildStableEntryId(batchAsset.entries[0], 0), Is.EqualTo("custom_id"));
                Assert.That(catalog.BuildStableEntryId(batchAsset.entries[1], 1), Is.EqualTo("terrain_1"));
                Assert.That(catalog.FindEntryIndexById("custom_id"), Is.EqualTo(0));
                Assert.That(catalog.FindEntryIndexById("terrain_1"), Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(batchAsset);
            }
        }
    }
}
