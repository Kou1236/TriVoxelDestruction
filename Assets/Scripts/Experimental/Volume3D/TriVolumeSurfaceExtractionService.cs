using System.Collections.Generic;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Experimental.Volume3D
{
    public static class TriVolumeSurfaceExtractionService
    {
        enum FaceDirection
        {
            NegX = 0,
            PosX = 1,
            NegY = 2,
            PosY = 3,
            NegZ = 4,
            PosZ = 5
        }

        static readonly int[,] s_CubeCornerOffsets =
        {
            { 0, 0, 0 }, // 0
            { 1, 0, 0 }, // 1
            { 1, 1, 0 }, // 2
            { 0, 1, 0 }, // 3
            { 0, 0, 1 }, // 4
            { 1, 0, 1 }, // 5
            { 1, 1, 1 }, // 6
            { 0, 1, 1 }  // 7
        };

        // Marching Cubes via tetrahedral decomposition (6 tetrahedra per cube).
        static readonly int[,] s_CubeTetrahedra =
        {
            { 0, 5, 1, 6 },
            { 0, 1, 2, 6 },
            { 0, 2, 3, 6 },
            { 0, 3, 7, 6 },
            { 0, 7, 4, 6 },
            { 0, 4, 5, 6 }
        };

        static readonly int[,] s_TetrahedronEdges =
        {
            { 0, 1 },
            { 1, 2 },
            { 2, 0 },
            { 0, 3 },
            { 1, 3 },
            { 2, 3 }
        };

        const float PositionEpsilonSq = 0.0000000001f;
        const float NormalEpsilonSq = 0.0000000001f;
        const float ScalarEpsilon = 0.000001f;

        public static bool TryBuildSurfaceMesh(
            byte[] occupancy,
            Vector3Int resolution,
            Vector3 origin,
            Vector3 voxelSize,
            TriVolumeGenerationSettings settings,
            out Vector3[] vertices,
            out int[] triangles,
            out Vector3[] normals,
            out Vector2[] uv,
            out string error)
        {
            vertices = new Vector3[0];
            triangles = new int[0];
            normals = new Vector3[0];
            uv = new Vector2[0];
            error = null;

            Vector3Int safeResolution = new Vector3Int(
                Mathf.Max(1, resolution.x),
                Mathf.Max(1, resolution.y),
                Mathf.Max(1, resolution.z));

            int expectedCount = safeResolution.x * safeResolution.y * safeResolution.z;
            if (occupancy == null || occupancy.Length != expectedCount)
            {
                error = $"Surface extraction failed: occupancy size mismatch (expected {expectedCount}, got {(occupancy == null ? 0 : occupancy.Length)}).";
                return false;
            }

            if (settings.surfaceExtractionMode == TriVolumeSurfaceExtractionMode.MarchingCubes)
            {
                return TryBuildMarchingCubesSurface(
                    occupancy,
                    safeResolution,
                    origin,
                    voxelSize,
                    settings,
                    out vertices,
                    out triangles,
                    out normals,
                    out uv,
                    out error);
            }

            return TryBuildExposedFaceSurface(
                occupancy,
                safeResolution,
                origin,
                voxelSize,
                settings.generateTwoSidedFaces,
                out vertices,
                out triangles,
                out normals,
                out uv,
                out error);
        }

        static bool TryBuildExposedFaceSurface(
            byte[] occupancy,
            Vector3Int resolution,
            Vector3 origin,
            Vector3 voxelSize,
            bool generateTwoSidedFaces,
            out Vector3[] vertices,
            out int[] triangles,
            out Vector3[] normals,
            out Vector2[] uv,
            out string error)
        {
            vertices = new Vector3[0];
            triangles = new int[0];
            normals = new Vector3[0];
            uv = new Vector2[0];
            error = null;

            List<Vector3> vertexBuffer = new List<Vector3>(4096);
            List<int> indexBuffer = new List<int>(8192);
            List<Vector3> normalBuffer = new List<Vector3>(4096);
            List<Vector2> uvBuffer = new List<Vector2>(4096);

            for (int z = 0; z < resolution.z; z++)
            {
                for (int y = 0; y < resolution.y; y++)
                {
                    for (int x = 0; x < resolution.x; x++)
                    {
                        if (!IsSolid(x, y, z, occupancy, resolution))
                            continue;

                        if (!IsSolid(x - 1, y, z, occupancy, resolution))
                            AddFace(x, y, z, FaceDirection.NegX, origin, voxelSize, generateTwoSidedFaces, vertexBuffer, indexBuffer, normalBuffer, uvBuffer);
                        if (!IsSolid(x + 1, y, z, occupancy, resolution))
                            AddFace(x, y, z, FaceDirection.PosX, origin, voxelSize, generateTwoSidedFaces, vertexBuffer, indexBuffer, normalBuffer, uvBuffer);
                        if (!IsSolid(x, y - 1, z, occupancy, resolution))
                            AddFace(x, y, z, FaceDirection.NegY, origin, voxelSize, generateTwoSidedFaces, vertexBuffer, indexBuffer, normalBuffer, uvBuffer);
                        if (!IsSolid(x, y + 1, z, occupancy, resolution))
                            AddFace(x, y, z, FaceDirection.PosY, origin, voxelSize, generateTwoSidedFaces, vertexBuffer, indexBuffer, normalBuffer, uvBuffer);
                        if (!IsSolid(x, y, z - 1, occupancy, resolution))
                            AddFace(x, y, z, FaceDirection.NegZ, origin, voxelSize, generateTwoSidedFaces, vertexBuffer, indexBuffer, normalBuffer, uvBuffer);
                        if (!IsSolid(x, y, z + 1, occupancy, resolution))
                            AddFace(x, y, z, FaceDirection.PosZ, origin, voxelSize, generateTwoSidedFaces, vertexBuffer, indexBuffer, normalBuffer, uvBuffer);
                    }
                }
            }

            if (indexBuffer.Count <= 0)
            {
                error = "Surface extraction failed: no exposed faces were generated.";
                return false;
            }

            vertices = vertexBuffer.ToArray();
            triangles = indexBuffer.ToArray();
            normals = normalBuffer.ToArray();
            uv = uvBuffer.ToArray();
            return true;
        }

        static bool TryBuildMarchingCubesSurface(
            byte[] occupancy,
            Vector3Int resolution,
            Vector3 origin,
            Vector3 voxelSize,
            TriVolumeGenerationSettings settings,
            out Vector3[] vertices,
            out int[] triangles,
            out Vector3[] normals,
            out Vector2[] uv,
            out string error)
        {
            vertices = new Vector3[0];
            triangles = new int[0];
            normals = new Vector3[0];
            uv = new Vector2[0];
            error = null;

            int cornerResX = resolution.x + 1;
            int cornerResY = resolution.y + 1;
            int cornerResZ = resolution.z + 1;
            Vector3Int cornerResolution = new Vector3Int(cornerResX, cornerResY, cornerResZ);

            float[] cornerScalar = BuildCornerScalarField(
                occupancy,
                resolution,
                cornerResolution,
                settings.ResolveScalarNoiseAmplitude(),
                settings.ResolveScalarNoiseFrequency(),
                settings.scalarNoiseSeed);

            float isoLevel = settings.ResolveIsoLevel();
            Vector3 volumeSize = new Vector3(
                resolution.x * voxelSize.x,
                resolution.y * voxelSize.y,
                resolution.z * voxelSize.z);
            Vector3 volumeCenter = origin + volumeSize * 0.5f;

            List<Vector3> vertexBuffer = new List<Vector3>(8192);
            List<int> indexBuffer = new List<int>(16384);
            List<Vector3> normalBuffer = new List<Vector3>(8192);
            List<Vector2> uvBuffer = new List<Vector2>(8192);

            Vector3[] cubeCorners = new Vector3[8];
            float[] cubeValues = new float[8];
            Vector3[] polygonPoints = new Vector3[6];
            float[] polygonAngles = new float[6];

            for (int z = 0; z < resolution.z; z++)
            {
                for (int y = 0; y < resolution.y; y++)
                {
                    for (int x = 0; x < resolution.x; x++)
                    {
                        FillCubeCornersAndValues(
                            x,
                            y,
                            z,
                            origin,
                            voxelSize,
                            cornerResolution,
                            cornerScalar,
                            cubeCorners,
                            cubeValues);

                        for (int t = 0; t < 6; t++)
                        {
                            int polygonCount = 0;

                            for (int e = 0; e < 6; e++)
                            {
                                int localA = s_TetrahedronEdges[e, 0];
                                int localB = s_TetrahedronEdges[e, 1];
                                int cornerA = s_CubeTetrahedra[t, localA];
                                int cornerB = s_CubeTetrahedra[t, localB];

                                float scalarA = cubeValues[cornerA];
                                float scalarB = cubeValues[cornerB];
                                bool insideA = scalarA >= isoLevel;
                                bool insideB = scalarB >= isoLevel;
                                if (insideA == insideB)
                                    continue;

                                float denom = scalarB - scalarA;
                                float lerp = Mathf.Abs(denom) <= ScalarEpsilon
                                    ? 0.5f
                                    : Mathf.Clamp01((isoLevel - scalarA) / denom);
                                Vector3 hit = Vector3.Lerp(cubeCorners[cornerA], cubeCorners[cornerB], lerp);
                                AddUniquePoint(polygonPoints, ref polygonCount, hit);
                            }

                            if (polygonCount < 3)
                                continue;

                            SortPolygonPoints(polygonPoints, polygonCount, polygonAngles);
                            for (int i = 1; i < polygonCount - 1; i++)
                            {
                                AddOrientedTriangle(
                                    polygonPoints[0],
                                    polygonPoints[i],
                                    polygonPoints[i + 1],
                                    volumeCenter,
                                    origin,
                                    volumeSize,
                                    settings.generateTwoSidedFaces,
                                    vertexBuffer,
                                    indexBuffer,
                                    normalBuffer,
                                    uvBuffer);
                            }
                        }
                    }
                }
            }

            if (indexBuffer.Count <= 0)
            {
                error = "Marching cubes extraction failed: no surface triangles were generated.";
                return false;
            }

            vertices = vertexBuffer.ToArray();
            triangles = indexBuffer.ToArray();
            normals = normalBuffer.ToArray();
            uv = uvBuffer.ToArray();
            return true;
        }

        static void FillCubeCornersAndValues(
            int x,
            int y,
            int z,
            Vector3 origin,
            Vector3 voxelSize,
            Vector3Int cornerResolution,
            float[] cornerScalar,
            Vector3[] cubeCorners,
            float[] cubeValues)
        {
            for (int i = 0; i < 8; i++)
            {
                int cx = x + s_CubeCornerOffsets[i, 0];
                int cy = y + s_CubeCornerOffsets[i, 1];
                int cz = z + s_CubeCornerOffsets[i, 2];

                cubeCorners[i] = new Vector3(
                    origin.x + cx * voxelSize.x,
                    origin.y + cy * voxelSize.y,
                    origin.z + cz * voxelSize.z);
                cubeValues[i] = cornerScalar[ToIndex(cx, cy, cz, cornerResolution)];
            }
        }

        static float[] BuildCornerScalarField(
            byte[] occupancy,
            Vector3Int cellResolution,
            Vector3Int cornerResolution,
            float noiseAmplitude,
            float noiseFrequency,
            int noiseSeed)
        {
            int count = cornerResolution.x * cornerResolution.y * cornerResolution.z;
            float[] scalar = new float[count];

            for (int z = 0; z < cornerResolution.z; z++)
            {
                for (int y = 0; y < cornerResolution.y; y++)
                {
                    for (int x = 0; x < cornerResolution.x; x++)
                    {
                        int solid = 0;
                        int samples = 0;

                        for (int oz = 0; oz <= 1; oz++)
                        {
                            int cz = z - oz;
                            if (cz < 0 || cz >= cellResolution.z)
                                continue;

                            for (int oy = 0; oy <= 1; oy++)
                            {
                                int cy = y - oy;
                                if (cy < 0 || cy >= cellResolution.y)
                                    continue;

                                for (int ox = 0; ox <= 1; ox++)
                                {
                                    int cx = x - ox;
                                    if (cx < 0 || cx >= cellResolution.x)
                                        continue;

                                    samples++;
                                    if (occupancy[ToIndex(cx, cy, cz, cellResolution)] != 0)
                                        solid++;
                                }
                            }
                        }

                        float density = samples > 0 ? solid / (float)samples : 0f;
                        if (noiseAmplitude > 0f)
                        {
                            float nx = x / Mathf.Max(1f, cellResolution.x);
                            float ny = y / Mathf.Max(1f, cellResolution.y);
                            float nz = z / Mathf.Max(1f, cellResolution.z);
                            float noise = SampleValueNoise3D(nx * noiseFrequency, ny * noiseFrequency, nz * noiseFrequency, noiseSeed);
                            density = Mathf.Clamp01(density + (noise * 2f - 1f) * noiseAmplitude);
                        }

                        scalar[ToIndex(x, y, z, cornerResolution)] = density;
                    }
                }
            }

            return scalar;
        }

        static float SampleValueNoise3D(float x, float y, float z, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            int z0 = Mathf.FloorToInt(z);
            int x1 = x0 + 1;
            int y1 = y0 + 1;
            int z1 = z0 + 1;

            float tx = x - x0;
            float ty = y - y0;
            float tz = z - z0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            tz = tz * tz * (3f - 2f * tz);

            float c000 = HashToUnitFloat(x0, y0, z0, seed);
            float c100 = HashToUnitFloat(x1, y0, z0, seed);
            float c010 = HashToUnitFloat(x0, y1, z0, seed);
            float c110 = HashToUnitFloat(x1, y1, z0, seed);
            float c001 = HashToUnitFloat(x0, y0, z1, seed);
            float c101 = HashToUnitFloat(x1, y0, z1, seed);
            float c011 = HashToUnitFloat(x0, y1, z1, seed);
            float c111 = HashToUnitFloat(x1, y1, z1, seed);

            float c00 = Mathf.Lerp(c000, c100, tx);
            float c10 = Mathf.Lerp(c010, c110, tx);
            float c01 = Mathf.Lerp(c001, c101, tx);
            float c11 = Mathf.Lerp(c011, c111, tx);
            float c0 = Mathf.Lerp(c00, c10, ty);
            float c1 = Mathf.Lerp(c01, c11, ty);
            return Mathf.Lerp(c0, c1, tz);
        }

        static float HashToUnitFloat(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791) ^ (uint)seed;
                h ^= h >> 13;
                h *= 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        static void AddUniquePoint(Vector3[] points, ref int count, Vector3 value)
        {
            for (int i = 0; i < count; i++)
            {
                if ((points[i] - value).sqrMagnitude <= PositionEpsilonSq)
                    return;
            }

            if (count >= points.Length)
                return;

            points[count] = value;
            count++;
        }

        static void SortPolygonPoints(Vector3[] points, int count, float[] angleScratch)
        {
            if (count <= 3)
                return;

            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < count; i++)
                centroid += points[i];
            centroid /= count;

            Vector3 normal = Vector3.Cross(points[1] - points[0], points[2] - points[0]);
            if (normal.sqrMagnitude <= NormalEpsilonSq && count > 3)
                normal = Vector3.Cross(points[2] - points[0], points[3] - points[0]);
            if (normal.sqrMagnitude <= NormalEpsilonSq)
                normal = Vector3.forward;
            normal.Normalize();

            Vector3 axisX = points[0] - centroid;
            if (axisX.sqrMagnitude <= NormalEpsilonSq)
                axisX = points[1] - centroid;
            if (axisX.sqrMagnitude <= NormalEpsilonSq)
                axisX = Vector3.right;
            axisX.Normalize();

            Vector3 axisY = Vector3.Cross(normal, axisX);
            if (axisY.sqrMagnitude <= NormalEpsilonSq)
                axisY = Vector3.up;
            axisY.Normalize();

            for (int i = 0; i < count; i++)
            {
                Vector3 dir = points[i] - centroid;
                float px = Vector3.Dot(dir, axisX);
                float py = Vector3.Dot(dir, axisY);
                angleScratch[i] = Mathf.Atan2(py, px);
            }

            for (int i = 1; i < count; i++)
            {
                float angle = angleScratch[i];
                Vector3 point = points[i];
                int j = i - 1;
                while (j >= 0 && angleScratch[j] > angle)
                {
                    angleScratch[j + 1] = angleScratch[j];
                    points[j + 1] = points[j];
                    j--;
                }
                angleScratch[j + 1] = angle;
                points[j + 1] = point;
            }
        }

        static void AddOrientedTriangle(
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3 volumeCenter,
            Vector3 volumeOrigin,
            Vector3 volumeSize,
            bool generateTwoSidedFaces,
            List<Vector3> vertices,
            List<int> triangles,
            List<Vector3> normals,
            List<Vector2> uv)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude <= NormalEpsilonSq)
                return;

            Vector3 centroid = (a + b + c) * (1f / 3f);
            if (Vector3.Dot(n, centroid - volumeCenter) < 0f)
            {
                Vector3 t = b;
                b = c;
                c = t;
                n = -n;
            }

            n.Normalize();
            AddTriangleRaw(a, b, c, n, volumeOrigin, volumeSize, vertices, triangles, normals, uv);

            if (generateTwoSidedFaces)
                AddTriangleRaw(a, c, b, -n, volumeOrigin, volumeSize, vertices, triangles, normals, uv);
        }

        static void AddTriangleRaw(
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3 n,
            Vector3 volumeOrigin,
            Vector3 volumeSize,
            List<Vector3> vertices,
            List<int> triangles,
            List<Vector3> normals,
            List<Vector2> uv)
        {
            int baseIndex = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);

            normals.Add(n);
            normals.Add(n);
            normals.Add(n);

            uv.Add(BuildUv(a, volumeOrigin, volumeSize));
            uv.Add(BuildUv(b, volumeOrigin, volumeSize));
            uv.Add(BuildUv(c, volumeOrigin, volumeSize));

            triangles.Add(baseIndex + 0);
            triangles.Add(baseIndex + 1);
            triangles.Add(baseIndex + 2);
        }

        static Vector2 BuildUv(Vector3 p, Vector3 volumeOrigin, Vector3 volumeSize)
        {
            float u = volumeSize.x > ScalarEpsilon ? (p.x - volumeOrigin.x) / volumeSize.x : 0f;
            float v = volumeSize.y > ScalarEpsilon ? (p.y - volumeOrigin.y) / volumeSize.y : 0f;
            return new Vector2(Mathf.Clamp01(u), Mathf.Clamp01(v));
        }

        static bool IsSolid(int x, int y, int z, byte[] occupancy, Vector3Int resolution)
        {
            if (x < 0 || y < 0 || z < 0 || x >= resolution.x || y >= resolution.y || z >= resolution.z)
                return false;

            return occupancy[ToIndex(x, y, z, resolution)] != 0;
        }

        static int ToIndex(int x, int y, int z, Vector3Int resolution)
        {
            return x + resolution.x * (y + resolution.y * z);
        }

        static void AddFace(
            int x,
            int y,
            int z,
            FaceDirection direction,
            Vector3 origin,
            Vector3 voxelSize,
            bool generateTwoSidedFaces,
            List<Vector3> vertices,
            List<int> triangles,
            List<Vector3> normals,
            List<Vector2> uv)
        {
            float x0 = origin.x + x * voxelSize.x;
            float y0 = origin.y + y * voxelSize.y;
            float z0 = origin.z + z * voxelSize.z;
            float x1 = x0 + voxelSize.x;
            float y1 = y0 + voxelSize.y;
            float z1 = z0 + voxelSize.z;

            Vector3 a;
            Vector3 b;
            Vector3 c;
            Vector3 d;
            Vector3 normal;

            switch (direction)
            {
                case FaceDirection.NegX:
                    a = new Vector3(x0, y0, z0);
                    b = new Vector3(x0, y1, z0);
                    c = new Vector3(x0, y1, z1);
                    d = new Vector3(x0, y0, z1);
                    normal = Vector3.left;
                    break;
                case FaceDirection.PosX:
                    a = new Vector3(x1, y0, z1);
                    b = new Vector3(x1, y1, z1);
                    c = new Vector3(x1, y1, z0);
                    d = new Vector3(x1, y0, z0);
                    normal = Vector3.right;
                    break;
                case FaceDirection.NegY:
                    a = new Vector3(x0, y0, z1);
                    b = new Vector3(x1, y0, z1);
                    c = new Vector3(x1, y0, z0);
                    d = new Vector3(x0, y0, z0);
                    normal = Vector3.down;
                    break;
                case FaceDirection.PosY:
                    a = new Vector3(x0, y1, z0);
                    b = new Vector3(x1, y1, z0);
                    c = new Vector3(x1, y1, z1);
                    d = new Vector3(x0, y1, z1);
                    normal = Vector3.up;
                    break;
                case FaceDirection.NegZ:
                    a = new Vector3(x0, y0, z0);
                    b = new Vector3(x1, y0, z0);
                    c = new Vector3(x1, y1, z0);
                    d = new Vector3(x0, y1, z0);
                    normal = Vector3.back;
                    break;
                default:
                    a = new Vector3(x0, y1, z1);
                    b = new Vector3(x1, y1, z1);
                    c = new Vector3(x1, y0, z1);
                    d = new Vector3(x0, y0, z1);
                    normal = Vector3.forward;
                    break;
            }

            int baseIndex = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);

            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);

            uv.Add(new Vector2(0f, 0f));
            uv.Add(new Vector2(0f, 1f));
            uv.Add(new Vector2(1f, 1f));
            uv.Add(new Vector2(1f, 0f));

            triangles.Add(baseIndex + 0);
            triangles.Add(baseIndex + 1);
            triangles.Add(baseIndex + 2);
            triangles.Add(baseIndex + 0);
            triangles.Add(baseIndex + 2);
            triangles.Add(baseIndex + 3);

            if (generateTwoSidedFaces)
            {
                triangles.Add(baseIndex + 0);
                triangles.Add(baseIndex + 2);
                triangles.Add(baseIndex + 1);
                triangles.Add(baseIndex + 0);
                triangles.Add(baseIndex + 3);
                triangles.Add(baseIndex + 2);
            }
        }
    }
}