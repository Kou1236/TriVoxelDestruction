using System;
using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime.Application.Streaming
{
    public sealed class TriTerrainInstanceRegistry
    {
        struct HiddenSourceTerrainState
        {
            public GameObject gameObject;
            public bool wasActive;
        }

        readonly List<GameObject> spawnedTerrains = new List<GameObject>(32);
        readonly Dictionary<string, GameObject> terrainById = new Dictionary<string, GameObject>(32);
        readonly List<HiddenSourceTerrainState> hiddenSourceTerrains = new List<HiddenSourceTerrainState>(32);

        public int SpawnedCount => spawnedTerrains.Count;
        public IReadOnlyList<GameObject> SpawnedTerrains => spawnedTerrains;
        public bool HasHiddenSourceTerrains => hiddenSourceTerrains.Count > 0;

        public bool TryGetTerrain(string id, out GameObject terrainObject)
        {
            if (string.IsNullOrEmpty(id))
            {
                terrainObject = null;
                return false;
            }

            if (terrainById.TryGetValue(id, out terrainObject) && terrainObject)
                return true;

            terrainObject = null;
            return false;
        }

        public bool ContainsId(string id)
        {
            return !string.IsNullOrEmpty(id) && terrainById.ContainsKey(id);
        }

        public void Register(string id, GameObject terrainObject)
        {
            if (string.IsNullOrEmpty(id) || !terrainObject)
                return;

            terrainById[id] = terrainObject;
            if (!spawnedTerrains.Contains(terrainObject))
                spawnedTerrains.Add(terrainObject);
        }

        public bool Unregister(string id, out GameObject terrainObject)
        {
            if (!TryGetTerrain(id, out terrainObject))
                return false;

            terrainById.Remove(id);
            spawnedTerrains.Remove(terrainObject);
            return true;
        }

        public void ClearTrackedTerrains()
        {
            spawnedTerrains.Clear();
            terrainById.Clear();
        }

        public HashSet<int> BuildSpawnedInstanceIdSet()
        {
            HashSet<int> spawnedIds = new HashSet<int>();
            for (int i = 0; i < spawnedTerrains.Count; i++)
            {
                GameObject spawned = spawnedTerrains[i];
                if (spawned)
                    spawnedIds.Add(spawned.GetInstanceID());
            }

            return spawnedIds;
        }

        public bool TryTrackHiddenSource(GameObject source)
        {
            if (!source)
                return false;

            int sourceId = source.GetInstanceID();
            for (int i = 0; i < hiddenSourceTerrains.Count; i++)
            {
                HiddenSourceTerrainState state = hiddenSourceTerrains[i];
                if (state.gameObject && state.gameObject.GetInstanceID() == sourceId)
                    return false;
            }

            hiddenSourceTerrains.Add(new HiddenSourceTerrainState
            {
                gameObject = source,
                wasActive = source.activeSelf,
            });
            return true;
        }

        public void RestoreHiddenSourceTerrains()
        {
            if (hiddenSourceTerrains.Count == 0)
                return;

            for (int i = hiddenSourceTerrains.Count - 1; i >= 0; i--)
            {
                HiddenSourceTerrainState state = hiddenSourceTerrains[i];
                if (!state.gameObject)
                    continue;

                state.gameObject.SetActive(state.wasActive);
            }

            hiddenSourceTerrains.Clear();
        }

        public void DestroyTrackedTerrains(Action<GameObject> destroyAction)
        {
            if (destroyAction == null)
                return;

            for (int i = spawnedTerrains.Count - 1; i >= 0; i--)
            {
                GameObject spawned = spawnedTerrains[i];
                if (spawned)
                    destroyAction(spawned);
            }

            ClearTrackedTerrains();
        }
    }
}
