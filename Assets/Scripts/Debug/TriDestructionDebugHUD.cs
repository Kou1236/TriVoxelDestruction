using UnityEngine;

// Legacy placeholder kept only to strip old scene/prefab components without leaving Missing Script references.

namespace TriVoxel.Runtime
{
    public class TriDestructionDebugHUD : MonoBehaviour
    {
        void Awake()
        {
            if (UnityEngine.Application.isPlaying)
                Destroy(this);
            else
                enabled = false;
        }
    }
}
