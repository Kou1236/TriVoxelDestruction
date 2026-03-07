using UnityEngine;

namespace TriVoxel.Runtime
{
    [CreateAssetMenu(fileName = "TriDestructionConfig", menuName = "TriVoxel/Destruction Config")]
    public class TriDestructionConfig : ScriptableObject
    {
        [SerializeField, HideInInspector] private bool materialBooleanFlagsInitialized;
        [SerializeField, HideInInspector] private bool materialResistanceInitialized;

        [Header("Scale Normalization")]
        public bool useTerrainRelativeThresholds = true;
        [Min(0.1f)] public float thresholdReferenceHeight = 10f;

        [Header("Traversal Backend")]
        public TriTraversalBackendMode traversalBackend = TriTraversalBackendMode.MainThread;

        [Header("Edge")]
        public float initialEdgeStrength = 1f;

        [Header("Anchor")]
        [Min(0f)] public float anchorBandWorld = 0.05f;
        [Range(0f, 0.2f)] public float anchorBandRatio = 0.015f;
        public bool anchorRequireBoundaryEdge = true;

        [Header("Damage")]
        public float clickDamage = 0.4f;
        public float explosionDamageMultiplier = 1f;
        public TriMaterialProfile[] materialProfiles = new[]
        {
            new TriMaterialProfile
            {
                name = "Default",
                anchorOverride = TriAnchorOverrideMode.Auto,
                diggable = true,
                explosionDestructible = true,
                blastResistance = 1f,
                digResistance = 1f,
                damageMultiplier = 1f,
                stressConductivity = 1f,
                edgeStrengthMultiplier = 1f
            }
        };
        public int protrudingTipIterations = 3;
        public bool useStressPropagation = true;
        public int stressSourceCount = 3;
        public int stressMaxHops = 10;
        public float stressFalloffPerHop = 0.72f;
        public float stressDelayPerHop = 0.05f;
        public float stressMinDamage = 0.03f;
        public int stressMaxQueuedHits = 20000;
        [Min(1)] public int stressApplyBudgetPerFrame = 256;

        public void EnsureMaterialProfileCompatibility()
        {
            if (materialProfiles == null || materialProfiles.Length == 0)
            {
                materialProfiles = new[]
                {
                    new TriMaterialProfile
                    {
                        name = "Default",
                        anchorOverride = TriAnchorOverrideMode.Auto,
                        diggable = true,
                        explosionDestructible = true,
                        blastResistance = 1f,
                        digResistance = 1f,
                        damageMultiplier = 1f,
                        stressConductivity = 1f,
                        edgeStrengthMultiplier = 1f
                    }
                };
            }

            if (!materialBooleanFlagsInitialized)
            {
                for (int i = 0; i < materialProfiles.Length; i++)
                {
                    TriMaterialProfile p = materialProfiles[i];
                    p.diggable = true;
                    p.explosionDestructible = true;
                    materialProfiles[i] = p;
                }

                materialBooleanFlagsInitialized = true;
            }

            if (!materialResistanceInitialized)
            {
                for (int i = 0; i < materialProfiles.Length; i++)
                {
                    TriMaterialProfile p = materialProfiles[i];
                    if (p.blastResistance <= 0f)
                        p.blastResistance = 1f;
                    if (p.digResistance <= 0f)
                        p.digResistance = 1f;
                    materialProfiles[i] = p;
                }

                materialResistanceInitialized = true;
            }
        }
    }
}