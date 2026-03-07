using UnityEngine;

namespace TriVoxel.Runtime
{
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter))]
    public class TriMeshWireGizmos : MonoBehaviour
    {
        public Color lineColor = Color.yellow;

        void OnDrawGizmos()
        {
            var mf = GetComponent<MeshFilter>();
            if (!mf) return;

            var mesh = mf.sharedMesh;
            if (!mesh) return;

            var verts = mesh.vertices;
            var tris = mesh.triangles;
            var t = transform;

            Gizmos.color = lineColor;

            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = t.TransformPoint(verts[tris[i]]);
                Vector3 b = t.TransformPoint(verts[tris[i + 1]]);
                Vector3 c = t.TransformPoint(verts[tris[i + 2]]);

                Gizmos.DrawLine(a, b);
                Gizmos.DrawLine(b, c);
                Gizmos.DrawLine(c, a);
            }
        }
    }
}