using UnityEngine;

namespace TriVoxel.Runtime
{
    public partial class TriContourTerrainAuthoring
    {
        bool TryBuildCurrentMeshData(
            out Vector3[] vertices,
            out int[] triangles,
            out Vector2[] uv,
            out string error)
        {
            vertices = null;
            triangles = null;
            uv = null;
            error = null;

            if (!TriContourMesher.TryGenerate(
                    controlPoints,
                    closedContour,
                    useSpline,
                    samplesPerSegment,
                    linearSubdivisionsPerSegment,
                    boundarySnapStep,
                    useDelaunayFill,
                    interiorPointSpacing,
                    maxInteriorPoints,
                    clockwiseWinding,
                    meshZ,
                    out vertices,
                    out triangles,
                    out error))
            {
                return false;
            }

            uv = BuildGeneratedUv(vertices);
            return true;
        }
    }
}