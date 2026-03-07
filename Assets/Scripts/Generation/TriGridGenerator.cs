using UnityEngine;

namespace TriVoxel.Runtime
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public class TriGridGenerator : MonoBehaviour
    {
        public int width = 20;
        public int height = 10;
        public float cellSize = 1f;

        public bool randomizeVertices = true;
        public float jitterAmount = 0.2f;  // 椤剁偣闅忔満鍋忕Щ閲?
        public int randomSeed = 1234;

        private Mesh mesh;

        void Awake()
        {
            Generate();
        }

        void Generate()
        {
            mesh = new Mesh();
            mesh.name = "TriGrid3D";

            int vertCols = width + 1;
            int vertRows = height + 1;

            Vector3[] vertices = new Vector3[vertCols * vertRows];

            for (int y = 0; y < vertRows; y++)
            {
                for (int x = 0; x < vertCols; x++)
                {
                    int i = y * vertCols + x;
                    vertices[i] = new Vector3(x * cellSize, y * cellSize, 0f);
                }
            }

            // 椤剁偣闅忔満鎵板姩锛氳缃戞牸涓嶉偅涔堣鏁?
            if (randomizeVertices && jitterAmount > 0f)
            {
                Random.InitState(randomSeed);

                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 v = vertices[i];

                    // 淇濊瘉鏈€搴曢儴鐨勯《鐐逛繚鎸佸湪鐩寸嚎涓婏紙鏂逛究褰撳湴鍩猴級
                    bool isBottom = Mathf.Abs(v.y) < 0.001f;
                    if (isBottom)
                    {
                        vertices[i] = v;
                        continue;
                    }

                    float dx = Random.Range(-jitterAmount, jitterAmount);
                    float dy = Random.Range(-jitterAmount, jitterAmount);
                    v.x += dx;
                    v.y += dy;
                    vertices[i] = v;
                }
            }

            int[] triangles = new int[width * height * 6];
            int t = 0;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i0 = y * vertCols + x;
                    int i1 = y * vertCols + x + 1;
                    int i2 = (y + 1) * vertCols + x;
                    int i3 = (y + 1) * vertCols + x + 1;

                    triangles[t++] = i0;
                    triangles[t++] = i2;
                    triangles[t++] = i1;

                    triangles[t++] = i2;
                    triangles[t++] = i3;
                    triangles[t++] = i1;
                }
            }

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.uv = TriMeshUvUtility.GenerateBoundsUv(vertices);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var mf = GetComponent<MeshFilter>();
            mf.mesh = mesh;

            // 鈽?鍚屾 MeshCollider
            var col = GetComponent<MeshCollider>();
            if (col)
            {
                TriMeshColliderUtil.RebindSharedMesh(col, mesh);
            }
        }
    }

}