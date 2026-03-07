using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public sealed partial class TriExplosionPreviewPredictionService
    {
        readonly List<int> predictedDamageTriangles = new List<int>(256);
        readonly List<float> predictedDamageValues = new List<float>(256);
        readonly Queue<int> traversalQueue = new Queue<int>(512);
        readonly List<int> groupBuffer = new List<int>(256);
        readonly List<int> tipRemovalBuffer = new List<int>(128);
        readonly List<int> chunkCandidateTriangles = new List<int>(1024);
        readonly List<List<int>> detachedComponentBuffers = new List<List<int>>(8);
        readonly List<float> detachedComponentAreas = new List<float>(8);

        float[] edgeStrengthShadow;
        bool[] edgeBrokenShadow;
        int[] edgeShadowMarks;
        int edgeShadowToken = 1;

        int[] supportedMarks;
        int[] groupVisitMarks;
        int[] damagedMarks;
        int[] candidateMarks;
        int supportedToken = 1;
        int groupVisitToken = 1;
        int damagedToken = 1;
        int candidateToken = 1;

        const float ChunkCandidatePaddingCells = 2.5f;
        const float ChunkCandidateMinPadding = 0.25f;
        const float ChunkCandidateFallbackRatio = 0.9f;

        int[] previewMembershipMarks;
        int[] previewRemovalMarks;
        int previewMembershipToken = 1;
        int previewRemovalToken = 1;
        int[] detachedVisitMarks;
        int[] detachedRemovedMarks;
        int detachedVisitToken = 1;
        int detachedRemovedToken = 1;

        public void BuildPreviewTriangles(
            TriVoxelMeshContext context,
            Transform meshTransform,
            TriStressPropagationService stressService,
            Vector3 worldPos,
            float radius,
            float totalDamage,
            float explosionDamageMultiplier,
            bool detachedChunkMode,
            List<int> results)
        {
            if (results == null)
                return;

            results.Clear();
            if (context == null || context.cells == null || context.vertices == null || context.edges == null || meshTransform == null || stressService == null)
                return;

            Vector3 localPos3 = meshTransform.InverseTransformPoint(worldPos);
            Vector2 localPos = new Vector2(localPos3.x, localPos3.y);
            float safeRadius = Mathf.Max(0.0001f, radius);
            float baseDamage = Mathf.Max(0f, totalDamage) * Mathf.Max(0f, explosionDamageMultiplier);

            predictedDamageTriangles.Clear();
            predictedDamageValues.Clear();
            stressService.BuildPredictedExplosionDamage(
                context.cells,
                context.vertices,
                localPos,
                safeRadius,
                baseDamage,
                context.HasIntactEdgeBetween,
                predictedDamageTriangles,
                predictedDamageValues,
                context.triangleSpatialHash2D);

            if (predictedDamageTriangles.Count == 0)
                return;

            if (detachedChunkMode)
            {
                PredictDetachedChunkRemovedTriangles(
                    context,
                    predictedDamageTriangles,
                    predictedDamageValues,
                    results);
            }
            else
            {
                PredictFractureRemovedTriangles(
                    context,
                    predictedDamageTriangles,
                    predictedDamageValues,
                    results);
            }
        }
    }
}
