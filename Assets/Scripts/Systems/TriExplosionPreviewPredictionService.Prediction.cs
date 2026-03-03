using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class TriExplosionPreviewPredictionService
{
    void PredictFractureRemovedTriangles(
        TriVoxelMeshContext context,
        List<int> damagedTriangles,
        List<float> damages,
        List<int> results)
    {
        TriangleCell[] cells = context.cells;
        List<EdgeConnection> edges = context.edges;
        if (cells == null || edges == null || results == null)
            return;

        EnsureEdgeShadowArrays(edges.Count);
        EnsureTraversalArrays(cells.Length);
        int simToken = NextEdgeShadowToken();
        int currentDamagedToken = NextDamagedToken();

        for (int i = 0; i < damagedTriangles.Count; i++)
        {
            int triId = damagedTriangles[i];
            if (triId < 0 || triId >= cells.Length)
                continue;

            TriangleCell c = cells[triId];
            if (!c.alive)
                continue;
            damagedMarks[triId] = currentDamagedToken;

            float damage = i < damages.Count ? damages[i] : 0f;
            if (damage <= 0f)
                continue;

            for (int e = 0; e < c.incidentEdges.Count; e++)
            {
                int edgeId = c.incidentEdges[e];
                if (edgeId < 0 || edgeId >= edges.Count)
                    continue;

                EnsureEdgeShadowState(edgeId, edges, simToken);
                if (edgeBrokenShadow[edgeId])
                    continue;

                edgeStrengthShadow[edgeId] -= damage;
                if (edgeStrengthShadow[edgeId] <= 0f)
                {
                    edgeStrengthShadow[edgeId] = 0f;
                    edgeBrokenShadow[edgeId] = true;
                }
            }
        }

        bool useChunkCandidates = TryBuildChunkCandidates(context, damagedTriangles, out int currentCandidateToken);
        if (useChunkCandidates && chunkCandidateTriangles.Count >= Mathf.CeilToInt(cells.Length * ChunkCandidateFallbackRatio))
            useChunkCandidates = false;

        int currentSupportedToken = NextSupportedToken();
        traversalQueue.Clear();
        if (useChunkCandidates)
            SeedSupportedFromChunkCandidates(cells, edges, simToken, currentCandidateToken, currentSupportedToken);
        else
            SeedSupportedFromAnchors(cells, currentSupportedToken);

        FloodSupported(cells, edges, simToken, useChunkCandidates, currentCandidateToken, currentSupportedToken);

        int currentGroupToken = NextGroupVisitToken();
        traversalQueue.Clear();
        if (useChunkCandidates)
        {
            for (int cId = 0; cId < chunkCandidateTriangles.Count; cId++)
            {
                int triId = chunkCandidateTriangles[cId];
                if (triId < 0 || triId >= cells.Length)
                    continue;
                if (!cells[triId].alive)
                    continue;
                if (supportedMarks[triId] == currentSupportedToken)
                    continue;
                if (groupVisitMarks[triId] == currentGroupToken)
                    continue;

                CollectFloatingGroupForPreview(
                    cells,
                    edges,
                    triId,
                    simToken,
                    currentSupportedToken,
                    currentGroupToken,
                    currentDamagedToken,
                    true,
                    currentCandidateToken,
                    results);
            }
        }
        else
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (!cells[i].alive)
                    continue;
                if (supportedMarks[i] == currentSupportedToken)
                    continue;
                if (groupVisitMarks[i] == currentGroupToken)
                    continue;

                CollectFloatingGroupForPreview(
                    cells,
                    edges,
                    i,
                    simToken,
                    currentSupportedToken,
                    currentGroupToken,
                    currentDamagedToken,
                    false,
                    0,
                    results);
            }
        }
    }

    void SeedSupportedFromAnchors(TriangleCell[] cells, int currentSupportedToken)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            if (!cells[i].alive || !cells[i].anchored)
                continue;

            supportedMarks[i] = currentSupportedToken;
            traversalQueue.Enqueue(i);
        }
    }

    void SeedSupportedFromChunkCandidates(
        TriangleCell[] cells,
        List<EdgeConnection> edges,
        int simToken,
        int currentCandidateToken,
        int currentSupportedToken)
    {
        for (int i = 0; i < chunkCandidateTriangles.Count; i++)
        {
            int triId = chunkCandidateTriangles[i];
            if (triId < 0 || triId >= cells.Length)
                continue;
            if (!cells[triId].alive || !cells[triId].anchored)
                continue;

            supportedMarks[triId] = currentSupportedToken;
            traversalQueue.Enqueue(triId);
        }

        for (int i = 0; i < chunkCandidateTriangles.Count; i++)
        {
            int triId = chunkCandidateTriangles[i];
            if (triId < 0 || triId >= cells.Length)
                continue;
            if (!cells[triId].alive)
                continue;
            if (supportedMarks[triId] == currentSupportedToken)
                continue;
            if (!HasAliveIntactNeighborOutsideCandidates(cells, edges, triId, simToken, currentCandidateToken))
                continue;

            supportedMarks[triId] = currentSupportedToken;
            traversalQueue.Enqueue(triId);
        }
    }

    void FloodSupported(
        TriangleCell[] cells,
        List<EdgeConnection> edges,
        int simToken,
        bool useChunkCandidates,
        int currentCandidateToken,
        int currentSupportedToken)
    {
        while (traversalQueue.Count > 0)
        {
            int triId = traversalQueue.Dequeue();
            TriangleCell c = cells[triId];
            for (int n = 0; n < c.neighbors.Count; n++)
            {
                int nei = c.neighbors[n];
                if (nei < 0 || nei >= cells.Length)
                    continue;
                if (!cells[nei].alive || supportedMarks[nei] == currentSupportedToken)
                    continue;
                if (useChunkCandidates && !IsCandidateTriangle(nei, currentCandidateToken))
                    continue;
                if (!IsEdgeIntactBetween(cells, edges, triId, nei, simToken))
                    continue;

                supportedMarks[nei] = currentSupportedToken;
                traversalQueue.Enqueue(nei);
            }
        }
    }

    bool IsEdgeIntactBetween(
        TriangleCell[] cells,
        List<EdgeConnection> edges,
        int triA,
        int triB,
        int simToken)
    {
        if (!TryGetSharedEdgeId(cells, edges, triA, triB, out int edgeId))
            return false;

        if (edgeShadowMarks[edgeId] == simToken)
            return !edgeBrokenShadow[edgeId];

        return !edges[edgeId].broken;
    }

    void CollectFloatingGroupForPreview(
        TriangleCell[] cells,
        List<EdgeConnection> edges,
        int seedTriId,
        int simToken,
        int currentSupportedToken,
        int currentGroupToken,
        int currentDamagedToken,
        bool useChunkCandidates,
        int currentCandidateToken,
        List<int> results)
    {
        groupBuffer.Clear();
        groupVisitMarks[seedTriId] = currentGroupToken;
        traversalQueue.Enqueue(seedTriId);
        bool intersectsDamaged = false;

        while (traversalQueue.Count > 0)
        {
            int triId = traversalQueue.Dequeue();
            groupBuffer.Add(triId);
            if (damagedMarks[triId] == currentDamagedToken)
                intersectsDamaged = true;

            TriangleCell c = cells[triId];
            for (int n = 0; n < c.neighbors.Count; n++)
            {
                int nei = c.neighbors[n];
                if (nei < 0 || nei >= cells.Length)
                    continue;
                if (!cells[nei].alive)
                    continue;
                if (supportedMarks[nei] == currentSupportedToken)
                    continue;
                if (groupVisitMarks[nei] == currentGroupToken)
                    continue;
                if (useChunkCandidates && !IsCandidateTriangle(nei, currentCandidateToken))
                    continue;
                if (!IsEdgeIntactBetween(cells, edges, triId, nei, simToken))
                    continue;

                groupVisitMarks[nei] = currentGroupToken;
                traversalQueue.Enqueue(nei);
            }
        }

        if (!intersectsDamaged)
            return;

        for (int g = 0; g < groupBuffer.Count; g++)
            results.Add(groupBuffer[g]);
    }

    static bool TryGetSharedEdgeId(
        TriangleCell[] cells,
        List<EdgeConnection> edges,
        int triA,
        int triB,
        out int edgeId)
    {
        edgeId = -1;
        if (cells == null || edges == null || triA < 0 || triB < 0 || triA >= cells.Length || triB >= cells.Length)
            return false;

        TriangleCell a = cells[triA];
        if (a.incidentEdges == null)
            return false;

        for (int i = 0; i < a.incidentEdges.Count; i++)
        {
            int id = a.incidentEdges[i];
            if (id < 0 || id >= edges.Count)
                continue;

            EdgeConnection edge = edges[id];
            int other = edge.tA == triA ? edge.tB : (edge.tB == triA ? edge.tA : -1);
            if (other != triB)
                continue;

            edgeId = id;
            return true;
        }

        return false;
    }

    void EnsureEdgeShadowState(int edgeId, List<EdgeConnection> edges, int simToken)
    {
        if (edgeShadowMarks[edgeId] == simToken)
            return;

        EdgeConnection edge = edges[edgeId];
        edgeShadowMarks[edgeId] = simToken;
        edgeStrengthShadow[edgeId] = edge.strength;
        edgeBrokenShadow[edgeId] = edge.broken;
    }

    void EnsureEdgeShadowArrays(int edgeCount)
    {
        if (edgeStrengthShadow == null || edgeStrengthShadow.Length != edgeCount)
        {
            edgeStrengthShadow = new float[edgeCount];
            edgeBrokenShadow = new bool[edgeCount];
            edgeShadowMarks = new int[edgeCount];
            edgeShadowToken = 1;
        }
    }

    int NextEdgeShadowToken()
    {
        if (edgeShadowMarks == null || edgeShadowMarks.Length == 0)
            return 1;

        if (edgeShadowToken == int.MaxValue)
        {
            Array.Clear(edgeShadowMarks, 0, edgeShadowMarks.Length);
            edgeShadowToken = 1;
        }
        else
        {
            edgeShadowToken++;
        }

        return edgeShadowToken;
    }

    void EnsureTraversalArrays(int cellCount)
    {
        if (supportedMarks == null || supportedMarks.Length != cellCount)
        {
            supportedMarks = new int[cellCount];
            supportedToken = 1;
        }

        if (groupVisitMarks == null || groupVisitMarks.Length != cellCount)
        {
            groupVisitMarks = new int[cellCount];
            groupVisitToken = 1;
        }

        if (damagedMarks == null || damagedMarks.Length != cellCount)
        {
            damagedMarks = new int[cellCount];
            damagedToken = 1;
        }

        if (candidateMarks == null || candidateMarks.Length != cellCount)
        {
            candidateMarks = new int[cellCount];
            candidateToken = 1;
        }
    }

    int NextSupportedToken()
    {
        if (supportedMarks == null || supportedMarks.Length == 0)
            return 1;

        if (supportedToken == int.MaxValue)
        {
            Array.Clear(supportedMarks, 0, supportedMarks.Length);
            supportedToken = 1;
        }
        else
        {
            supportedToken++;
        }

        return supportedToken;
    }

    int NextGroupVisitToken()
    {
        if (groupVisitMarks == null || groupVisitMarks.Length == 0)
            return 1;

        if (groupVisitToken == int.MaxValue)
        {
            Array.Clear(groupVisitMarks, 0, groupVisitMarks.Length);
            groupVisitToken = 1;
        }
        else
        {
            groupVisitToken++;
        }

        return groupVisitToken;
    }

    int NextDamagedToken()
    {
        if (damagedMarks == null || damagedMarks.Length == 0)
            return 1;

        if (damagedToken == int.MaxValue)
        {
            Array.Clear(damagedMarks, 0, damagedMarks.Length);
            damagedToken = 1;
        }
        else
        {
            damagedToken++;
        }

        return damagedToken;
    }

    int NextCandidateToken()
    {
        if (candidateMarks == null || candidateMarks.Length == 0)
            return 1;

        if (candidateToken == int.MaxValue)
        {
            Array.Clear(candidateMarks, 0, candidateMarks.Length);
            candidateToken = 1;
        }
        else
        {
            candidateToken++;
        }

        return candidateToken;
    }

    bool IsCandidateTriangle(int triId, int token)
    {
        return triId >= 0 &&
               candidateMarks != null &&
               triId < candidateMarks.Length &&
               candidateMarks[triId] == token;
    }

    bool HasAliveIntactNeighborOutsideCandidates(
        TriangleCell[] cells,
        List<EdgeConnection> edges,
        int triId,
        int simToken,
        int currentCandidateToken)
    {
        TriangleCell c = cells[triId];
        for (int n = 0; n < c.neighbors.Count; n++)
        {
            int nei = c.neighbors[n];
            if (nei < 0 || nei >= cells.Length)
                continue;
            if (!cells[nei].alive)
                continue;
            if (IsCandidateTriangle(nei, currentCandidateToken))
                continue;
            if (!IsEdgeIntactBetween(cells, edges, triId, nei, simToken))
                continue;

            return true;
        }

        return false;
    }

    bool TryBuildChunkCandidates(
        TriVoxelMeshContext context,
        List<int> damagedTriangles,
        out int currentCandidateToken)
    {
        currentCandidateToken = 0;
        chunkCandidateTriangles.Clear();
        if (context == null || context.cells == null || context.vertices == null || context.triangleSpatialHash2D == null)
            return false;
        if (damagedTriangles == null || damagedTriangles.Count == 0)
            return false;

        TriangleCell[] cells = context.cells;
        Vector3[] verts = context.vertices;
        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;
        bool hasValidDamageBounds = false;

        for (int i = 0; i < damagedTriangles.Count; i++)
        {
            int triId = damagedTriangles[i];
            if (triId < 0 || triId >= cells.Length)
                continue;
            TriangleCell c = cells[triId];
            if (!c.alive)
                continue;
            if (c.v0 < 0 || c.v0 >= verts.Length || c.v1 < 0 || c.v1 >= verts.Length || c.v2 < 0 || c.v2 >= verts.Length)
                continue;

            Vector3 a = verts[c.v0];
            Vector3 b = verts[c.v1];
            Vector3 d = verts[c.v2];
            minX = Mathf.Min(minX, a.x, b.x, d.x);
            minY = Mathf.Min(minY, a.y, b.y, d.y);
            maxX = Mathf.Max(maxX, a.x, b.x, d.x);
            maxY = Mathf.Max(maxY, a.y, b.y, d.y);
            hasValidDamageBounds = true;
        }

        if (!hasValidDamageBounds)
            return false;

        float padding = Mathf.Max(
            ChunkCandidateMinPadding,
            context.triangleSpatialHash2D.CellSize * ChunkCandidatePaddingCells);
        context.triangleSpatialHash2D.QueryAabb(
            minX - padding,
            minY - padding,
            maxX + padding,
            maxY + padding,
            chunkCandidateTriangles);

        if (chunkCandidateTriangles.Count == 0)
            return false;

        currentCandidateToken = NextCandidateToken();
        for (int i = 0; i < chunkCandidateTriangles.Count; i++)
        {
            int triId = chunkCandidateTriangles[i];
            if (triId < 0 || triId >= cells.Length)
                continue;
            candidateMarks[triId] = currentCandidateToken;
        }

        for (int i = 0; i < damagedTriangles.Count; i++)
        {
            int triId = damagedTriangles[i];
            if (triId < 0 || triId >= cells.Length)
                continue;
            if (candidateMarks[triId] == currentCandidateToken)
                continue;

            candidateMarks[triId] = currentCandidateToken;
            chunkCandidateTriangles.Add(triId);
        }

        return chunkCandidateTriangles.Count > 0;
    }
}
