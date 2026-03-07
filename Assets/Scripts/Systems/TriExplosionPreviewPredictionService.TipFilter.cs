using System;
using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public sealed partial class TriExplosionPreviewPredictionService
    {
        public void FilterOutProtrudingTips(
            TriVoxelMeshContext context,
            float minCenterY,
            int iterations,
            List<int> triangles)
        {
            if (context == null || context.cells == null || context.vertices == null || triangles == null || triangles.Count == 0)
                return;

            TriangleCell[] cells = context.cells;
            Vector3[] verts = context.vertices;
            EnsurePreviewMarkArrays(cells.Length);

            int membershipToken = NextMembershipToken();
            for (int i = 0; i < triangles.Count; i++)
            {
                int triId = triangles[i];
                if (triId < 0 || triId >= cells.Length)
                    continue;
                if (!cells[triId].alive)
                    continue;
                previewMembershipMarks[triId] = membershipToken;
            }

            float globalMinY = float.MaxValue;
            for (int i = 0; i < verts.Length; i++)
                globalMinY = Mathf.Min(globalMinY, verts[i].y);

            float heightThreshold = globalMinY + Mathf.Max(0f, minCenterY);
            int loopCount = Mathf.Max(1, iterations);

            for (int it = 0; it < loopCount; it++)
            {
                tipRemovalBuffer.Clear();
                int removalToken = NextRemovalToken();

                for (int i = 0; i < triangles.Count; i++)
                {
                    int triId = triangles[i];
                    if (triId < 0 || triId >= cells.Length)
                        continue;
                    if (previewMembershipMarks[triId] != membershipToken)
                        continue;

                    TriangleCell c = cells[triId];
                    if (!c.alive || c.anchored)
                        continue;

                    float centerY = (verts[c.v0].y + verts[c.v1].y + verts[c.v2].y) / 3f;
                    if (centerY < heightThreshold)
                        continue;

                    int connectedNeighborCount = 0;
                    for (int n = 0; n < c.neighbors.Count; n++)
                    {
                        int nei = c.neighbors[n];
                        if (nei < 0 || nei >= cells.Length)
                            continue;
                        if (previewMembershipMarks[nei] != membershipToken)
                            continue;
                        if (!cells[nei].alive)
                            continue;
                        if (!context.HasIntactEdgeBetween(triId, nei))
                            continue;
                        connectedNeighborCount++;
                    }

                    if (connectedNeighborCount <= 1)
                    {
                        tipRemovalBuffer.Add(triId);
                        previewRemovalMarks[triId] = removalToken;
                    }
                }

                if (tipRemovalBuffer.Count == 0)
                    break;

                for (int i = 0; i < tipRemovalBuffer.Count; i++)
                    previewMembershipMarks[tipRemovalBuffer[i]] = 0;

                int write = 0;
                for (int i = 0; i < triangles.Count; i++)
                {
                    int triId = triangles[i];
                    if (triId < 0 || triId >= cells.Length)
                        continue;
                    if (previewRemovalMarks[triId] == removalToken)
                        continue;
                    triangles[write++] = triId;
                }

                if (write < triangles.Count)
                    triangles.RemoveRange(write, triangles.Count - write);
            }
        }

        void EnsurePreviewMarkArrays(int size)
        {
            if (previewMembershipMarks == null || previewMembershipMarks.Length != size)
            {
                previewMembershipMarks = new int[size];
                previewMembershipToken = 1;
            }

            if (previewRemovalMarks == null || previewRemovalMarks.Length != size)
            {
                previewRemovalMarks = new int[size];
                previewRemovalToken = 1;
            }
        }

        int NextMembershipToken()
        {
            if (previewMembershipMarks == null || previewMembershipMarks.Length == 0)
                return 1;

            if (previewMembershipToken == int.MaxValue)
            {
                Array.Clear(previewMembershipMarks, 0, previewMembershipMarks.Length);
                previewMembershipToken = 1;
            }
            else
            {
                previewMembershipToken++;
            }

            return previewMembershipToken;
        }

        int NextRemovalToken()
        {
            if (previewRemovalMarks == null || previewRemovalMarks.Length == 0)
                return 1;

            if (previewRemovalToken == int.MaxValue)
            {
                Array.Clear(previewRemovalMarks, 0, previewRemovalMarks.Length);
                previewRemovalToken = 1;
            }
            else
            {
                previewRemovalToken++;
            }

            return previewRemovalToken;
        }
    }
}