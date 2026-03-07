using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Experimental.Volume3D
{
    [System.Serializable]
    public enum TriVolumeSurfaceExtractionMode
    {
        ExposedVoxelFaces = 0,
        MarchingCubes = 1,
    }

    [System.Serializable]
    public struct TriVolumeGenerationSettings
    {
        [Min(4)] public int resolutionX;
        [Min(4)] public int resolutionY;
        [Min(2)] public int resolutionZ;

        [Min(0.01f)] public float thickness;
        public bool centerDepthAroundZero;
        public bool useDepthMap;
        public bool invertDepthMap;
        [Range(0f, 1f)] public float minDepthFill;
        public bool generateTwoSidedFaces;

        [Header("Surface Extraction")]
        public TriVolumeSurfaceExtractionMode surfaceExtractionMode;
        [Range(0.05f, 0.95f)] public float isoLevel;
        [Range(0f, 0.45f)] public float scalarNoiseAmplitude;
        [Min(0.01f)] public float scalarNoiseFrequency;
        public int scalarNoiseSeed;

        [Header("Volume Tetra (Isosurface Stuffing)")]
        public bool buildTetraVolume;
        [Range(0.5f, 1f)] public float tetraInsideThreshold;
        [Range(0f, 0.8f)] public float tetraInteriorPorosity;
        [Min(0.01f)] public float tetraInteriorPorosityFrequency;
        public int tetraInteriorPorositySeed;
        [Min(0)] public int tetraBoundaryProtectionRings;

        [Header("Volume Tetra Sampling Resolution")]
        public bool useIndependentTetraCellSize;
        [Min(0.001f)] public float tetraCellSizeWorld;
        [Range(0.01f, 1f)] public float tetraCellFillRatioThreshold;

        [Header("Volume Tetra Count Control")]
        public bool capGeneratedTetraCount;
        [Min(1)] public int maxGeneratedTetraCount;
        public int generatedTetraSamplingSeed;

        [Header("Volume Tetra Randomization & Boundary Fit")]
        public bool tetraRandomizeSharedVertices;
        [Range(0f, 0.45f)] public float tetraVertexJitterRatio;
        public int tetraVertexJitterSeed;
        [Range(0f, 1f)] public float tetraBoundaryJitterScale;
        [Min(0)] public int tetraJitterLockOuterRings;
        public bool tetraProjectBoundaryVertices;
        [Range(1, 8)] public int tetraBoundaryProjectionIterations;
        [Range(0.01f, 1f)] public float tetraBoundaryProjectionStep;

        [Header("Strict MC Boundary Conformance")]
        public bool strictMatchMarchingCubesBoundary;
        [Min(0.001f)] public float strictBoundarySnapMaxDistanceWorld;

        public static TriVolumeGenerationSettings CreateDefault()
        {
            return new TriVolumeGenerationSettings
            {
                resolutionX = 64,
                resolutionY = 64,
                resolutionZ = 24,
                thickness = 3f,
                centerDepthAroundZero = true,
                useDepthMap = false,
                invertDepthMap = false,
                minDepthFill = 1f,
                generateTwoSidedFaces = false,
                surfaceExtractionMode = TriVolumeSurfaceExtractionMode.MarchingCubes,
                isoLevel = 0.5f,
                scalarNoiseAmplitude = 0f,
                scalarNoiseFrequency = 4f,
                scalarNoiseSeed = 1337,
                buildTetraVolume = true,
                tetraInsideThreshold = 1f,
                tetraInteriorPorosity = 0f,
                tetraInteriorPorosityFrequency = 3f,
                tetraInteriorPorositySeed = 4242,
                tetraBoundaryProtectionRings = 1,
                useIndependentTetraCellSize = false,
                tetraCellSizeWorld = 0.5f,
                tetraCellFillRatioThreshold = 0.5f,
                capGeneratedTetraCount = false,
                maxGeneratedTetraCount = 250000,
                generatedTetraSamplingSeed = 20260304,
                tetraRandomizeSharedVertices = false,
                tetraVertexJitterRatio = 0.2f,
                tetraVertexJitterSeed = 20260305,
                tetraBoundaryJitterScale = 0.35f,
                tetraJitterLockOuterRings = 1,
                tetraProjectBoundaryVertices = false,
                tetraBoundaryProjectionIterations = 2,
                tetraBoundaryProjectionStep = 0.35f,
                strictMatchMarchingCubesBoundary = false,
                strictBoundarySnapMaxDistanceWorld = 0.5f
            };
        }

        public Vector3Int ResolveResolution()
        {
            return new Vector3Int(
                Mathf.Max(4, resolutionX),
                Mathf.Max(4, resolutionY),
                Mathf.Max(2, resolutionZ));
        }

        public float ResolveThickness()
        {
            return Mathf.Max(0.01f, thickness);
        }

        public float ResolveMinDepthFill()
        {
            return Mathf.Clamp01(minDepthFill);
        }

        public float ResolveIsoLevel()
        {
            return Mathf.Clamp(isoLevel, 0.05f, 0.95f);
        }

        public float ResolveScalarNoiseAmplitude()
        {
            return Mathf.Clamp(scalarNoiseAmplitude, 0f, 0.45f);
        }

        public float ResolveScalarNoiseFrequency()
        {
            return Mathf.Max(0.01f, scalarNoiseFrequency);
        }

        public float ResolveTetraInsideThreshold()
        {
            return Mathf.Clamp(tetraInsideThreshold, 0.5f, 1f);
        }

        public float ResolveTetraInteriorPorosity()
        {
            return Mathf.Clamp(tetraInteriorPorosity, 0f, 0.8f);
        }

        public float ResolveTetraInteriorPorosityFrequency()
        {
            return Mathf.Max(0.01f, tetraInteriorPorosityFrequency);
        }

        public int ResolveTetraBoundaryProtectionRings()
        {
            return Mathf.Max(0, tetraBoundaryProtectionRings);
        }

        public bool ResolveUseIndependentTetraCellSize()
        {
            return useIndependentTetraCellSize && tetraCellSizeWorld > 0f;
        }

        public float ResolveTetraCellSizeWorld()
        {
            return Mathf.Max(0.001f, tetraCellSizeWorld);
        }

        public float ResolveTetraCellFillRatioThreshold()
        {
            return Mathf.Clamp(tetraCellFillRatioThreshold, 0.01f, 1f);
        }

        public bool ResolveCapGeneratedTetraCountEnabled()
        {
            return capGeneratedTetraCount && maxGeneratedTetraCount > 0;
        }

        public int ResolveMaxGeneratedTetraCount()
        {
            return Mathf.Max(1, maxGeneratedTetraCount);
        }

        public bool ResolveTetraRandomizeSharedVertices()
        {
            return tetraRandomizeSharedVertices && tetraVertexJitterRatio > 0f;
        }

        public float ResolveTetraVertexJitterRatio()
        {
            return Mathf.Clamp(tetraVertexJitterRatio, 0f, 0.45f);
        }

        public float ResolveTetraBoundaryJitterScale()
        {
            return Mathf.Clamp01(tetraBoundaryJitterScale);
        }

        public int ResolveTetraJitterLockOuterRings()
        {
            return Mathf.Max(0, tetraJitterLockOuterRings);
        }

        public bool ResolveTetraProjectBoundaryVertices()
        {
            return tetraProjectBoundaryVertices &&
                   tetraBoundaryProjectionIterations > 0 &&
                   tetraBoundaryProjectionStep > 0f;
        }

        public int ResolveTetraBoundaryProjectionIterations()
        {
            return Mathf.Clamp(tetraBoundaryProjectionIterations, 1, 8);
        }

        public float ResolveTetraBoundaryProjectionStep()
        {
            return Mathf.Clamp(tetraBoundaryProjectionStep, 0.01f, 1f);
        }

        public bool ResolveStrictMatchMarchingCubesBoundary()
        {
            return strictMatchMarchingCubesBoundary;
        }

        public float ResolveStrictBoundarySnapMaxDistanceWorld()
        {
            return Mathf.Max(0.001f, strictBoundarySnapMaxDistanceWorld);
        }
    }
}