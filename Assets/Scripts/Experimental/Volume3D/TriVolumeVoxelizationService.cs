using System.Collections.Generic;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Experimental.Volume3D
{
    public static class TriVolumeVoxelizationService
    {
        const float Epsilon = 0.000001f;

        struct Bounds2D
        {
            public float minX;
            public float maxX;
            public float minY;
            public float maxY;
        }

        public static bool TryBuildOccupancy(
            IList<Vector2> contour,
            Texture2D depthMap,
            TriVolumeGenerationSettings settings,
            out Vector3Int resolution,
            out Vector3 origin,
            out Vector3 voxelSize,
            out byte[] occupancy,
            out string error)
        {
            resolution = settings.ResolveResolution();
            origin = Vector3.zero;
            voxelSize = Vector3.one;
            occupancy = new byte[0];
            error = null;

            if (contour == null || contour.Count < 3)
            {
                error = "Volume voxelization failed: contour requires at least 3 points.";
                return false;
            }

            Bounds2D bounds = ComputeBounds(contour);
            float width = Mathf.Max(0.01f, bounds.maxX - bounds.minX);
            float height = Mathf.Max(0.01f, bounds.maxY - bounds.minY);
            float thickness = settings.ResolveThickness();
            bool useDepthMap = settings.useDepthMap && depthMap;
            float minDepthFill = settings.ResolveMinDepthFill();

            voxelSize = new Vector3(
                Mathf.Max(0.0001f, width / resolution.x),
                Mathf.Max(0.0001f, height / resolution.y),
                Mathf.Max(0.0001f, thickness / resolution.z));
            origin = new Vector3(
                bounds.minX,
                bounds.minY,
                settings.centerDepthAroundZero ? -thickness * 0.5f : 0f);

            int voxelCount = resolution.x * resolution.y * resolution.z;
            occupancy = new byte[voxelCount];
            int occupiedCount = 0;

            for (int y = 0; y < resolution.y; y++)
            {
                float worldY = bounds.minY + (y + 0.5f) * voxelSize.y;
                for (int x = 0; x < resolution.x; x++)
                {
                    float worldX = bounds.minX + (x + 0.5f) * voxelSize.x;
                    if (!PointInPolygonInclusive(new Vector2(worldX, worldY), contour))
                        continue;

                    float depth01 = 1f;
                    if (useDepthMap)
                    {
                        float u = (x + 0.5f) / resolution.x;
                        float v = (y + 0.5f) / resolution.y;
                        depth01 = depthMap.GetPixelBilinear(u, v).grayscale;
                    }

                    if (settings.invertDepthMap)
                        depth01 = 1f - depth01;

                    depth01 = Mathf.Clamp01(depth01);
                    depth01 = Mathf.Max(depth01, minDepthFill);

                    int fillDepth = Mathf.Clamp(Mathf.CeilToInt(depth01 * resolution.z), 0, resolution.z);
                    for (int z = 0; z < fillDepth; z++)
                    {
                        int idx = ToIndex(x, y, z, resolution);
                        if (occupancy[idx] != 0)
                            continue;

                        occupancy[idx] = 1;
                        occupiedCount++;
                    }
                }
            }

            if (occupiedCount <= 0)
            {
                error = "Volume voxelization failed: no occupied cells were generated from the input contour.";
                occupancy = new byte[0];
                return false;
            }

            return true;
        }

        static int ToIndex(int x, int y, int z, Vector3Int resolution)
        {
            return x + resolution.x * (y + resolution.y * z);
        }

        static Bounds2D ComputeBounds(IList<Vector2> points)
        {
            Bounds2D b = new Bounds2D
            {
                minX = points[0].x,
                maxX = points[0].x,
                minY = points[0].y,
                maxY = points[0].y
            };

            for (int i = 1; i < points.Count; i++)
            {
                Vector2 p = points[i];
                if (p.x < b.minX) b.minX = p.x;
                if (p.x > b.maxX) b.maxX = p.x;
                if (p.y < b.minY) b.minY = p.y;
                if (p.y > b.maxY) b.maxY = p.y;
            }

            return b;
        }

        static bool PointInPolygonInclusive(Vector2 p, IList<Vector2> polygon)
        {
            if (polygon == null || polygon.Count < 3)
                return false;

            bool inside = false;
            int count = polygon.Count;
            Vector2 prev = polygon[count - 1];
            for (int i = 0; i < count; i++)
            {
                Vector2 curr = polygon[i];
                if (DistancePointToSegment(p, prev, curr) <= Epsilon)
                    return true;

                bool intersect = ((curr.y > p.y) != (prev.y > p.y)) &&
                                 (p.x < (prev.x - curr.x) * (p.y - curr.y) / (prev.y - curr.y + Epsilon) + curr.x);
                if (intersect)
                    inside = !inside;
                prev = curr;
            }

            return inside;
        }

        static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq <= Epsilon)
                return Vector2.Distance(p, a);

            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            Vector2 projection = a + ab * t;
            return Vector2.Distance(p, projection);
        }
    }
}