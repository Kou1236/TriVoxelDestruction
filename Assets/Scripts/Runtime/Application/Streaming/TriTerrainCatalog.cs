using System.Collections.Generic;

namespace TriVoxel.Runtime.Application.Streaming
{
    public readonly struct TriTerrainCatalog
    {
        readonly TriTerrainBatchAsset batchAsset;

        public TriTerrainCatalog(TriTerrainBatchAsset batchAsset)
        {
            this.batchAsset = batchAsset;
        }

        public IReadOnlyList<TriTerrainBatchEntry> Entries => batchAsset != null ? batchAsset.entries : null;

        public bool TryGetEntryById(string id, out TriTerrainBatchEntry entry, out int index)
        {
            entry = null;
            index = FindEntryIndexById(id);
            if (index < 0 || batchAsset == null || batchAsset.entries == null || index >= batchAsset.entries.Count)
                return false;

            entry = batchAsset.entries[index];
            return entry != null;
        }

        public int FindEntryIndexById(string id)
        {
            if (batchAsset == null || batchAsset.entries == null || string.IsNullOrEmpty(id))
                return -1;

            for (int i = 0; i < batchAsset.entries.Count; i++)
            {
                if (BuildStableEntryId(batchAsset.entries[i], i) == id)
                    return i;
            }

            return -1;
        }

        public string BuildStableEntryId(TriTerrainBatchEntry entry, int index)
        {
            string id = entry != null ? entry.id : null;
            if (!string.IsNullOrWhiteSpace(id))
                return id.Trim();

            return $"terrain_{index}";
        }
    }
}
