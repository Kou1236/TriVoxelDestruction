using UnityEngine;

namespace TriVoxel.Runtime
{
    [System.Serializable]
    public enum TriAnchorOverrideMode
    {
        Auto = 0,
        ForceAnchored = 1,
        ForceUnanchored = 2
    }

    [System.Serializable]
    public struct TriMaterialProfile
    {
        public string name;
        public TriAnchorOverrideMode anchorOverride;
        public bool diggable;
        public bool explosionDestructible;
        [Min(0f)] public float blastResistance;
        [Min(0f)] public float digResistance;
        [Min(0f)] public float damageMultiplier;
        [Min(0f)] public float stressConductivity;
        [Min(0f)] public float edgeStrengthMultiplier;
    }
}