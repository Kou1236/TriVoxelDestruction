using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime.Application.Streaming
{
    public sealed class TriTerrainBoundsCache
    {
        struct CachedEntryBounds
        {
            public Object asset;
            public int vertexCount;
            public Bounds localBounds;
        }

        readonly Dictionary<string, CachedEntryBounds> cachedEntryBounds = new Dictionary<string, CachedEntryBounds>(64);

        public void Clear()
        {
            cachedEntryBounds.Clear();
        }

        public Bounds ComputeWorldBoundsForEntry(TriTerrainBatchEntry entry, string id, Transform parent)
        {
            Bounds localBounds = GetOrCacheLocalBounds(entry, id);
            Matrix4x4 localToWorld = parent.localToWorldMatrix * Matrix4x4.TRS(
                entry.localPosition,
                Quaternion.Euler(entry.localEulerAngles),
                entry.localScale == Vector3.zero ? Vector3.one : entry.localScale);
            return TransformBounds(localBounds, localToWorld);
        }

        Bounds GetOrCacheLocalBounds(TriTerrainBatchEntry entry, string id)
        {
            if (!TriTerrainAssetUtility.HasTerrainAsset(entry) || string.IsNullOrEmpty(id))
                return new Bounds(Vector3.zero, Vector3.zero);

            Object terrainAssetObject = entry.TerrainAssetObject;
            int vertexCount = TriTerrainAssetUtility.ResolveVertexCount(terrainAssetObject);
            if (cachedEntryBounds.TryGetValue(id, out CachedEntryBounds cached))
            {
                if (cached.asset == terrainAssetObject && cached.vertexCount == vertexCount)
                    return cached.localBounds;
            }

            Bounds bounds = TriTerrainAssetUtility.ComputeLocalBounds(terrainAssetObject);
            cachedEntryBounds[id] = new CachedEntryBounds
            {
                asset = terrainAssetObject,
                vertexCount = vertexCount,
                localBounds = bounds,
            };
            return bounds;
        }

        static Bounds TransformBounds(Bounds localBounds, Matrix4x4 localToWorld)
        {
            Vector3 center = localBounds.center;
            Vector3 extents = localBounds.extents;

            Vector3[] corners =
            {
                center + new Vector3(-extents.x, -extents.y, -extents.z),
                center + new Vector3(-extents.x, -extents.y,  extents.z),
                center + new Vector3(-extents.x,  extents.y, -extents.z),
                center + new Vector3(-extents.x,  extents.y,  extents.z),
                center + new Vector3( extents.x, -extents.y, -extents.z),
                center + new Vector3( extents.x, -extents.y,  extents.z),
                center + new Vector3( extents.x,  extents.y, -extents.z),
                center + new Vector3( extents.x,  extents.y,  extents.z),
            };

            Bounds worldBounds = new Bounds(localToWorld.MultiplyPoint3x4(corners[0]), Vector3.zero);
            for (int i = 1; i < corners.Length; i++)
                worldBounds.Encapsulate(localToWorld.MultiplyPoint3x4(corners[i]));

            return worldBounds;
        }
    }
}
