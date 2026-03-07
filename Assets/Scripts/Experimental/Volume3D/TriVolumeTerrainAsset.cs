using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Experimental.Volume3D
{
    [CreateAssetMenu(fileName = "TriVolumeTerrain", menuName = "TriVoxel/Terrain/Volume Terrain Asset")]
    public class TriVolumeTerrainAsset : ScriptableObject, ITriTerrainAssetMeshSource
    {
        [Header("Source")]
        public Texture2D silhouetteTexture;
        public Texture2D depthTexture;

        [Header("Volume")]
        public Vector3Int voxelResolution = new Vector3Int(64, 64, 24);
        public Vector3 voxelSize = new Vector3(0.1f, 0.1f, 0.125f);
        public Vector3 volumeOrigin = new Vector3(-3.2f, -3.2f, -1.5f);
        public byte[] occupancy = new byte[0];

        [Header("Surface Mesh")]
        public Vector3[] vertices = new Vector3[0];
        public int[] triangles = new int[0];
        public Vector3[] normals = new Vector3[0];
        public Vector2[] uv = new Vector2[0];

        [Header("Volume Tetra Mesh")]
        public Vector3[] tetraVertices = new Vector3[0];
        public int[] tetrahedra = new int[0];
        [Header("Tetra Surface Render Hints")]
        public bool strictMatchMarchingCubesBoundary;

        public bool HasMeshData
        {
            get
            {
                return vertices != null && triangles != null &&
                       vertices.Length >= 3 && triangles.Length >= 3 &&
                       triangles.Length % 3 == 0;
            }
        }

        public bool HasOccupancyData
        {
            get
            {
                Vector3Int r = new Vector3Int(
                    Mathf.Max(1, voxelResolution.x),
                    Mathf.Max(1, voxelResolution.y),
                    Mathf.Max(1, voxelResolution.z));
                int expected = r.x * r.y * r.z;
                return occupancy != null && occupancy.Length == expected;
            }
        }

        public bool HasTetraData
        {
            get
            {
                return tetraVertices != null && tetrahedra != null &&
                       tetraVertices.Length >= 4 && tetrahedra.Length >= 4 &&
                       tetrahedra.Length % 4 == 0;
            }
        }

        public Vector3[] Vertices => vertices;
    }
}
