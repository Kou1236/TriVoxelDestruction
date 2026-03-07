using UnityEngine;

namespace TriVoxel.Runtime
{
    public static class TriScaleNormalizationUtil
    {
        const float MinRange = 0.0001f;

        public static float ComputeYRange(Vector3[] vertices)
        {
            if (vertices == null || vertices.Length == 0)
                return 1f;

            float minY = float.MaxValue;
            float maxY = float.MinValue;
            for (int i = 0; i < vertices.Length; i++)
            {
                float y = vertices[i].y;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }

            return Mathf.Max(MinRange, maxY - minY);
        }

        public static float ScaleByTerrainHeight(
            float authoredWorldValue,
            float terrainHeight,
            bool useTerrainRelativeThresholds,
            float referenceHeight)
        {
            float v = Mathf.Max(0f, authoredWorldValue);
            if (!useTerrainRelativeThresholds)
                return v;

            float safeTerrainHeight = Mathf.Max(MinRange, terrainHeight);
            float safeReferenceHeight = Mathf.Max(MinRange, referenceHeight);
            return v * (safeTerrainHeight / safeReferenceHeight);
        }
    }
}