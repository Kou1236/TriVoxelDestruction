using System.Collections.Generic;
using UnityEngine;
using TriVoxel.Runtime;
using TriVoxel.Runtime.Application.Streaming;

namespace TriVoxel.Editor
{
    static class TriTerrainBatchEditorUtility
    {
        public struct DuplicateEntryInfo
        {
            public int index;
            public string id;
            public Object terrainAsset;
        }

        public static HashSet<string> BuildUsedIdSet(List<TriTerrainBatchEntry> entries)
        {
            HashSet<string> usedIds = new HashSet<string>();
            if (entries == null)
                return usedIds;

            for (int i = 0; i < entries.Count; i++)
            {
                TriTerrainBatchEntry entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.id))
                    continue;

                usedIds.Add(entry.id.Trim());
            }

            return usedIds;
        }

        public static List<string> FindDuplicateIds(List<TriTerrainBatchEntry> entries)
        {
            List<string> duplicates = new List<string>();
            if (entries == null || entries.Count == 0)
                return duplicates;

            HashSet<string> seen = new HashSet<string>();
            HashSet<string> duplicateSet = new HashSet<string>();
            for (int i = 0; i < entries.Count; i++)
            {
                TriTerrainBatchEntry entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.id))
                    continue;

                string id = entry.id.Trim();
                if (!seen.Add(id))
                    duplicateSet.Add(id);
            }

            duplicates.AddRange(duplicateSet);
            duplicates.Sort();
            return duplicates;
        }

        public static List<DuplicateEntryInfo> CollectDuplicateEntryInfos(List<TriTerrainBatchEntry> entries, int limit)
        {
            List<DuplicateEntryInfo> results = new List<DuplicateEntryInfo>();
            if (entries == null || entries.Count == 0 || limit == 0)
                return results;

            Dictionary<string, int> counts = new Dictionary<string, int>();
            for (int i = 0; i < entries.Count; i++)
            {
                TriTerrainBatchEntry entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.id))
                    continue;

                string id = entry.id.Trim();
                counts[id] = counts.TryGetValue(id, out int count) ? count + 1 : 1;
            }

            int maxCount = limit < 0 ? int.MaxValue : limit;
            for (int i = 0; i < entries.Count && results.Count < maxCount; i++)
            {
                TriTerrainBatchEntry entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.id))
                    continue;

                string id = entry.id.Trim();
                if (!counts.TryGetValue(id, out int count) || count <= 1)
                    continue;

                results.Add(new DuplicateEntryInfo
                {
                    index = i,
                    id = id,
                    terrainAsset = entry.TerrainAssetObject
                });
            }

            return results;
        }

        public static int CountDuplicateEntries(List<TriTerrainBatchEntry> entries)
        {
            if (entries == null || entries.Count == 0)
                return 0;

            Dictionary<string, int> counts = new Dictionary<string, int>();
            for (int i = 0; i < entries.Count; i++)
            {
                TriTerrainBatchEntry entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.id))
                    continue;

                string id = entry.id.Trim();
                counts[id] = counts.TryGetValue(id, out int count) ? count + 1 : 1;
            }

            int total = 0;
            foreach (KeyValuePair<string, int> pair in counts)
            {
                if (pair.Value > 1)
                    total += pair.Value;
            }

            return total;
        }

        public static int CountEmptyEntries(List<TriTerrainBatchEntry> entries)
        {
            if (entries == null || entries.Count == 0)
                return 0;

            int count = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                TriTerrainBatchEntry entry = entries[i];
                if (!TriTerrainAssetUtility.HasTerrainAsset(entry))
                    count++;
            }

            return count;
        }

        public static List<int> CollectEmptyEntryIndices(List<TriTerrainBatchEntry> entries, int limit)
        {
            List<int> results = new List<int>();
            if (entries == null || entries.Count == 0 || limit == 0)
                return results;

            int maxCount = limit < 0 ? int.MaxValue : limit;
            for (int i = 0; i < entries.Count && results.Count < maxCount; i++)
            {
                TriTerrainBatchEntry entry = entries[i];
                if (!TriTerrainAssetUtility.HasTerrainAsset(entry))
                    results.Add(i);
            }

            return results;
        }

        public static string MakeUniqueId(string baseId, HashSet<string> usedIds, string fallbackBaseId = "terrain")
        {
            string candidate = string.IsNullOrWhiteSpace(baseId) ? fallbackBaseId : baseId.Trim();
            if (string.IsNullOrWhiteSpace(candidate))
                candidate = fallbackBaseId;

            if (usedIds.Add(candidate))
                return candidate;

            int suffix = 1;
            while (true)
            {
                string next = $"{candidate}_{suffix}";
                if (usedIds.Add(next))
                    return next;
                suffix++;
            }
        }

        public static string BuildFallbackId(TriTerrainBatchEntry entry, int index)
        {
            if (entry != null && !string.IsNullOrWhiteSpace(entry.TerrainAssetName))
                return entry.TerrainAssetName.Trim();

            return $"terrain_{index}";
        }

        public static string NormalizeText(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "" : value.Trim();
        }

        public static int CompareEntries(TriTerrainBatchEntry a, TriTerrainBatchEntry b)
        {
            if (object.ReferenceEquals(a, b))
                return 0;
            if (a == null)
                return 1;
            if (b == null)
                return -1;

            int groupCompare = string.Compare(NormalizeText(a.groupTag), NormalizeText(b.groupTag), System.StringComparison.OrdinalIgnoreCase);
            if (groupCompare != 0)
                return groupCompare;

            int idCompare = string.Compare(NormalizeText(a.id), NormalizeText(b.id), System.StringComparison.OrdinalIgnoreCase);
            if (idCompare != 0)
                return idCompare;

            string aAsset = a != null ? a.TerrainAssetName : "";
            string bAsset = b != null ? b.TerrainAssetName : "";
            return string.Compare(aAsset, bAsset, System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
