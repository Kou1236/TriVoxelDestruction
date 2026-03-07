using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Experimental.Volume3D
{
    public readonly struct TriVolumeBuildArtifacts
    {
        public TriVolumeBuildArtifacts(
            Vector3Int resolution,
            Vector3 origin,
            Vector3 voxelSize,
            byte[] occupancy,
            Vector3[] vertices,
            int[] triangles,
            Vector3[] normals,
            Vector2[] uv,
            Vector3[] tetraVertices,
            int[] tetrahedra)
        {
            Resolution = resolution;
            Origin = origin;
            VoxelSize = voxelSize;
            Occupancy = occupancy ?? new byte[0];
            Vertices = vertices ?? new Vector3[0];
            Triangles = triangles ?? new int[0];
            Normals = normals ?? new Vector3[0];
            Uv = uv ?? new Vector2[0];
            TetraVertices = tetraVertices ?? new Vector3[0];
            Tetrahedra = tetrahedra ?? new int[0];
        }

        public Vector3Int Resolution { get; }
        public Vector3 Origin { get; }
        public Vector3 VoxelSize { get; }
        public byte[] Occupancy { get; }
        public Vector3[] Vertices { get; }
        public int[] Triangles { get; }
        public Vector3[] Normals { get; }
        public Vector2[] Uv { get; }
        public Vector3[] TetraVertices { get; }
        public int[] Tetrahedra { get; }
    }

    public static class TriVolumeBuildPipeline
    {
        public static bool TryBuildFromContour(
            IList<Vector2> contour,
            Texture2D depthMap,
            TriVolumeGenerationSettings settings,
            out TriVolumeBuildArtifacts artifacts,
            out string error)
        {
            artifacts = new TriVolumeBuildArtifacts(
                Vector3Int.zero,
                Vector3.zero,
                Vector3.one,
                new byte[0],
                new Vector3[0],
                new int[0],
                new Vector3[0],
                new Vector2[0],
                new Vector3[0],
                new int[0]);
            error = null;

            if (!TriVolumeVoxelizationService.TryBuildOccupancy(
                    contour,
                    depthMap,
                    settings,
                    out Vector3Int resolution,
                    out Vector3 origin,
                    out Vector3 voxelSize,
                    out byte[] occupancy,
                    out string voxelError))
            {
                error = voxelError;
                return false;
            }

            if (!TriVolumeSurfaceExtractionService.TryBuildSurfaceMesh(
                    occupancy,
                    resolution,
                    origin,
                    voxelSize,
                    settings,
                    out Vector3[] vertices,
                    out int[] triangles,
                    out Vector3[] normals,
                    out Vector2[] uv,
                    out string meshError))
            {
                error = meshError;
                return false;
            }

            bool shouldBuildTetraVolume =
                settings.buildTetraVolume ||
                settings.surfaceExtractionMode == TriVolumeSurfaceExtractionMode.MarchingCubes;
            Vector3[] tetraVertices = new Vector3[0];
            int[] tetrahedra = new int[0];
            if (shouldBuildTetraVolume &&
                !TriVolumeIsosurfaceStuffingService.TryBuildTetraVolume(
                    occupancy,
                    resolution,
                    origin,
                    voxelSize,
                    settings,
                    vertices,
                    triangles,
                    out tetraVertices,
                    out tetrahedra,
                    out string tetraError))
            {
                error = tetraError;
                return false;
            }

            artifacts = new TriVolumeBuildArtifacts(
                resolution,
                origin,
                voxelSize,
                occupancy,
                vertices,
                triangles,
                normals,
                uv,
                tetraVertices,
                tetrahedra);
            return true;
        }
    }
}
