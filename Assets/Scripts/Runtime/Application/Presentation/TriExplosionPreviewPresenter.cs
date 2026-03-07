using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime.Application.Presentation
{
    public sealed class TriExplosionPreviewPresenter
    {
        readonly TriExplosionPreviewPredictionService predictionService = new TriExplosionPreviewPredictionService();
        readonly TriExplosionPreviewOverlayService overlayService = new TriExplosionPreviewOverlayService();
        readonly List<int> previewTriangles = new List<int>(256);

        public void Prime(Transform owner)
        {
            overlayService.Prime(owner);
        }

        public void Show(
            Transform owner,
            TriVoxelMeshContext context,
            TriStressPropagationService stressService,
            Vector3 worldPos,
            float radius,
            float totalDamage,
            float explosionDamageMultiplier,
            bool detachedChunkMode,
            float tipCleanupMinCenterY,
            float depthOffset,
            Color color)
        {
            if (!owner || context == null || context.cells == null || context.vertices == null || stressService == null)
            {
                Clear();
                return;
            }

            predictionService.BuildPreviewTriangles(
                context,
                owner,
                stressService,
                worldPos,
                Mathf.Max(0.0001f, radius),
                Mathf.Max(0f, totalDamage),
                explosionDamageMultiplier,
                detachedChunkMode,
                previewTriangles);
            predictionService.FilterOutProtrudingTips(
                context,
                Mathf.Max(0f, tipCleanupMinCenterY),
                1,
                previewTriangles);

            if (previewTriangles.Count == 0)
            {
                Clear();
                return;
            }

            overlayService.Show(
                owner,
                context,
                previewTriangles,
                depthOffset,
                color);
        }

        public void Clear()
        {
            overlayService.Clear();
        }

        public void Dispose()
        {
            overlayService.Dispose();
        }
    }
}
