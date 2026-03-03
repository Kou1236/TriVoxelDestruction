using UnityEngine;

// Legacy placeholder kept only to strip old scene/prefab components without leaving Missing Script references.
public class TriDestructionDebugHUD : MonoBehaviour
{
    void Awake()
    {
        if (Application.isPlaying)
            Destroy(this);
        else
            enabled = false;
    }
}
