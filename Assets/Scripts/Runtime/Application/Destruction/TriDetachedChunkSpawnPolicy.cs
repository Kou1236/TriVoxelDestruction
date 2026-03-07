using UnityEngine;

namespace TriVoxel.Runtime.Application.Destruction
{
    public static class TriDetachedChunkSpawnPolicy
    {
        const int MinSpawnTriangles = 2;
        const float MinSpawnArea = 0.0001f;

        public static bool ShouldSpawnDetachedComponent(int triangleCount, float area)
        {
            if (triangleCount < MinSpawnTriangles)
                return false;
            if (area <= MinSpawnArea)
                return false;

            return true;
        }
    }
}
