using UnityEngine;

namespace TriVoxel.Runtime
{
    public static class TriMeshColliderUtil
    {
        public static void RebindSharedMesh(MeshCollider collider, Mesh mesh, bool forceClearFirst = true)
        {
            if (!collider)
                return;

            if (forceClearFirst)
                collider.sharedMesh = null;
            collider.sharedMesh = mesh;
        }
    }
}