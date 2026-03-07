using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    [CreateAssetMenu(fileName = "TriContourTerrain", menuName = "TriVoxel/Terrain/Contour Terrain Asset")]
    public class TriContourTerrainAsset : ScriptableObject, ITriTerrainAssetMeshSource
    {
        public Texture2D silhouetteTexture;
        public Vector3[] vertices = new Vector3[0];
        public int[] triangles = new int[0];
        public Vector2[] uv = new Vector2[0];
        public int[] triangleMaterialIds = new int[0];
        public List<TriMaterialBrushPaletteEntry> materialBrushPalette = new List<TriMaterialBrushPaletteEntry>
        {
            new TriMaterialBrushPaletteEntry { materialId = 0, color = new Color(0.55f, 0.55f, 0.55f, 1f) },
            new TriMaterialBrushPaletteEntry { materialId = 1, color = new Color(0.24f, 0.70f, 0.31f, 1f) },
            new TriMaterialBrushPaletteEntry { materialId = 2, color = new Color(0.58f, 0.38f, 0.22f, 1f) },
            new TriMaterialBrushPaletteEntry { materialId = 3, color = new Color(0.85f, 0.67f, 0.27f, 1f) }
        };
        public Vector2[] controlPoints = new Vector2[0];
        public bool clockwiseWinding = true;

        public bool HasMeshData
        {
            get
            {
                return vertices != null && triangles != null &&
                       vertices.Length >= 3 && triangles.Length >= 3 &&
                       triangles.Length % 3 == 0;
            }
        }

        public Vector3[] Vertices => vertices;
    }
}
