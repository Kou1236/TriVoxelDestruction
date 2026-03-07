using UnityEngine;

namespace TriVoxel.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TriCollapseChunkAssetOwner : MonoBehaviour
    {
        public Mesh runtimeMesh;
        public TriGameplayPresentationConfig runtimePresentationConfig;

        void OnDestroy()
        {
            DestroyRuntimeObject(runtimeMesh);
            DestroyRuntimeObject(runtimePresentationConfig);
            runtimeMesh = null;
            runtimePresentationConfig = null;
        }

        static void DestroyRuntimeObject(Object obj)
        {
            if (!obj)
                return;

            if (UnityEngine.Application.isPlaying)
                Object.Destroy(obj);
            else
                Object.DestroyImmediate(obj);
        }
    }
}
