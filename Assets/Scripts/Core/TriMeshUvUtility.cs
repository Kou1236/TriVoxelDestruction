using UnityEngine;

namespace TriVoxel.Runtime
{
    public static class TriMeshUvUtility
    {
        public static Vector2[] GenerateBoundsUv(Vector3[] vertices)
        {
            if (vertices == null || vertices.Length == 0)
                return new Vector2[0];

            float minX = vertices[0].x;
            float maxX = vertices[0].x;
            float minY = vertices[0].y;
            float maxY = vertices[0].y;

            for (int i = 1; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i];
                if (v.x < minX) minX = v.x;
                if (v.x > maxX) maxX = v.x;
                if (v.y < minY) minY = v.y;
                if (v.y > maxY) maxY = v.y;
            }

            float sizeX = Mathf.Max(0.0001f, maxX - minX);
            float sizeY = Mathf.Max(0.0001f, maxY - minY);
            Vector2[] uv = new Vector2[vertices.Length];

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i];
                uv[i] = new Vector2(
                    Mathf.InverseLerp(minX, minX + sizeX, v.x),
                    Mathf.InverseLerp(minY, minY + sizeY, v.y));
            }

            return uv;
        }

        public static Vector2[] GenerateTextureSpaceUv(
            Vector3[] vertices,
            int textureWidth,
            int textureHeight,
            float pixelsPerUnit,
            bool centerOnImport,
            Vector2 offset)
        {
            if (vertices == null || vertices.Length == 0 || textureWidth <= 0 || textureHeight <= 0 || pixelsPerUnit <= 0.0001f)
                return GenerateBoundsUv(vertices);

            float pivotX = centerOnImport ? textureWidth * 0.5f : 0f;
            float pivotY = centerOnImport ? textureHeight * 0.5f : 0f;
            float invWidth = 1f / textureWidth;
            float invHeight = 1f / textureHeight;
            Vector2[] uv = new Vector2[vertices.Length];

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i];
                float pixelX = (v.x - offset.x) * pixelsPerUnit + pivotX;
                float pixelY = (v.y - offset.y) * pixelsPerUnit + pivotY;
                uv[i] = new Vector2(pixelX * invWidth, pixelY * invHeight);
            }

            return uv;
        }
    }
}