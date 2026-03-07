using UnityEngine;

namespace TriVoxel.Runtime
{
    public class TriGroundOutlinePropertyDriver : MonoBehaviour
    {
        // Outline is removed from the runtime shader pipeline.
        // Keep this component as a no-op to avoid Missing Script on old scenes/prefabs.
    }
}