using System.Collections.Generic;

namespace TriVoxel.Runtime
{
    public partial class TriFractureSystem
    {
        const int DirtyComponentSplitTriangleMax = 12288;

        sealed class ConnectivityCacheComponent
        {
            public readonly List<int> triangles = new List<int>(64);
            public bool hasAnchor;
            public bool valid;
        }

        readonly List<ConnectivityCacheComponent> connectivityComponents = new List<ConnectivityCacheComponent>(128);
        readonly HashSet<int> dirtyConnectivityComponentIds = new HashSet<int>();
        int[] cachedConnectivityComponentByTriangle;
        int[] connectivityVisitMarks;
        int connectivityVisitToken = 1;
        bool connectivityCacheValid;

        public void PrepareConnectivityCacheForDamageBatch()
        {
            if (context == null || context.cells == null)
                return;

            EnsureConnectivityCache(context.cells);
        }

        public void InvalidateConnectivityCache()
        {
            connectivityCacheValid = false;
            dirtyConnectivityComponentIds.Clear();
        }

        public void RepairConnectivityCacheForRemovedTriangles(IReadOnlyList<int> removedTriangles, int startIndex = 0)
        {
            if (!connectivityCacheValid)
                return;
            if (context == null || context.cells == null)
            {
                InvalidateConnectivityCache();
                return;
            }
            if (removedTriangles == null || removedTriangles.Count == 0)
                return;

            int safeStartIndex = startIndex < 0 ? 0 : startIndex;
            if (safeStartIndex >= removedTriangles.Count)
                return;
            if (cachedConnectivityComponentByTriangle == null)
            {
                InvalidateConnectivityCache();
                return;
            }

            TriangleCell[] cells = context.cells;
            dirtyConnectivityComponentIds.Clear();
            int dirtyTriangleBudget = 0;
            for (int i = safeStartIndex; i < removedTriangles.Count; i++)
            {
                int triId = removedTriangles[i];
                if (triId < 0 || triId >= cells.Length)
                    continue;

                int componentId = GetCachedConnectivityComponentId(triId);
                cachedConnectivityComponentByTriangle[triId] = -1;
                if (componentId < 0 || !dirtyConnectivityComponentIds.Add(componentId))
                    continue;
                if (componentId >= 0 && componentId < connectivityComponents.Count)
                {
                    ConnectivityCacheComponent component = connectivityComponents[componentId];
                    if (component != null && component.valid)
                        dirtyTriangleBudget += component.triangles.Count;
                }
            }

            if (dirtyConnectivityComponentIds.Count == 0)
                return;
            if (dirtyTriangleBudget > DirtyComponentSplitTriangleMax)
            {
                InvalidateConnectivityCache();
                return;
            }

            EnsureConnectivityVisitMarkCapacity(cells.Length);
            foreach (int componentId in dirtyConnectivityComponentIds)
            {
                if (componentId < 0 || componentId >= connectivityComponents.Count)
                    continue;

                ConnectivityCacheComponent component = connectivityComponents[componentId];
                if (component == null || !component.valid || component.triangles.Count == 0)
                    continue;

                RepairCachedConnectivityComponent(cells, componentId, component);
            }

            dirtyConnectivityComponentIds.Clear();
        }

        bool TryResolveFractureWithComponentCache(
            TriangleCell[] cells,
            List<EdgeConnection> edges,
            int[] runtimeTriangles,
            IReadOnlyList<int> brokenEdges)
        {
            if (cells == null || edges == null || runtimeTriangles == null)
            {
                AppendResolveFallback("dirty-component:invalid-input");
                return false;
            }
            if (brokenEdges == null || brokenEdges.Count == 0)
            {
                AppendResolveFallback("dirty-component:no-broken-edges");
                return false;
            }

            EnsureConnectivityCache(cells);
            if (!connectivityCacheValid || cachedConnectivityComponentByTriangle == null)
            {
                AppendResolveFallback("dirty-component:cache-miss");
                return false;
            }

            dirtyConnectivityComponentIds.Clear();
            int dirtyTriangleBudget = 0;
            for (int i = 0; i < brokenEdges.Count; i++)
            {
                int edgeId = brokenEdges[i];
                if (edgeId < 0 || edgeId >= edges.Count)
                    continue;

                EdgeConnection edge = edges[edgeId];
                if (edge == null)
                    continue;

                int compA = GetCachedConnectivityComponentId(edge.tA);
                int compB = GetCachedConnectivityComponentId(edge.tB);
                int dirtyComponentId = -1;
                if (compA >= 0 && compB >= 0)
                {
                    if (compA != compB)
                        continue;
                    dirtyComponentId = compA;
                }
                else if (compA >= 0)
                {
                    dirtyComponentId = compA;
                }
                else if (compB >= 0)
                {
                    dirtyComponentId = compB;
                }

                if (dirtyComponentId < 0 || !dirtyConnectivityComponentIds.Add(dirtyComponentId))
                    continue;
                if (dirtyComponentId >= 0 && dirtyComponentId < connectivityComponents.Count)
                {
                    ConnectivityCacheComponent component = connectivityComponents[dirtyComponentId];
                    if (component != null && component.valid)
                        dirtyTriangleBudget += component.triangles.Count;
                }
            }

            RecordDirtyComponentTelemetry(dirtyConnectivityComponentIds.Count, dirtyTriangleBudget);
            if (dirtyConnectivityComponentIds.Count == 0)
            {
                AppendResolveFallback("dirty-component:no-dirty-components");
                return false;
            }
            if (dirtyTriangleBudget > DirtyComponentSplitTriangleMax)
            {
                AppendResolveFallback("dirty-component:budget-exceeded");
                return false;
            }

            EnsureComponentMarkCapacity(cells.Length);
            EnsureConnectivityVisitMarkCapacity(cells.Length);
            int componentToken = NextComponentToken();
            detachedGroupBuffer.Clear();

            foreach (int componentId in dirtyConnectivityComponentIds)
            {
                if (componentId < 0 || componentId >= connectivityComponents.Count)
                    continue;

                ConnectivityCacheComponent component = connectivityComponents[componentId];
                if (component == null || !component.valid || component.triangles.Count == 0)
                    continue;

                ResolveDirtyConnectivityComponent(cells, componentId, component, componentToken);
            }

            dirtyConnectivityComponentIds.Clear();
            if (detachedGroupBuffer.Count > 0)
                DegenerateGroupTrianglesInMainMesh(detachedGroupBuffer, runtimeTriangles);
            return true;
        }

        void EnsureConnectivityCache(TriangleCell[] cells)
        {
            if (cells == null)
                return;

            if (connectivityCacheValid &&
                cachedConnectivityComponentByTriangle != null &&
                cachedConnectivityComponentByTriangle.Length == cells.Length)
            {
                return;
            }

            RebuildConnectivityCache(cells);
        }

        void RebuildConnectivityCache(TriangleCell[] cells)
        {
            if (cells == null)
                return;

            EnsureConnectivityComponentIdCapacity(cells.Length);
            EnsureConnectivityVisitMarkCapacity(cells.Length);
            for (int i = 0; i < cachedConnectivityComponentByTriangle.Length; i++)
                cachedConnectivityComponentByTriangle[i] = -1;

            connectivityComponents.Clear();
            int token = NextConnectivityVisitToken();
            for (int triId = 0; triId < cells.Length; triId++)
            {
                TriangleCell cell = cells[triId];
                if (cell == null || !cell.alive)
                    continue;
                if (connectivityVisitMarks[triId] == token)
                    continue;

                bool hasAnchor = ExploreConnectivityComponent(cells, triId, token, -1);
                ConnectivityCacheComponent component = new ConnectivityCacheComponent();
                component.valid = true;
                component.hasAnchor = hasAnchor;
                component.triangles.AddRange(localComponentBuffer);
                int componentId = connectivityComponents.Count;
                connectivityComponents.Add(component);
                AssignConnectivityComponentMembership(componentId, component.triangles);
            }

            connectivityCacheValid = true;
        }

        void ResolveDirtyConnectivityComponent(
            TriangleCell[] cells,
            int oldComponentId,
            ConnectivityCacheComponent oldComponent,
            int componentToken)
        {
            if (cells == null || oldComponent == null)
                return;

            List<int> oldTriangles = oldComponent.triangles;
            if (oldTriangles == null || oldTriangles.Count == 0)
            {
                oldComponent.valid = false;
                oldComponent.hasAnchor = false;
                return;
            }

            List<List<int>> supportedSplits = null;
            int connectivityToken = NextConnectivityVisitToken();
            for (int i = 0; i < oldTriangles.Count; i++)
            {
                int triId = oldTriangles[i];
                if (triId < 0 || triId >= cells.Length)
                    continue;

                TriangleCell cell = cells[triId];
                if (cell == null || !cell.alive)
                {
                    cachedConnectivityComponentByTriangle[triId] = -1;
                    continue;
                }
                if (cachedConnectivityComponentByTriangle[triId] != oldComponentId)
                    continue;
                if (connectivityVisitMarks[triId] == connectivityToken)
                    continue;
                if (componentMarks[triId] == componentToken)
                    continue;

                bool hasAnchor = ExploreConnectivityComponent(cells, triId, connectivityToken, oldComponentId);
                for (int c = 0; c < localComponentBuffer.Count; c++)
                    componentMarks[localComponentBuffer[c]] = componentToken;

                if (hasAnchor)
                {
                    supportedSplits ??= new List<List<int>>(2);
                    supportedSplits.Add(new List<int>(localComponentBuffer));
                    continue;
                }

                for (int c = 0; c < localComponentBuffer.Count; c++)
                {
                    int detachedTri = localComponentBuffer[c];
                    cachedConnectivityComponentByTriangle[detachedTri] = -1;
                    detachedGroupBuffer.Add(detachedTri);
                }
            }

            oldComponent.triangles.Clear();
            oldComponent.valid = false;
            oldComponent.hasAnchor = false;

            if (supportedSplits == null || supportedSplits.Count == 0)
                return;

            AssignConnectivitySplit(oldComponentId, supportedSplits[0], true);
            for (int i = 1; i < supportedSplits.Count; i++)
                AssignConnectivitySplit(-1, supportedSplits[i], true);
        }

        void RepairCachedConnectivityComponent(
            TriangleCell[] cells,
            int oldComponentId,
            ConnectivityCacheComponent oldComponent)
        {
            if (cells == null || oldComponent == null)
                return;

            List<int> oldTriangles = oldComponent.triangles;
            if (oldTriangles == null || oldTriangles.Count == 0)
            {
                oldComponent.valid = false;
                oldComponent.hasAnchor = false;
                return;
            }

            List<List<int>> repairedSplits = null;
            List<bool> repairedAnchors = null;
            int connectivityToken = NextConnectivityVisitToken();
            for (int i = 0; i < oldTriangles.Count; i++)
            {
                int triId = oldTriangles[i];
                if (triId < 0 || triId >= cells.Length)
                    continue;

                TriangleCell cell = cells[triId];
                if (cell == null || !cell.alive)
                {
                    cachedConnectivityComponentByTriangle[triId] = -1;
                    continue;
                }
                if (cachedConnectivityComponentByTriangle[triId] != oldComponentId)
                    continue;
                if (connectivityVisitMarks[triId] == connectivityToken)
                    continue;

                bool hasAnchor = ExploreConnectivityComponent(cells, triId, connectivityToken, oldComponentId);
                repairedSplits ??= new List<List<int>>(2);
                repairedAnchors ??= new List<bool>(2);
                repairedSplits.Add(new List<int>(localComponentBuffer));
                repairedAnchors.Add(hasAnchor);
            }

            oldComponent.triangles.Clear();
            oldComponent.valid = false;
            oldComponent.hasAnchor = false;

            if (repairedSplits == null || repairedSplits.Count == 0)
                return;

            AssignConnectivitySplit(oldComponentId, repairedSplits[0], repairedAnchors[0]);
            for (int i = 1; i < repairedSplits.Count; i++)
                AssignConnectivitySplit(-1, repairedSplits[i], repairedAnchors[i]);
        }

        bool ExploreConnectivityComponent(
            TriangleCell[] cells,
            int seedTri,
            int visitToken,
            int restrictToCachedComponentId)
        {
            traversalQueue.Clear();
            localComponentBuffer.Clear();
            traversalQueue.Enqueue(seedTri);
            connectivityVisitMarks[seedTri] = visitToken;
            bool hasAnchor = false;

            int cellCount = cells.Length;
            while (traversalQueue.Count > 0)
            {
                int current = traversalQueue.Dequeue();
                if (current < 0 || current >= cellCount)
                    continue;

                TriangleCell cell = cells[current];
                if (cell == null || !cell.alive)
                    continue;
                if (restrictToCachedComponentId >= 0 && cachedConnectivityComponentByTriangle[current] != restrictToCachedComponentId)
                    continue;

                if (cell.anchored)
                    hasAnchor = true;

                localComponentBuffer.Add(current);
                if (cell.neighbors == null)
                    continue;

                for (int i = 0; i < cell.neighbors.Count; i++)
                {
                    int nei = cell.neighbors[i];
                    if (nei < 0 || nei >= cellCount)
                        continue;
                    if (connectivityVisitMarks[nei] == visitToken)
                        continue;

                    TriangleCell neiCell = cells[nei];
                    if (neiCell == null || !neiCell.alive)
                        continue;
                    if (restrictToCachedComponentId >= 0 && cachedConnectivityComponentByTriangle[nei] != restrictToCachedComponentId)
                        continue;
                    if (!context.HasIntactEdgeBetween(current, nei))
                        continue;

                    connectivityVisitMarks[nei] = visitToken;
                    traversalQueue.Enqueue(nei);
                }
            }

            return hasAnchor;
        }

        void AssignConnectivitySplit(int preferredComponentId, List<int> triangles, bool hasAnchor)
        {
            if (triangles == null || triangles.Count == 0)
                return;

            int componentId = preferredComponentId >= 0 ? preferredComponentId : connectivityComponents.Count;
            ConnectivityCacheComponent component = GetOrCreateConnectivityComponent(componentId);
            component.triangles.Clear();
            component.triangles.AddRange(triangles);
            component.valid = true;
            component.hasAnchor = hasAnchor;
            AssignConnectivityComponentMembership(componentId, component.triangles);
        }

        ConnectivityCacheComponent GetOrCreateConnectivityComponent(int componentId)
        {
            while (connectivityComponents.Count <= componentId)
                connectivityComponents.Add(new ConnectivityCacheComponent());
            return connectivityComponents[componentId];
        }

        void AssignConnectivityComponentMembership(int componentId, List<int> triangles)
        {
            if (cachedConnectivityComponentByTriangle == null || triangles == null)
                return;

            for (int i = 0; i < triangles.Count; i++)
            {
                int triId = triangles[i];
                if (triId < 0 || triId >= cachedConnectivityComponentByTriangle.Length)
                    continue;
                cachedConnectivityComponentByTriangle[triId] = componentId;
            }
        }

        void EnsureConnectivityComponentIdCapacity(int cellCount)
        {
            if (cachedConnectivityComponentByTriangle == null || cachedConnectivityComponentByTriangle.Length != cellCount)
                cachedConnectivityComponentByTriangle = new int[cellCount];
        }

        void EnsureConnectivityVisitMarkCapacity(int cellCount)
        {
            if (connectivityVisitMarks == null || connectivityVisitMarks.Length != cellCount)
            {
                connectivityVisitMarks = new int[cellCount];
                connectivityVisitToken = 1;
            }
        }

        int NextConnectivityVisitToken()
        {
            if (connectivityVisitMarks == null || connectivityVisitMarks.Length == 0)
                return 1;

            if (connectivityVisitToken == int.MaxValue)
            {
                System.Array.Clear(connectivityVisitMarks, 0, connectivityVisitMarks.Length);
                connectivityVisitToken = 1;
            }
            else
            {
                connectivityVisitToken++;
            }

            return connectivityVisitToken;
        }

        int GetCachedConnectivityComponentId(int triId)
        {
            if (cachedConnectivityComponentByTriangle == null)
                return -1;
            if (triId < 0 || triId >= cachedConnectivityComponentByTriangle.Length)
                return -1;
            return cachedConnectivityComponentByTriangle[triId];
        }
    }

}