using System.Collections.Generic;
using UnityEngine;

public partial class TriFractureSystem
{
    public void ResolveFracture(int[] runtimeTriangles, IReadOnlyList<int> changedTriangles = null)
    {
        if (context.cells == null || context.edges == null)
            return;

        lastRemovedTriangles.Clear();
        TriangleCell[] cells = context.cells;

        if (TryResolveFractureLocalized(cells, context.edges, runtimeTriangles, changedTriangles))
            return;

        bool preferJobsTraversal = traversalBackend == TriTraversalBackendMode.JobsBurstExperimental;
        if (preferJobsTraversal &&
            ResolveFractureWithJobs(cells, context.edges, runtimeTriangles, out _))
        {
            return;
        }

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
            return;

        DegenerateGroupTrianglesInMainMesh(detachedGroupBuffer, runtimeTriangles);
    }

    bool TryResolveFractureLocalized(
        TriangleCell[] cells,
        List<EdgeConnection> edges,
        int[] runtimeTriangles,
        IReadOnlyList<int> changedTriangles)
    {
        if (cells == null || edges == null || runtimeTriangles == null)
            return false;
        if (changedTriangles == null || changedTriangles.Count == 0)
            return false;
        if (changedTriangles.Count > LocalResolveSeedMax)
            return false;

        BuildLocalResolveSeedBuffer(cells, edges, changedTriangles, localResolveSeedBuffer);
        if (localResolveSeedBuffer.Count == 0)
            return true;
        if (localResolveSeedBuffer.Count > LocalResolveExpandedSeedMax)
            return false;

        EnsureComponentMarkCapacity(cells.Length);
        int token = NextComponentToken();
        detachedGroupBuffer.Clear();
        localComponentBuffer.Clear();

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
        List<int> output)
    {
        output.Clear();
        if (changedTriangles == null || changedTriangles.Count == 0)
            return;

        int cellCount = cells != null ? cells.Length : 0;
        int edgeCount = edges != null ? edges.Count : 0;
        for (int i = 0; i < changedTriangles.Count; i++)
        {
            int triId = changedTriangles[i];
            if (triId < 0 || triId >= cellCount)
                continue;

            output.Add(triId);
            TriangleCell cell = cells[triId];
            if (cell == null || cell.incidentEdges == null)
                continue;

            for (int e = 0; e < cell.incidentEdges.Count; e++)
            {
                int edgeId = cell.incidentEdges[e];
                if (edgeId < 0 || edgeId >= edgeCount)
                    continue;

                EdgeConnection edge = edges[edgeId];
                if (edge == null || !edge.broken)
                    continue;

                if (edge.tA >= 0 && edge.tA < cellCount)
                    output.Add(edge.tA);
                if (edge.tB >= 0 && edge.tB < cellCount)
                    output.Add(edge.tB);
            }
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

            c.alive = false;
            lastRemovedTriangles.Add(triId);
            TriTipCleanupService.DegenerateTriangle(runtimeTriangles, triId, c.v0);
        }
    }
}


