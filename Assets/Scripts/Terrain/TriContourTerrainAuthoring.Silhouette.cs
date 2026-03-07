using UnityEngine;

namespace TriVoxel.Runtime
{
    public partial class TriContourTerrainAuthoring
    {
        Texture2D ResolveRuntimeSilhouetteTexture()
        {
            if (!UnityEngine.Application.isPlaying)
                return silhouetteSource;

            TriContourTerrainLoader loader = GetComponent<TriContourTerrainLoader>();
            if (loader && loader.terrainAsset)
                return loader.terrainAsset.silhouetteTexture;

            if (silhouetteSource)
                return silhouetteSource;

            return exportAsset ? exportAsset.silhouetteTexture : null;
        }

        Vector2[] BuildGeneratedUv(Vector3[] vertices)
        {
            if (silhouetteSource)
            {
                return TriMeshUvUtility.GenerateTextureSpaceUv(
                    vertices,
                    silhouetteSource.width,
                    silhouetteSource.height,
                    Mathf.Max(1f, silhouettePixelsPerUnit),
                    silhouetteCenterOnImport,
                    silhouetteOffset);
            }

            return TriMeshUvUtility.GenerateBoundsUv(vertices);
        }

        public void ApplySilhouetteTextureToMaterial()
        {
            if (!silhouetteAutoSyncToMaterial)
                return;

            Texture2D resolvedTexture = ResolveRuntimeSilhouetteTexture();

            MeshRenderer mr = GetComponent<MeshRenderer>();
            if (!mr)
                return;

            Material[] mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0)
                return;

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            for (int i = 0; i < mats.Length; i++)
            {
                Material mat = mats[i];
                if (!mat)
                    continue;

                block.Clear();
                if (resolvedTexture)
                {
                    if (mat.HasProperty("_BaseMap"))
                        block.SetTexture("_BaseMap", resolvedTexture);
                    if (mat.HasProperty("_MainTex"))
                        block.SetTexture("_MainTex", resolvedTexture);
                }
                if (mat.HasProperty("_UseBaseMap"))
                    block.SetFloat("_UseBaseMap", resolvedTexture ? 1f : 0f);

                // Apply a per-renderer override so changing one terrain image
                // does not mutate the shared material asset used by the prefab.
                mr.SetPropertyBlock(block, i);
            }
        }
    }
}
