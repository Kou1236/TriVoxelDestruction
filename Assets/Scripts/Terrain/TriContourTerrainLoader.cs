using UnityEngine;

namespace TriVoxel.Runtime
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshCollider))]
    public class TriContourTerrainLoader : MonoBehaviour, ITriTerrainRuntimeLoader
    {
        public TriContourTerrainAsset terrainAsset;
        public bool applyOnAwake = true;
        public bool disableTriGridGenerator = true;
        public bool rebuildMeshContextAfterApply = false;

        public Object TerrainAssetObject
        {
            get => terrainAsset;
            set => terrainAsset = value as TriContourTerrainAsset;
        }

        public bool ApplyOnAwake
        {
            get => applyOnAwake;
            set => applyOnAwake = value;
        }

        public bool CanLoadAsset(Object terrainAsset)
        {
            return terrainAsset is TriContourTerrainAsset;
        }

        private Mesh runtimeMesh;

        void Awake()
        {
            if (applyOnAwake)
                ApplyTerrain();
        }

        public bool ApplyTerrain()
        {
            if (!terrainAsset || !terrainAsset.HasMeshData)
            {
                Debug.LogWarning("[TriContourTerrainLoader] Missing or invalid terrain asset.", this);
                return false;
            }

            if (disableTriGridGenerator)
            {
                TriGridGenerator generator = GetComponent<TriGridGenerator>();
                if (generator)
                    generator.enabled = false;
            }

            MeshFilter mf = GetComponent<MeshFilter>();
            MeshCollider col = GetComponent<MeshCollider>();
            if (!mf || !col)
                return false;

            EnsureRuntimeMesh();
            runtimeMesh.Clear();
            runtimeMesh.vertices = terrainAsset.vertices;
            runtimeMesh.triangles = terrainAsset.triangles;
            if (terrainAsset.uv != null && terrainAsset.uv.Length == terrainAsset.vertices.Length)
                runtimeMesh.uv = terrainAsset.uv;
            else
                runtimeMesh.uv = TriMeshUvUtility.GenerateBoundsUv(terrainAsset.vertices);
            runtimeMesh.RecalculateBounds();
            mf.mesh = runtimeMesh;
            TriMeshColliderUtil.RebindSharedMesh(col, runtimeMesh);
            ApplySilhouetteTextureOverride();

            TriVoxelMeshContext context = GetComponent<TriVoxelMeshContext>();
            if (context)
                context.SetTriangleMaterialIds(terrainAsset.triangleMaterialIds);

            if (rebuildMeshContextAfterApply)
            {
                if (context)
                    context.InitializeFromMesh();
            }

            return true;
        }

        void EnsureRuntimeMesh()
        {
            if (runtimeMesh)
                return;

            runtimeMesh = new Mesh();
            runtimeMesh.name = "RuntimeContourTerrain";
        }

        void ApplySilhouetteTextureOverride()
        {
            MeshRenderer mr = GetComponent<MeshRenderer>();
            if (!mr)
                return;

            Material[] mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0)
                return;

            Texture2D texture = terrainAsset ? terrainAsset.silhouetteTexture : null;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            Material[] runtimeMaterials = null;
            if (UnityEngine.Application.isPlaying)
                runtimeMaterials = mr.materials;

            for (int i = 0; i < mats.Length; i++)
            {
                Material mat = mats[i];
                if (!mat)
                    continue;

                Material runtimeMat = null;
                if (runtimeMaterials != null && i < runtimeMaterials.Length)
                    runtimeMat = runtimeMaterials[i];

                bool hasBaseMap = mat.HasProperty("_BaseMap");
                bool hasMainTex = mat.HasProperty("_MainTex");
                bool hasUseBaseMap = mat.HasProperty("_UseBaseMap");

                block.Clear();
                if (texture)
                {
                    if (hasBaseMap)
                        block.SetTexture("_BaseMap", texture);
                    if (hasMainTex)
                        block.SetTexture("_MainTex", texture);
                }
                if (hasUseBaseMap)
                    block.SetFloat("_UseBaseMap", texture ? 1f : 0f);

                mr.SetPropertyBlock(block, i);

                // Runtime fallback: also write to the per-instance material so
                // texture usage survives any later property-block reset path.
                if (!UnityEngine.Application.isPlaying || !runtimeMat)
                    continue;

                if (texture)
                {
                    if (hasBaseMap && runtimeMat.HasProperty("_BaseMap"))
                        runtimeMat.SetTexture("_BaseMap", texture);
                    if (hasMainTex && runtimeMat.HasProperty("_MainTex"))
                        runtimeMat.SetTexture("_MainTex", texture);
                }

                if (hasUseBaseMap && runtimeMat.HasProperty("_UseBaseMap"))
                    runtimeMat.SetFloat("_UseBaseMap", texture ? 1f : 0f);
            }

            if (UnityEngine.Application.isPlaying && runtimeMaterials != null && runtimeMaterials.Length > 0)
                mr.materials = runtimeMaterials;
        }

        void OnDestroy()
        {
            if (runtimeMesh)
                Destroy(runtimeMesh);
        }
    }

}
