using UnityEngine;

namespace TriVoxel.Runtime
{
    [ExecuteAlways]
    [RequireComponent(typeof(TriVoxelMeshContext))]
    public class TriEdgeDebugGizmos : MonoBehaviour
    {
        public bool drawEdges = true;
        public Color brokenEdgeColor = Color.red;
        public Color strongEdgeColor = Color.green;
        public Color weakEdgeColor = new Color(1f, 0.55f, 0.1f, 1f);
        [Range(0f, 1f)] public float weakEdgeThreshold = 0.35f;

        private TriVoxelMeshContext context;

        void OnDrawGizmos()
        {
            if (!context) context = GetComponent<TriVoxelMeshContext>();
            if (context == null || context.vertices == null || context.edges == null) return;

            var verts = context.vertices;
            var trs = transform;

            if (!drawEdges) return;

            foreach (var e in context.edges)
            {
                Vector3 a = trs.TransformPoint(verts[e.vA]);
                Vector3 b = trs.TransformPoint(verts[e.vB]);

                if (e.broken)
                {
                    Gizmos.color = brokenEdgeColor;
                }
                else
                {
                    float ratio = e.maxStrength > 0f ? (e.strength / e.maxStrength) : 0f;
                    if (ratio <= weakEdgeThreshold)
                    {
                        float t = weakEdgeThreshold > 0.0001f ? ratio / weakEdgeThreshold : 0f;
                        Gizmos.color = Color.Lerp(brokenEdgeColor, weakEdgeColor, t);
                    }
                    else
                    {
                        float t = (ratio - weakEdgeThreshold) / Mathf.Max(0.0001f, 1f - weakEdgeThreshold);
                        Gizmos.color = Color.Lerp(weakEdgeColor, strongEdgeColor, t);
                    }
                }

                Gizmos.DrawLine(a, b);
            }
        }
    }
}