using System.Collections.Generic;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Experimental.Volume3D
{
    public static class TriVolumeIsosurfaceStuffingService
    {
        struct FaceKey : System.IEquatable<FaceKey>
        {
            public readonly int a;
            public readonly int b;
            public readonly int c;

            public FaceKey(int i0, int i1, int i2)
            {
                if (i0 > i1)
                    Swap(ref i0, ref i1);
                if (i1 > i2)
                    Swap(ref i1, ref i2);
                if (i0 > i1)
                    Swap(ref i0, ref i1);

                a = i0;
                b = i1;
                c = i2;
            }

            public bool Equals(FaceKey other)
            {
                return a == other.a && b == other.b && c == other.c;
            }

            public override bool Equals(object obj)
            {
                return obj is FaceKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = a * 73856093;
                    h ^= b * 19349663;
                    h ^= c * 83492791;
                    return h;
                }
            }

            static void Swap(ref int x, ref int y)
            {
                int t = x;
                x = y;
                y = t;
            }
        }

        struct FaceRef
        {
            public int tetraIndex;
            public int count;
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

        static readonly int[,] s_FaceCornerQuads =
        {
            { 0, 3, 7, 4 }, // -X
            { 1, 5, 6, 2 }, // +X
            { 0, 4, 5, 1 }, // -Y
            { 3, 2, 6, 7 }, // +Y
            { 0, 1, 2, 3 }, // -Z
            { 4, 7, 6, 5 }  // +Z
        };

        const float ScalarEpsilon = 0.000001f;

        public static bool TryBuildTetraVolume(
            byte[] occupancy,
            Vector3Int resolution,
            Vector3 origin,
            Vector3 voxelSize,
            TriVolumeGenerationSettings settings,
            Vector3[] referenceSurfaceVertices,
            int[] referenceSurfaceTriangles,
            out Vector3[] tetraVertices,
            out int[] tetrahedra,
            out string error)
        {
            tetraVertices = new Vector3[0];
            tetrahedra = new int[0];
            error = null;

            Vector3Int safeResolution = new Vector3Int(
                Mathf.Max(1, resolution.x),
                Mathf.Max(1, resolution.y),
                Mathf.Max(1, resolution.z));
            int expectedCount = safeResolution.x * safeResolution.y * safeResolution.z;
            if (occupancy == null || occupancy.Length != expectedCount)
            {
                error = $"Tetra volume build failed: occupancy size mismatch (expected {expectedCount}, got {(occupancy == null ? 0 : occupancy.Length)}).";
                return false;
            }
            bool strictBoundaryConformance = settings.ResolveStrictMatchMarchingCubesBoundary();

            Vector3Int tetraCellResolution = safeResolution;
            Vector3 tetraVoxelSize = voxelSize;
            byte[] tetraOccupancy = occupancy;
            if (settings.ResolveUseIndependentTetraCellSize())
            {
                Vector3Int stride = ComputeTetraStride(voxelSize, settings.ResolveTetraCellSizeWorld());
                if (stride.x > 1 || stride.y > 1 || stride.z > 1)
                {
                    tetraCellResolution = new Vector3Int(
                        CeilDiv(safeResolution.x, stride.x),
                        CeilDiv(safeResolution.y, stride.y),
                        CeilDiv(safeResolution.z, stride.z));
                    tetraVoxelSize = new Vector3(
                        voxelSize.x * stride.x,
                        voxelSize.y * stride.y,
                        voxelSize.z * stride.z);
                    tetraOccupancy = BuildCoarseOccupancy(
                        occupancy,
                        safeResolution,
                        tetraCellResolution,
                        stride,
                        strictBoundaryConformance
                            ? 0.01f
                            : settings.ResolveTetraCellFillRatioThreshold());
                }
            }

            int cornerResX = tetraCellResolution.x + 1;
            int cornerResY = tetraCellResolution.y + 1;
            int cornerResZ = tetraCellResolution.z + 1;
            Vector3Int cornerResolution = new Vector3Int(cornerResX, cornerResY, cornerResZ);

            float[] cornerScalar = BuildCornerScalarField(
                tetraOccupancy,
                tetraCellResolution,
                cornerResolution,
                settings.ResolveScalarNoiseAmplitude(),
                settings.ResolveScalarNoiseFrequency(),
                settings.scalarNoiseSeed);

            int cornerCount = cornerResX * cornerResY * cornerResZ;
            int centerCount = tetraCellResolution.x * tetraCellResolution.y * tetraCellResolution.z;
            Vector3[] allVertices = new Vector3[cornerCount + centerCount];

            FillCornerVertices(allVertices, origin, tetraVoxelSize, cornerResolution);
            FillCenterVertices(allVertices, cornerCount, origin, tetraVoxelSize, tetraCellResolution);
            bool[] boundaryVertexFlags = BuildBoundaryVertexFlags(
                tetraOccupancy,
                tetraCellResolution,
                cornerResolution,
                cornerCount,
                centerCount);

            Vector3 fineDomainMin = origin;
            Vector3 fineDomainMax = origin + new Vector3(
                safeResolution.x * voxelSize.x,
                safeResolution.y * voxelSize.y,
                safeResolution.z * voxelSize.z);

            float iso = settings.ResolveIsoLevel();
            float insideThreshold = settings.ResolveTetraInsideThreshold();
            float porosity = settings.ResolveTetraInteriorPorosity();
            if (strictBoundaryConformance)
                porosity = 0f;
            float porosityFreq = settings.ResolveTetraInteriorPorosityFrequency();
            int porositySeed = settings.tetraInteriorPorositySeed;
            int boundaryProtect = settings.ResolveTetraBoundaryProtectionRings();

            List<int> tetIndexBuffer = new List<int>(tetraCellResolution.x * tetraCellResolution.y * tetraCellResolution.z * 16);
            int[] localCornerVertex = new int[8];
            float[] localCornerScalar = new float[8];

            for (int z = 0; z < tetraCellResolution.z; z++)
            {
                for (int y = 0; y < tetraCellResolution.y; y++)
                {
                    for (int x = 0; x < tetraCellResolution.x; x++)
                    {
                        int centerVertex = cornerCount + ToIndex(x, y, z, tetraCellResolution);
                        float centerScalar = tetraOccupancy[ToIndex(x, y, z, tetraCellResolution)] != 0 ? 1f : 0f;
                        for (int i = 0; i < 8; i++)
                        {
                            int cx = x + s_CubeCornerOffsets[i, 0];
                            int cy = y + s_CubeCornerOffsets[i, 1];
                            int cz = z + s_CubeCornerOffsets[i, 2];
                            int cornerVertex = ToIndex(cx, cy, cz, cornerResolution);
                            localCornerVertex[i] = cornerVertex;
                            localCornerScalar[i] = cornerScalar[cornerVertex];
                        }

                        for (int face = 0; face < 6; face++)
                        {
                            int a = s_FaceCornerQuads[face, 0];
                            int b = s_FaceCornerQuads[face, 1];
                            int c = s_FaceCornerQuads[face, 2];
                            int d = s_FaceCornerQuads[face, 3];

                            // Consistent face triangulation for conformity.
                            AddTetraCandidate(
                                centerVertex,
                                localCornerVertex[a], localCornerVertex[b], localCornerVertex[c],
                                centerScalar,
                                localCornerScalar[a], localCornerScalar[b], localCornerScalar[c],
                                insideThreshold,
                                iso,
                                x, y, z,
                                tetraCellResolution,
                                boundaryProtect,
                                porosity,
                                porosityFreq,
                                porositySeed,
                                allVertices,
                                occupancy,
                                safeResolution,
                                origin,
                                voxelSize,
                                tetIndexBuffer,
                                strictBoundaryConformance);
                            AddTetraCandidate(
                                centerVertex,
                                localCornerVertex[a], localCornerVertex[c], localCornerVertex[d],
                                centerScalar,
                                localCornerScalar[a], localCornerScalar[c], localCornerScalar[d],
                                insideThreshold,
                                iso,
                                x, y, z,
                                tetraCellResolution,
                                boundaryProtect,
                                porosity,
                                porosityFreq,
                                porositySeed,
                                allVertices,
                                occupancy,
                                safeResolution,
                                origin,
                                voxelSize,
                                tetIndexBuffer,
                                strictBoundaryConformance);
                        }
                    }
                }
            }

            if (tetIndexBuffer.Count <= 0)
            {
                error = "Tetra volume build failed: no tetrahedra generated (check iso/threshold/porosity settings).";
                return false;
            }

            if (!strictBoundaryConformance && settings.ResolveCapGeneratedTetraCountEnabled())
            {
                int maxTetraCount = settings.ResolveMaxGeneratedTetraCount();
                int currentTetraCount = tetIndexBuffer.Count / 4;
                if (currentTetraCount > maxTetraCount)
                {
                    tetIndexBuffer = DownsampleTetraIndicesDeterministic(
                        tetIndexBuffer,
                        maxTetraCount,
                        settings.generatedTetraSamplingSeed,
                        false,
                        out _,
                        out _);
                }
            }

            if (settings.ResolveTetraRandomizeSharedVertices())
            {
                ApplyVertexJitter(
                    allVertices,
                    boundaryVertexFlags,
                    settings,
                    cornerCount,
                    cornerResolution,
                    tetraCellResolution,
                    tetraVoxelSize,
                    fineDomainMin,
                    fineDomainMax,
                    strictBoundaryConformance ? 0f : -1f,
                    strictBoundaryConformance
                        ? 0
                        : -1);
            }

            bool projectBoundaryVertices = settings.ResolveTetraProjectBoundaryVertices() || strictBoundaryConformance;
            if (projectBoundaryVertices)
            {
                ProjectBoundaryVerticesToOccupancySurface(
                    allVertices,
                    boundaryVertexFlags,
                    settings,
                    cornerCount,
                    cornerResolution,
                    tetraCellResolution,
                    occupancy,
                    safeResolution,
                    origin,
                    voxelSize,
                    fineDomainMin,
                    fineDomainMax,
                    settings.ResolveIsoLevel(),
                    strictBoundaryConformance
                        ? Mathf.Max(4, settings.ResolveTetraBoundaryProjectionIterations())
                        : -1,
                    strictBoundaryConformance
                        ? Mathf.Clamp(settings.ResolveTetraBoundaryProjectionStep(), 0.05f, 0.25f)
                        : -1f,
                    strictBoundaryConformance
                        ? 0
                        : -1);
            }

            if (strictBoundaryConformance &&
                IsValidReferenceSurface(referenceSurfaceVertices, referenceSurfaceTriangles))
            {
                float strictSnapDistance = Mathf.Max(
                    settings.ResolveStrictBoundarySnapMaxDistanceWorld(),
                    tetraVoxelSize.magnitude * 2f);
                SnapBoundaryVerticesToReferenceSurface(
                    allVertices,
                    boundaryVertexFlags,
                    referenceSurfaceVertices,
                    referenceSurfaceTriangles,
                    strictSnapDistance);
            }

            tetraVertices = allVertices;
            tetrahedra = tetIndexBuffer.ToArray();
            return true;
        }

        static Vector3Int ComputeTetraStride(Vector3 voxelSize, float targetCellSizeWorld)
        {
            float safeTarget = Mathf.Max(0.001f, targetCellSizeWorld);
            int sx = Mathf.Max(1, Mathf.RoundToInt(safeTarget / Mathf.Max(0.000001f, voxelSize.x)));
            int sy = Mathf.Max(1, Mathf.RoundToInt(safeTarget / Mathf.Max(0.000001f, voxelSize.y)));
            int sz = Mathf.Max(1, Mathf.RoundToInt(safeTarget / Mathf.Max(0.000001f, voxelSize.z)));
            return new Vector3Int(sx, sy, sz);
        }

        static byte[] BuildCoarseOccupancy(
            byte[] fineOccupancy,
            Vector3Int fineResolution,
            Vector3Int coarseResolution,
            Vector3Int stride,
            float fillRatioThreshold)
        {
            byte[] coarse = new byte[coarseResolution.x * coarseResolution.y * coarseResolution.z];
            float threshold = Mathf.Clamp(fillRatioThreshold, 0.01f, 1f);

            for (int z = 0; z < coarseResolution.z; z++)
            {
                int z0 = z * stride.z;
                int z1 = Mathf.Min(z0 + stride.z, fineResolution.z);
                for (int y = 0; y < coarseResolution.y; y++)
                {
                    int y0 = y * stride.y;
                    int y1 = Mathf.Min(y0 + stride.y, fineResolution.y);
                    for (int x = 0; x < coarseResolution.x; x++)
                    {
                        int x0 = x * stride.x;
                        int x1 = Mathf.Min(x0 + stride.x, fineResolution.x);

                        int total = 0;
                        int solid = 0;
                        for (int fz = z0; fz < z1; fz++)
                        {
                            for (int fy = y0; fy < y1; fy++)
                            {
                                for (int fx = x0; fx < x1; fx++)
                                {
                                    total++;
                                    if (fineOccupancy[ToIndex(fx, fy, fz, fineResolution)] != 0)
                                        solid++;
                                }
                            }
                        }

                        if (total <= 0)
                            continue;

                        float ratio = solid / (float)total;
                        if (ratio + ScalarEpsilon >= threshold)
                            coarse[ToIndex(x, y, z, coarseResolution)] = 1;
                    }
                }
            }

            return coarse;
        }

        static int CeilDiv(int value, int divisor)
        {
            return (value + divisor - 1) / divisor;
        }

        static List<int> DownsampleTetraIndicesDeterministic(
            List<int> tetraIndices,
            int targetTetraCount,
            int seed,
            bool preserveBoundaryShell,
            out bool capExceededToPreserveBoundary,
            out int preservedBoundaryCount)
        {
            capExceededToPreserveBoundary = false;
            preservedBoundaryCount = 0;
            int tetraCount = tetraIndices.Count / 4;
            if (targetTetraCount <= 0 || targetTetraCount >= tetraCount)
                return tetraIndices;

            if (preserveBoundaryShell)
            {
                bool[] boundaryFlags = BuildBoundaryTetraFlags(tetraIndices, tetraCount, out int boundaryCount);
                preservedBoundaryCount = boundaryCount;
                if (boundaryCount >= tetraCount)
                    return tetraIndices;

                if (boundaryCount >= targetTetraCount)
                {
                    capExceededToPreserveBoundary = true;
                    // Strict mode prioritizes closed, filled volume. If cap is lower than
                    // shell requirement, keep full tetra set instead of carving interior.
                    return tetraIndices;
                }

                int interiorCount = tetraCount - boundaryCount;
                int[] interiorIndices = new int[interiorCount];
                int interiorWrite = 0;
                for (int t = 0; t < tetraCount; t++)
                {
                    if (boundaryFlags[t])
                        continue;
                    interiorIndices[interiorWrite++] = t;
                }

                int interiorNeed = targetTetraCount - boundaryCount;
                if (interiorNeed > interiorIndices.Length)
                    interiorNeed = interiorIndices.Length;

                uint interiorState = seed == 0 ? 1u : (uint)seed;
                for (int i = 0; i < interiorNeed; i++)
                {
                    int remaining = interiorIndices.Length - i;
                    int swapIndex = i + (int)(NextRandomUint(ref interiorState) % (uint)remaining);
                    int tmp = interiorIndices[i];
                    interiorIndices[i] = interiorIndices[swapIndex];
                    interiorIndices[swapIndex] = tmp;
                }

                int selectedCount = boundaryCount + interiorNeed;
                int[] selectedWithBoundary = new int[selectedCount];
                int selectedWrite = 0;
                for (int t = 0; t < tetraCount; t++)
                {
                    if (!boundaryFlags[t])
                        continue;
                    selectedWithBoundary[selectedWrite++] = t;
                }
                for (int i = 0; i < interiorNeed; i++)
                    selectedWithBoundary[selectedWrite++] = interiorIndices[i];

                System.Array.Sort(selectedWithBoundary);
                return BuildReducedBySelectedTetraIndices(tetraIndices, selectedWithBoundary);
            }

            int[] selected = SelectTetraIndicesDeterministic(tetraCount, targetTetraCount, seed);
            return BuildReducedBySelectedTetraIndices(tetraIndices, selected);
        }

        static List<int> BuildReducedBySelectedTetraIndices(List<int> tetraIndices, int[] selectedTetraIndices)
        {
            if (tetraIndices == null || selectedTetraIndices == null || selectedTetraIndices.Length <= 0)
                return tetraIndices ?? new List<int>(0);

            List<int> reduced = new List<int>(selectedTetraIndices.Length * 4);
            for (int i = 0; i < selectedTetraIndices.Length; i++)
            {
                int baseIdx = selectedTetraIndices[i] * 4;
                if (baseIdx < 0 || baseIdx + 3 >= tetraIndices.Count)
                    continue;
                reduced.Add(tetraIndices[baseIdx + 0]);
                reduced.Add(tetraIndices[baseIdx + 1]);
                reduced.Add(tetraIndices[baseIdx + 2]);
                reduced.Add(tetraIndices[baseIdx + 3]);
            }

            return reduced;
        }

        static int[] SelectTetraIndicesDeterministic(int tetraCount, int targetTetraCount, int seed)
        {
            int[] indexBuffer = new int[tetraCount];
            for (int i = 0; i < tetraCount; i++)
                indexBuffer[i] = i;

            uint state = seed == 0 ? 1u : (uint)seed;
            for (int i = 0; i < targetTetraCount; i++)
            {
                int remaining = tetraCount - i;
                int swapIndex = i + (int)(NextRandomUint(ref state) % (uint)remaining);
                int tmp = indexBuffer[i];
                indexBuffer[i] = indexBuffer[swapIndex];
                indexBuffer[swapIndex] = tmp;
            }

            int[] selected = new int[targetTetraCount];
            for (int i = 0; i < targetTetraCount; i++)
                selected[i] = indexBuffer[i];

            System.Array.Sort(selected);
            return selected;
        }

        static bool[] BuildBoundaryTetraFlags(List<int> tetraIndices, int tetraCount, out int boundaryCount)
        {
            boundaryCount = 0;
            bool[] boundaryFlags = new bool[Mathf.Max(0, tetraCount)];
            if (tetraIndices == null || tetraIndices.Count < 4 || tetraCount <= 0)
                return boundaryFlags;

            var faceMap = new Dictionary<FaceKey, FaceRef>(Mathf.Max(16, tetraCount * 2));
            for (int t = 0; t < tetraCount; t++)
            {
                int baseIdx = t * 4;
                if (baseIdx + 3 >= tetraIndices.Count)
                    break;

                int i0 = tetraIndices[baseIdx + 0];
                int i1 = tetraIndices[baseIdx + 1];
                int i2 = tetraIndices[baseIdx + 2];
                int i3 = tetraIndices[baseIdx + 3];

                AddFaceRef(faceMap, i0, i1, i2, t);
                AddFaceRef(faceMap, i0, i3, i1, t);
                AddFaceRef(faceMap, i0, i2, i3, t);
                AddFaceRef(faceMap, i1, i3, i2, t);
            }

            foreach (var kv in faceMap)
            {
                FaceRef face = kv.Value;
                if (face.count != 1)
                    continue;
                int tetraIdx = face.tetraIndex;
                if (tetraIdx < 0 || tetraIdx >= boundaryFlags.Length || boundaryFlags[tetraIdx])
                    continue;
                boundaryFlags[tetraIdx] = true;
                boundaryCount++;
            }

            return boundaryFlags;
        }

        static void AddFaceRef(Dictionary<FaceKey, FaceRef> faceMap, int a, int b, int c, int tetraIndex)
        {
            FaceKey key = new FaceKey(a, b, c);
            if (faceMap.TryGetValue(key, out FaceRef existing))
            {
                existing.count++;
                faceMap[key] = existing;
                return;
            }

            faceMap.Add(key, new FaceRef
            {
                tetraIndex = tetraIndex,
                count = 1
            });
        }

        static uint NextRandomUint(ref uint state)
        {
            // LCG for deterministic, cross-platform repeatable downsampling.
            state = state * 1664525u + 1013904223u;
            return state;
        }

        static void AddTetraCandidate(
            int i0,
            int i1,
            int i2,
            int i3,
            float s0,
            float s1,
            float s2,
            float s3,
            float insideThreshold,
            float iso,
            int cellX,
            int cellY,
            int cellZ,
            Vector3Int cellResolution,
            int boundaryProtect,
            float porosity,
            float porosityFreq,
            int porositySeed,
            Vector3[] vertices,
            byte[] fineOccupancy,
            Vector3Int fineResolution,
            Vector3 fineOrigin,
            Vector3 fineVoxelSize,
            List<int> tetIndexBuffer,
            bool strictBoundaryConformance)
        {
            // i0 is always the cell-center vertex; require center cell to be inside.
            if (s0 + ScalarEpsilon < iso)
                return;

            if (!strictBoundaryConformance)
            {
                int insideCount = 0;
                if (s0 >= iso) insideCount++;
                if (s1 >= iso) insideCount++;
                if (s2 >= iso) insideCount++;
                if (s3 >= iso) insideCount++;

                float insideRatio = insideCount * 0.25f;
                if (insideRatio + ScalarEpsilon < insideThreshold)
                    return;
            }

            if (porosity > 0f && !IsBoundaryProtectedCell(cellX, cellY, cellZ, cellResolution, boundaryProtect))
            {
                Vector3 center = (vertices[i0] + vertices[i1] + vertices[i2] + vertices[i3]) * 0.25f;
                float noise = SampleValueNoise3D(center.x * porosityFreq, center.y * porosityFreq, center.z * porosityFreq, porositySeed);
                if (noise < porosity)
                    return;
            }

            if (!strictBoundaryConformance &&
                !IsTetraInsideFineOccupancy(
                    i0, i1, i2, i3,
                    vertices,
                    fineOccupancy,
                    fineResolution,
                    fineOrigin,
                    fineVoxelSize,
                    strictBoundaryConformance))
            {
                return;
            }

            tetIndexBuffer.Add(i0);
            tetIndexBuffer.Add(i1);
            tetIndexBuffer.Add(i2);
            tetIndexBuffer.Add(i3);
        }

        static bool IsTetraInsideFineOccupancy(
            int i0,
            int i1,
            int i2,
            int i3,
            Vector3[] vertices,
            byte[] fineOccupancy,
            Vector3Int fineResolution,
            Vector3 fineOrigin,
            Vector3 fineVoxelSize,
            bool strictBoundaryConformance)
        {
            Vector3 v0 = vertices[i0];
            Vector3 v1 = vertices[i1];
            Vector3 v2 = vertices[i2];
            Vector3 v3 = vertices[i3];
            Vector3 center = (v0 + v1 + v2 + v3) * 0.25f;

            // Pull corner checks slightly toward centroid to avoid rejecting tetra
            // exactly lying on voxel boundaries due to floating-point jitter.
            const float inward = 0.08f;
            bool inside0 = IsPointInsideFineOccupancy(Vector3.Lerp(v0, center, inward), fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);
            bool inside1 = IsPointInsideFineOccupancy(Vector3.Lerp(v1, center, inward), fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);
            bool inside2 = IsPointInsideFineOccupancy(Vector3.Lerp(v2, center, inward), fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);
            bool inside3 = IsPointInsideFineOccupancy(Vector3.Lerp(v3, center, inward), fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);
            bool insideCenter = IsPointInsideFineOccupancy(center, fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);
            if (!insideCenter)
                return false;

            if (strictBoundaryConformance)
                return true;

            if (!(inside0 && inside1 && inside2 && inside3))
                return false;

            return true;
        }

        static bool IsPointInsideFineOccupancy(
            Vector3 point,
            byte[] fineOccupancy,
            Vector3Int fineResolution,
            Vector3 fineOrigin,
            Vector3 fineVoxelSize)
        {
            if (fineOccupancy == null || fineOccupancy.Length <= 0)
                return false;

            float sx = Mathf.Max(0.000001f, fineVoxelSize.x);
            float sy = Mathf.Max(0.000001f, fineVoxelSize.y);
            float sz = Mathf.Max(0.000001f, fineVoxelSize.z);

            float maxX = fineOrigin.x + fineResolution.x * sx;
            float maxY = fineOrigin.y + fineResolution.y * sy;
            float maxZ = fineOrigin.z + fineResolution.z * sz;
            if (point.x < fineOrigin.x || point.y < fineOrigin.y || point.z < fineOrigin.z)
                return false;
            if (point.x > maxX || point.y > maxY || point.z > maxZ)
                return false;

            float lx = Mathf.Min((point.x - fineOrigin.x) / sx, fineResolution.x - ScalarEpsilon);
            float ly = Mathf.Min((point.y - fineOrigin.y) / sy, fineResolution.y - ScalarEpsilon);
            float lz = Mathf.Min((point.z - fineOrigin.z) / sz, fineResolution.z - ScalarEpsilon);

            int ix = Mathf.Clamp(Mathf.FloorToInt(lx), 0, fineResolution.x - 1);
            int iy = Mathf.Clamp(Mathf.FloorToInt(ly), 0, fineResolution.y - 1);
            int iz = Mathf.Clamp(Mathf.FloorToInt(lz), 0, fineResolution.z - 1);
            int idx = ToIndex(ix, iy, iz, fineResolution);
            return fineOccupancy[idx] != 0;
        }

        static bool IsBoundaryProtectedCell(int x, int y, int z, Vector3Int resolution, int rings)
        {
            if (rings <= 0)
                return false;

            if (x < rings || y < rings || z < rings)
                return true;
            if (x >= resolution.x - rings || y >= resolution.y - rings || z >= resolution.z - rings)
                return true;
            return false;
        }

        static void FillCornerVertices(
            Vector3[] vertices,
            Vector3 origin,
            Vector3 voxelSize,
            Vector3Int cornerResolution)
        {
            for (int z = 0; z < cornerResolution.z; z++)
            {
                for (int y = 0; y < cornerResolution.y; y++)
                {
                    for (int x = 0; x < cornerResolution.x; x++)
                    {
                        int idx = ToIndex(x, y, z, cornerResolution);
                        vertices[idx] = new Vector3(
                            origin.x + x * voxelSize.x,
                            origin.y + y * voxelSize.y,
                            origin.z + z * voxelSize.z);
                    }
                }
            }
        }

        static void FillCenterVertices(
            Vector3[] vertices,
            int cornerCount,
            Vector3 origin,
            Vector3 voxelSize,
            Vector3Int resolution)
        {
            for (int z = 0; z < resolution.z; z++)
            {
                for (int y = 0; y < resolution.y; y++)
                {
                    for (int x = 0; x < resolution.x; x++)
                    {
                        int idx = cornerCount + ToIndex(x, y, z, resolution);
                        vertices[idx] = new Vector3(
                            origin.x + (x + 0.5f) * voxelSize.x,
                            origin.y + (y + 0.5f) * voxelSize.y,
                            origin.z + (z + 0.5f) * voxelSize.z);
                    }
                }
            }
        }

        static bool[] BuildBoundaryVertexFlags(
            byte[] tetraOccupancy,
            Vector3Int tetraCellResolution,
            Vector3Int cornerResolution,
            int cornerCount,
            int centerCount)
        {
            bool[] flags = new bool[Mathf.Max(0, cornerCount + centerCount)];
            if (flags.Length <= 0 || tetraOccupancy == null || tetraOccupancy.Length <= 0)
                return flags;

            for (int z = 0; z < cornerResolution.z; z++)
            {
                for (int y = 0; y < cornerResolution.y; y++)
                {
                    for (int x = 0; x < cornerResolution.x; x++)
                    {
                        int index = ToIndex(x, y, z, cornerResolution);
                        flags[index] = IsBoundaryCornerVertex(tetraOccupancy, tetraCellResolution, x, y, z);
                    }
                }
            }

            for (int z = 0; z < tetraCellResolution.z; z++)
            {
                for (int y = 0; y < tetraCellResolution.y; y++)
                {
                    for (int x = 0; x < tetraCellResolution.x; x++)
                    {
                        int centerCellIndex = ToIndex(x, y, z, tetraCellResolution);
                        int vertexIndex = cornerCount + centerCellIndex;
                        flags[vertexIndex] = IsBoundaryCenterVertex(tetraOccupancy, tetraCellResolution, x, y, z);
                    }
                }
            }

            return flags;
        }

        static bool IsBoundaryCornerVertex(byte[] tetraOccupancy, Vector3Int tetraCellResolution, int x, int y, int z)
        {
            int inside = 0;
            int samples = 0;

            for (int oz = 0; oz <= 1; oz++)
            {
                int cz = z - oz;
                if (cz < 0 || cz >= tetraCellResolution.z)
                    continue;

                for (int oy = 0; oy <= 1; oy++)
                {
                    int cy = y - oy;
                    if (cy < 0 || cy >= tetraCellResolution.y)
                        continue;

                    for (int ox = 0; ox <= 1; ox++)
                    {
                        int cx = x - ox;
                        if (cx < 0 || cx >= tetraCellResolution.x)
                            continue;

                        samples++;
                        if (IsInsideTetraOccupancyCell(tetraOccupancy, tetraCellResolution, cx, cy, cz))
                            inside++;
                    }
                }
            }

            if (samples <= 0)
                return false;
            return inside > 0 && inside < samples;
        }

        static bool IsBoundaryCenterVertex(byte[] tetraOccupancy, Vector3Int tetraCellResolution, int x, int y, int z)
        {
            if (!IsInsideTetraOccupancyCell(tetraOccupancy, tetraCellResolution, x, y, z))
                return false;

            for (int axis = 0; axis < 3; axis++)
            {
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    int nx = x;
                    int ny = y;
                    int nz = z;
                    if (axis == 0) nx += dir;
                    if (axis == 1) ny += dir;
                    if (axis == 2) nz += dir;

                    if (!IsInsideTetraOccupancyCell(tetraOccupancy, tetraCellResolution, nx, ny, nz))
                        return true;
                }
            }

            return false;
        }

        static bool IsInsideTetraOccupancyCell(byte[] tetraOccupancy, Vector3Int tetraCellResolution, int x, int y, int z)
        {
            if (x < 0 || y < 0 || z < 0 ||
                x >= tetraCellResolution.x || y >= tetraCellResolution.y || z >= tetraCellResolution.z)
                return false;

            int index = ToIndex(x, y, z, tetraCellResolution);
            if (index < 0 || index >= tetraOccupancy.Length)
                return false;
            return tetraOccupancy[index] != 0;
        }

        static void ApplyVertexJitter(
            Vector3[] vertices,
            bool[] boundaryVertexFlags,
            TriVolumeGenerationSettings settings,
            int cornerCount,
            Vector3Int cornerResolution,
            Vector3Int tetraCellResolution,
            Vector3 tetraVoxelSize,
            Vector3 minBounds,
            Vector3 maxBounds,
            float boundaryScaleOverride,
            int lockOuterRingsOverride)
        {
            if (vertices == null || vertices.Length <= 0)
                return;

            float jitterRatio = settings.ResolveTetraVertexJitterRatio();
            if (jitterRatio <= 0f)
                return;

            float boundaryScale = boundaryScaleOverride >= 0f
                ? Mathf.Clamp01(boundaryScaleOverride)
                : settings.ResolveTetraBoundaryJitterScale();
            int lockOuterRings = lockOuterRingsOverride >= 0
                ? lockOuterRingsOverride
                : settings.ResolveTetraJitterLockOuterRings();
            int seed = settings.tetraVertexJitterSeed;

            Vector3 jitterAmplitude = new Vector3(
                Mathf.Max(0.000001f, tetraVoxelSize.x) * jitterRatio,
                Mathf.Max(0.000001f, tetraVoxelSize.y) * jitterRatio,
                Mathf.Max(0.000001f, tetraVoxelSize.z) * jitterRatio);

            for (int i = 0; i < vertices.Length; i++)
            {
                if (IsVertexInLockedOuterRings(i, cornerCount, cornerResolution, tetraCellResolution, lockOuterRings))
                    continue;

                bool isBoundary = boundaryVertexFlags != null &&
                                  i >= 0 &&
                                  i < boundaryVertexFlags.Length &&
                                  boundaryVertexFlags[i];
                float scale = isBoundary ? boundaryScale : 1f;
                if (scale <= ScalarEpsilon)
                    continue;

                Vector3 jitter = new Vector3(
                    HashToSignedUnitFloat(i, seed ^ 0x2c3d5a17) * jitterAmplitude.x * scale,
                    HashToSignedUnitFloat(i, seed ^ 0x4175a29b) * jitterAmplitude.y * scale,
                    HashToSignedUnitFloat(i, seed ^ 0x6d3f9c21) * jitterAmplitude.z * scale);

                vertices[i] = ClampToBounds(vertices[i] + jitter, minBounds, maxBounds);
            }
        }

        static void ProjectBoundaryVerticesToOccupancySurface(
            Vector3[] vertices,
            bool[] boundaryVertexFlags,
            TriVolumeGenerationSettings settings,
            int cornerCount,
            Vector3Int cornerResolution,
            Vector3Int tetraCellResolution,
            byte[] fineOccupancy,
            Vector3Int fineResolution,
            Vector3 fineOrigin,
            Vector3 fineVoxelSize,
            Vector3 minBounds,
            Vector3 maxBounds,
            float isoTarget,
            int projectionIterationsOverride,
            float projectionStepOverride,
            int lockOuterRingsOverride)
        {
            if (vertices == null || vertices.Length <= 0 || boundaryVertexFlags == null || boundaryVertexFlags.Length <= 0)
                return;
            if (fineOccupancy == null || fineOccupancy.Length <= 0)
                return;

            int iterations = projectionIterationsOverride >= 1
                ? projectionIterationsOverride
                : settings.ResolveTetraBoundaryProjectionIterations();
            float stepScale = projectionStepOverride >= 0f
                ? Mathf.Clamp(projectionStepOverride, 0.01f, 1f)
                : settings.ResolveTetraBoundaryProjectionStep();
            int lockOuterRings = lockOuterRingsOverride >= 0
                ? lockOuterRingsOverride
                : settings.ResolveTetraJitterLockOuterRings();
            float minStepUnit = Mathf.Min(
                Mathf.Max(0.000001f, fineVoxelSize.x),
                Mathf.Max(0.000001f, fineVoxelSize.y),
                Mathf.Max(0.000001f, fineVoxelSize.z));
            float maxStep = Mathf.Max(0.000001f, stepScale * minStepUnit);

            for (int i = 0; i < vertices.Length; i++)
            {
                if (i < 0 || i >= boundaryVertexFlags.Length || !boundaryVertexFlags[i])
                    continue;
                if (IsVertexInLockedOuterRings(i, cornerCount, cornerResolution, tetraCellResolution, lockOuterRings))
                    continue;

                Vector3 p = ClampToBounds(vertices[i], minBounds, maxBounds);
                for (int it = 0; it < iterations; it++)
                {
                    float scalar = SampleFineOccupancyTrilinear(p, fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);
                    Vector3 gradient = EstimateFineFieldGradient(p, fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);
                    float g2 = gradient.sqrMagnitude;
                    if (g2 <= 0.0000000001f)
                        break;

                    float deltaFactor = (isoTarget - scalar) / g2;
                    Vector3 delta = gradient * deltaFactor;
                    float deltaMag = delta.magnitude;
                    if (deltaMag > maxStep)
                        delta = delta * (maxStep / Mathf.Max(deltaMag, 0.000001f));
                    if (delta.sqrMagnitude <= 0.0000000001f)
                        break;

                    p = ClampToBounds(p + delta, minBounds, maxBounds);
                }

                vertices[i] = p;
            }
        }

        static bool IsVertexInLockedOuterRings(
            int vertexIndex,
            int cornerCount,
            Vector3Int cornerResolution,
            Vector3Int tetraCellResolution,
            int outerRings)
        {
            if (outerRings <= 0)
                return false;

            if (vertexIndex < cornerCount)
            {
                FromIndex(vertexIndex, cornerResolution, out int x, out int y, out int z);
                return x < outerRings ||
                       y < outerRings ||
                       z < outerRings ||
                       x >= cornerResolution.x - outerRings ||
                       y >= cornerResolution.y - outerRings ||
                       z >= cornerResolution.z - outerRings;
            }

            int cellIndex = vertexIndex - cornerCount;
            FromIndex(cellIndex, tetraCellResolution, out int cx, out int cy, out int cz);
            return cx < outerRings ||
                   cy < outerRings ||
                   cz < outerRings ||
                   cx >= tetraCellResolution.x - outerRings ||
                   cy >= tetraCellResolution.y - outerRings ||
                   cz >= tetraCellResolution.z - outerRings;
        }

        static Vector3 ClampToBounds(Vector3 point, Vector3 minBounds, Vector3 maxBounds)
        {
            return new Vector3(
                Mathf.Clamp(point.x, minBounds.x, maxBounds.x),
                Mathf.Clamp(point.y, minBounds.y, maxBounds.y),
                Mathf.Clamp(point.z, minBounds.z, maxBounds.z));
        }

        static float SampleFineOccupancyTrilinear(
            Vector3 point,
            byte[] fineOccupancy,
            Vector3Int fineResolution,
            Vector3 fineOrigin,
            Vector3 fineVoxelSize)
        {
            float sx = Mathf.Max(0.000001f, fineVoxelSize.x);
            float sy = Mathf.Max(0.000001f, fineVoxelSize.y);
            float sz = Mathf.Max(0.000001f, fineVoxelSize.z);

            Vector3 minBounds = fineOrigin;
            Vector3 maxBounds = fineOrigin + new Vector3(fineResolution.x * sx, fineResolution.y * sy, fineResolution.z * sz);
            Vector3 p = ClampToBounds(point, minBounds, maxBounds);

            float gx = Mathf.Clamp((p.x - fineOrigin.x) / sx - 0.5f, 0f, Mathf.Max(0f, fineResolution.x - 1f));
            float gy = Mathf.Clamp((p.y - fineOrigin.y) / sy - 0.5f, 0f, Mathf.Max(0f, fineResolution.y - 1f));
            float gz = Mathf.Clamp((p.z - fineOrigin.z) / sz - 0.5f, 0f, Mathf.Max(0f, fineResolution.z - 1f));

            int x0 = Mathf.Clamp(Mathf.FloorToInt(gx), 0, fineResolution.x - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(gy), 0, fineResolution.y - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt(gz), 0, fineResolution.z - 1);
            int x1 = Mathf.Clamp(x0 + 1, 0, fineResolution.x - 1);
            int y1 = Mathf.Clamp(y0 + 1, 0, fineResolution.y - 1);
            int z1 = Mathf.Clamp(z0 + 1, 0, fineResolution.z - 1);

            float tx = Mathf.Clamp01(gx - x0);
            float ty = Mathf.Clamp01(gy - y0);
            float tz = Mathf.Clamp01(gz - z0);

            float c000 = fineOccupancy[ToIndex(x0, y0, z0, fineResolution)] != 0 ? 1f : 0f;
            float c100 = fineOccupancy[ToIndex(x1, y0, z0, fineResolution)] != 0 ? 1f : 0f;
            float c010 = fineOccupancy[ToIndex(x0, y1, z0, fineResolution)] != 0 ? 1f : 0f;
            float c110 = fineOccupancy[ToIndex(x1, y1, z0, fineResolution)] != 0 ? 1f : 0f;
            float c001 = fineOccupancy[ToIndex(x0, y0, z1, fineResolution)] != 0 ? 1f : 0f;
            float c101 = fineOccupancy[ToIndex(x1, y0, z1, fineResolution)] != 0 ? 1f : 0f;
            float c011 = fineOccupancy[ToIndex(x0, y1, z1, fineResolution)] != 0 ? 1f : 0f;
            float c111 = fineOccupancy[ToIndex(x1, y1, z1, fineResolution)] != 0 ? 1f : 0f;

            float c00 = Mathf.Lerp(c000, c100, tx);
            float c10 = Mathf.Lerp(c010, c110, tx);
            float c01 = Mathf.Lerp(c001, c101, tx);
            float c11 = Mathf.Lerp(c011, c111, tx);
            float c0 = Mathf.Lerp(c00, c10, ty);
            float c1 = Mathf.Lerp(c01, c11, ty);
            return Mathf.Lerp(c0, c1, tz);
        }

        static Vector3 EstimateFineFieldGradient(
            Vector3 point,
            byte[] fineOccupancy,
            Vector3Int fineResolution,
            Vector3 fineOrigin,
            Vector3 fineVoxelSize)
        {
            float dx = Mathf.Max(0.000001f, fineVoxelSize.x * 0.5f);
            float dy = Mathf.Max(0.000001f, fineVoxelSize.y * 0.5f);
            float dz = Mathf.Max(0.000001f, fineVoxelSize.z * 0.5f);

            float px = SampleFineOccupancyTrilinear(point + new Vector3(dx, 0f, 0f), fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);
            float nx = SampleFineOccupancyTrilinear(point - new Vector3(dx, 0f, 0f), fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);
            float py = SampleFineOccupancyTrilinear(point + new Vector3(0f, dy, 0f), fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);
            float ny = SampleFineOccupancyTrilinear(point - new Vector3(0f, dy, 0f), fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);
            float pz = SampleFineOccupancyTrilinear(point + new Vector3(0f, 0f, dz), fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);
            float nz = SampleFineOccupancyTrilinear(point - new Vector3(0f, 0f, dz), fineOccupancy, fineResolution, fineOrigin, fineVoxelSize);

            return new Vector3(
                (px - nx) / (2f * dx),
                (py - ny) / (2f * dy),
                (pz - nz) / (2f * dz));
        }

        static float HashToSignedUnitFloat(int index, int seed)
        {
            unchecked
            {
                uint h = (uint)(index * 73856093) ^ (uint)seed;
                h ^= h >> 13;
                h *= 1274126177u;
                h ^= h >> 16;
                float unit = (h & 0x00FFFFFFu) / 16777215f;
                return unit * 2f - 1f;
            }
        }

        static bool IsValidReferenceSurface(Vector3[] vertices, int[] triangles)
        {
            return vertices != null &&
                   triangles != null &&
                   vertices.Length >= 3 &&
                   triangles.Length >= 3 &&
                   triangles.Length % 3 == 0;
        }

        static void SnapBoundaryVerticesToReferenceSurface(
            Vector3[] tetraVertices,
            bool[] boundaryVertexFlags,
            Vector3[] surfaceVertices,
            int[] surfaceTriangles,
            float maxSnapDistanceWorld)
        {
            if (tetraVertices == null || tetraVertices.Length <= 0)
                return;
            if (!IsValidReferenceSurface(surfaceVertices, surfaceTriangles))
                return;

            float maxSq = Mathf.Max(0.000001f, maxSnapDistanceWorld * maxSnapDistanceWorld);
            for (int i = 0; i < tetraVertices.Length; i++)
            {
                if (boundaryVertexFlags == null ||
                    i < 0 ||
                    i >= boundaryVertexFlags.Length ||
                    !boundaryVertexFlags[i])
                {
                    continue;
                }

                Vector3 p = tetraVertices[i];
                Vector3 best = p;
                float bestSq = maxSq;
                bool found = false;

                for (int tri = 0; tri + 2 < surfaceTriangles.Length; tri += 3)
                {
                    int ia = surfaceTriangles[tri + 0];
                    int ib = surfaceTriangles[tri + 1];
                    int ic = surfaceTriangles[tri + 2];
                    if (!IsValidSurfaceVertexIndex(ia, surfaceVertices.Length) ||
                        !IsValidSurfaceVertexIndex(ib, surfaceVertices.Length) ||
                        !IsValidSurfaceVertexIndex(ic, surfaceVertices.Length))
                    {
                        continue;
                    }

                    Vector3 q = ClosestPointOnTriangle(
                        p,
                        surfaceVertices[ia],
                        surfaceVertices[ib],
                        surfaceVertices[ic]);
                    float sq = (q - p).sqrMagnitude;
                    if (sq > bestSq)
                        continue;

                    bestSq = sq;
                    best = q;
                    found = true;
                    if (sq <= 0.0000000001f)
                        break;
                }

                if (found)
                    tetraVertices[i] = best;
            }
        }

        static bool IsValidSurfaceVertexIndex(int index, int vertexCount)
        {
            return index >= 0 && index < vertexCount;
        }

        static Vector3 ClosestPointOnTriangle(Vector3 point, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a;
            Vector3 ac = c - a;
            Vector3 ap = point - a;

            float d1 = Vector3.Dot(ab, ap);
            float d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f)
                return a;

            Vector3 bp = point - b;
            float d3 = Vector3.Dot(ab, bp);
            float d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3)
                return b;

            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
            {
                float v = d1 / (d1 - d3);
                return a + v * ab;
            }

            Vector3 cp = point - c;
            float d5 = Vector3.Dot(ab, cp);
            float d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6)
                return c;

            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
            {
                float w = d2 / (d2 - d6);
                return a + w * ac;
            }

            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f)
            {
                float w = (d4 - d3) / ((d4 - d3) + (d5 - d6));
                return b + w * (c - b);
            }

            float denom = 1f / (va + vb + vc);
            float v2 = vb * denom;
            float w2 = vc * denom;
            return a + ab * v2 + ac * w2;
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

        static void FromIndex(int index, Vector3Int resolution, out int x, out int y, out int z)
        {
            int safeX = Mathf.Max(1, resolution.x);
            int safeY = Mathf.Max(1, resolution.y);
            int layer = safeX * safeY;
            z = index / layer;
            int rem = index - z * layer;
            y = rem / safeX;
            x = rem - y * safeX;
        }

        static int ToIndex(int x, int y, int z, Vector3Int resolution)
        {
            return x + resolution.x * (y + resolution.y * z);
        }
    }
}