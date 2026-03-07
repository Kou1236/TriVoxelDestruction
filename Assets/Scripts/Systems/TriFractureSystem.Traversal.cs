using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public partial class TriFractureSystem
    {
        public void ResolveFracture(
            int[] runtimeTriangles,
            IReadOnlyList<int> changedTriangles = null,
            IReadOnlyList<int> brokenEdges = null)
        {
            if (context.cells == null || context.edges == null)
                return;

            lastRemovedTriangles.Clear();
            BeginResolveTelemetry(changedTriangles, brokenEdges);
            TriangleCell[] cells = context.cells;

            if (TryResolveFractureWithComponentCache(cells, context.edges, runtimeTriangles, brokenEdges))
            {
                CompleteResolveTelemetry(FractureResolvePath.DirtyComponent);
                return;
            }

            InvalidateConnectivityCache();

            if (TryResolveFractureLocalized(cells, context.edges, runtimeTriangles, changedTriangles, brokenEdges))
            {
                CompleteResolveTelemetry(FractureResolvePath.Localized);
                return;
            }

            bool preferJobsTraversal = traversalBackend == TriTraversalBackendMode.JobsBurstExperimental;
            if (preferJobsTraversal &&
                ResolveFractureWithJobs(cells, context.edges, runtimeTriangles, out _))
            {
                CompleteResolveTelemetry(FractureResolvePath.FullJobs);
                return;
            }
            if (preferJobsTraversal)
                AppendResolveFallback("jobs:fallback-mainthread");

            EnsureTraversalMarkCapacity(cells.Length);
            int currentSupportedToken = NextSupportedToken();
            ComputeSupportedMarks(cells, currentSupportedToken);

            detachedGroupBuffer.Clear();
            for (int i = 0; i < cells.Length; i++)
            {
                TriangleCell c = cells[i];
                if (!c.alive)
                    continue;
                if (supportedMarks[i] == currentSupportedToken)
                    continue;

                detachedGroupBuffer.Add(i);
            }

            if (detachedGroupBuffer.Count <= 0)
            {
                CompleteResolveTelemetry(FractureResolvePath.FullGlobal);
                return;
            }

            DegenerateGroupTrianglesInMainMesh(detachedGroupBuffer, runtimeTriangles);
            CompleteResolveTelemetry(FractureResolvePath.FullGlobal);
        }

        bool TryResolveFractureLocalized(
            TriangleCell[] cells,
            List<EdgeConnection> edges,
            int[] runtimeTriangles,
            IReadOnlyList<int> changedTriangles,
            IReadOnlyList<int> brokenEdges)
        {
            if (cells == null || edges == null || runtimeTriangles == null)
            {
                AppendResolveFallback("localized:invalid-input");
                return false;
            }
            if ((changedTriangles == null || changedTriangles.Count == 0) &&
                (brokenEdges == null || brokenEdges.Count == 0))
            {
                AppendResolveFallback("localized:no-input");
                return false;
            }

            BuildLocalResolveSeedBuffer(cells, edges, changedTriangles, brokenEdges, localResolveSeedBuffer);
            RecordLocalizedTelemetry(localResolveSeedBuffer.Count, 0);
            if (localResolveSeedBuffer.Count == 0)
            {
                AppendResolveFallback("localized:no-seeds");
                return true;
            }
            if (localResolveSeedBuffer.Count > LocalResolveExpandedSeedMax)
            {
                AppendResolveFallback("localized:seed-overflow");
                return false;
            }

            EnsureComponentMarkCapacity(cells.Length);
            int token = NextComponentToken();
            detachedGroupBuffer.Clear();
            localComponentBuffer.Clear();
            int visitedTriangleCount = 0;

            int cellCount = cells.Length;
            for (int i = 0; i < localResolveSeedBuffer.Count; i++)
            {
                int seedTri = localResolveSeedBuffer[i];
                if (seedTri < 0 || seedTri >= cellCount)
                    continue;
                if (componentMarks[seedTri] == token)
                    continue;

                TriangleCell seedCell = cells[seedTri];
                if (seedCell == null || !seedCell.alive)
                    continue;

                bool supported = ExploreLocalComponentSupport(cells, seedTri, token);
                visitedTriangleCount += localComponentBuffer.Count;
                RecordLocalizedTelemetry(localResolveSeedBuffer.Count, visitedTriangleCount);
                if (visitedTriangleCount > LocalResolveVisitedMax)
                {
                    detachedGroupBuffer.Clear();
                    localComponentBuffer.Clear();
                    InvalidateConnectivityCache();
                    AppendResolveFallback("localized:visited-overflow");
                    return false;
                }

                if (supported)
                    continue;

                for (int c = 0; c < localComponentBuffer.Count; c++)
                    detachedGroupBuffer.Add(localComponentBuffer[c]);
            }

            if (detachedGroupBuffer.Count <= 0)
                return true;

            DegenerateGroupTrianglesInMainMesh(detachedGroupBuffer, runtimeTriangles);
            return true;
        }

        void BuildLocalResolveSeedBuffer(
            TriangleCell[] cells,
            List<EdgeConnection> edges,
            IReadOnlyList<int> changedTriangles,
            IReadOnlyList<int> brokenEdges,
            List<int> output)
        {
            output.Clear();
            if (cells == null || edges == null)
                return;

            int cellCount = cells.Length;
            int edgeCount = edges.Count;
            EnsureLocalResolveSeedMarkCapacity(cellCount);
            int token = NextLocalResolveSeedToken();

            if (brokenEdges != null && brokenEdges.Count > 0)
            {
                for (int i = 0; i < brokenEdges.Count; i++)
                {
                    int edgeId = brokenEdges[i];
                    if (edgeId < 0 || edgeId >= edgeCount)
                        continue;

                    EdgeConnection edge = edges[edgeId];
                    if (edge == null || !edge.broken)
                        continue;

                    TryAddLocalResolveSeed(cells, edge.tA, token, output);
                    TryAddLocalResolveSeed(cells, edge.tB, token, output);
                    if (output.Count > LocalResolveExpandedSeedMax)
                        return;
                }

                if (output.Count > 0)
                    return;
            }

            if (changedTriangles == null || changedTriangles.Count == 0)
                return;

            for (int i = 0; i < changedTriangles.Count; i++)
            {
                int triId = changedTriangles[i];
                if (triId < 0 || triId >= cellCount)
                    continue;

                TriangleCell cell = cells[triId];
                if (cell == null || !cell.alive)
                    continue;

                bool addedBrokenFrontier = false;
                if (cell.incidentEdges != null)
                {
                    for (int e = 0; e < cell.incidentEdges.Count; e++)
                    {
                        int edgeId = cell.incidentEdges[e];
                        if (edgeId < 0 || edgeId >= edgeCount)
                            continue;

                        EdgeConnection edge = edges[edgeId];
                        if (edge == null || !edge.broken)
                            continue;

                        addedBrokenFrontier = true;
                        TryAddLocalResolveSeed(cells, edge.tA, token, output);
                        TryAddLocalResolveSeed(cells, edge.tB, token, output);
                        if (output.Count > LocalResolveExpandedSeedMax)
                            return;
                    }
                }

                if (!addedBrokenFrontier && output.Count < LocalResolveSeedMax)
                    TryAddLocalResolveSeed(cells, triId, token, output);
            }
        }

        bool ExploreLocalComponentSupport(TriangleCell[] cells, int seedTri, int token)
        {
            traversalQueue.Clear();
            localComponentBuffer.Clear();
            traversalQueue.Enqueue(seedTri);
            componentMarks[seedTri] = token;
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
                    if (componentMarks[nei] == token)
                        continue;

                    TriangleCell neiCell = cells[nei];
                    if (neiCell == null || !neiCell.alive)
                        continue;
                    if (!context.HasIntactEdgeBetween(current, nei))
                        continue;

                    componentMarks[nei] = token;
                    traversalQueue.Enqueue(nei);
                }
            }

            return hasAnchor;
        }

        void EnsureTraversalMarkCapacity(int cellCount)
        {
            if (supportedMarks == null || supportedMarks.Length != cellCount)
            {
                supportedMarks = new int[cellCount];
                supportedToken = 1;
            }
        }

        void EnsureComponentMarkCapacity(int cellCount)
        {
            if (componentMarks == null || componentMarks.Length != cellCount)
            {
                componentMarks = new int[cellCount];
                componentToken = 1;
            }
        }

        void EnsureLocalResolveSeedMarkCapacity(int cellCount)
        {
            if (localResolveSeedMarks == null || localResolveSeedMarks.Length != cellCount)
            {
                localResolveSeedMarks = new int[cellCount];
                localResolveSeedToken = 1;
            }
        }

        int NextSupportedToken()
        {
            if (supportedMarks == null || supportedMarks.Length == 0)
                return 1;

            if (supportedToken == int.MaxValue)
            {
                System.Array.Clear(supportedMarks, 0, supportedMarks.Length);
                supportedToken = 1;
            }
            else
            {
                supportedToken++;
            }

            return supportedToken;
        }

        int NextComponentToken()
        {
            if (componentMarks == null || componentMarks.Length == 0)
                return 1;

            if (componentToken == int.MaxValue)
            {
                System.Array.Clear(componentMarks, 0, componentMarks.Length);
                componentToken = 1;
            }
            else
            {
                componentToken++;
            }

            return componentToken;
        }

        int NextLocalResolveSeedToken()
        {
            if (localResolveSeedMarks == null || localResolveSeedMarks.Length == 0)
                return 1;

            if (localResolveSeedToken == int.MaxValue)
            {
                System.Array.Clear(localResolveSeedMarks, 0, localResolveSeedMarks.Length);
                localResolveSeedToken = 1;
            }
            else
            {
                localResolveSeedToken++;
            }

            return localResolveSeedToken;
        }

        bool TryAddLocalResolveSeed(
            TriangleCell[] cells,
            int triId,
            int token,
            List<int> output)
        {
            if (cells == null || output == null)
                return false;
            if (triId < 0 || triId >= cells.Length)
                return false;
            if (localResolveSeedMarks == null || triId >= localResolveSeedMarks.Length)
                return false;
            if (localResolveSeedMarks[triId] == token)
                return false;

            TriangleCell cell = cells[triId];
            if (cell == null || !cell.alive)
                return false;

            localResolveSeedMarks[triId] = token;
            output.Add(triId);
            return true;
        }

        void ComputeSupportedMarks(TriangleCell[] cells, int token)
        {
            traversalQueue.Clear();
            int n = cells.Length;
            for (int i = 0; i < n; i++)
            {
                if (!cells[i].alive || !cells[i].anchored)
                    continue;

                supportedMarks[i] = token;
                traversalQueue.Enqueue(i);
            }

            while (traversalQueue.Count > 0)
            {
                int current = traversalQueue.Dequeue();
                TriangleCell cell = cells[current];

                foreach (int nei in cell.neighbors)
                {
                    if (nei < 0 || nei >= n)
                        continue;
                    if (!cells[nei].alive)
                        continue;
                    if (supportedMarks[nei] == token)
                        continue;
                    if (!context.HasIntactEdgeBetween(current, nei))
                        continue;

                    supportedMarks[nei] = token;
                    traversalQueue.Enqueue(nei);
                }
            }
        }

        void DegenerateGroupTrianglesInMainMesh(List<int> group, int[] runtimeTriangles)
        {
            TriangleCell[] cells = context.cells;

            foreach (int triId in group)
            {
                TriangleCell c = cells[triId];
                if (!c.alive)
                    continue;

                TriTopologyMutationWriter.SetAlive(c, false);
                lastRemovedTriangles.Add(triId);
                TriTipCleanupService.DegenerateTriangle(runtimeTriangles, triId, c.v0);
            }
        }
    }



}
