using UnityEngine;

namespace TriVoxel.Runtime
{
    public static class TriMaterialProfileUtil
    {
        const float MinEdgeStrengthMultiplier = 0.0001f;
        const float MinResistance = 0.0001f;

        static bool TryGetProfile(TriDestructionConfig config, int materialId, out TriMaterialProfile profile)
        {
            profile = default;
            if (config == null || config.materialProfiles == null || config.materialProfiles.Length == 0)
                return false;

            int id = Mathf.Clamp(materialId, 0, config.materialProfiles.Length - 1);
            profile = config.materialProfiles[id];
            return true;
        }

        public static bool IsDiggable(TriDestructionConfig config, int materialId)
        {
            if (!TryGetProfile(config, materialId, out TriMaterialProfile profile))
                return true;

            return profile.diggable;
        }

        public static bool IsExplosionDestructible(TriDestructionConfig config, int materialId)
        {
            if (!TryGetProfile(config, materialId, out TriMaterialProfile profile))
                return true;

            return profile.explosionDestructible;
        }

        public static TriAnchorOverrideMode GetAnchorOverride(TriDestructionConfig config, int materialId)
        {
            if (!TryGetProfile(config, materialId, out TriMaterialProfile profile))
                return TriAnchorOverrideMode.Auto;

            return profile.anchorOverride;
        }

        public static float GetDamageMultiplier(TriDestructionConfig config, int materialId)
        {
            if (!TryGetProfile(config, materialId, out TriMaterialProfile profile))
                return 1f;

            return Mathf.Max(0f, profile.damageMultiplier);
        }

        public static float GetBlastResistance(TriDestructionConfig config, int materialId)
        {
            if (!TryGetProfile(config, materialId, out TriMaterialProfile profile))
                return 1f;

            return Mathf.Max(MinResistance, profile.blastResistance);
        }

        public static float GetDigResistance(TriDestructionConfig config, int materialId)
        {
            if (!TryGetProfile(config, materialId, out TriMaterialProfile profile))
                return 1f;

            return Mathf.Max(MinResistance, profile.digResistance);
        }

        public static float GetExplosionDamageMultiplier(TriDestructionConfig config, int materialId)
        {
            float baseMultiplier = GetDamageMultiplier(config, materialId);
            float resistance = GetBlastResistance(config, materialId);
            return baseMultiplier / resistance;
        }

        public static float GetDigDamageMultiplier(TriDestructionConfig config, int materialId)
        {
            float baseMultiplier = GetDamageMultiplier(config, materialId);
            float resistance = GetDigResistance(config, materialId);
            return baseMultiplier / resistance;
        }

        public static float GetStressConductivity(TriDestructionConfig config, int materialId)
        {
            if (!TryGetProfile(config, materialId, out TriMaterialProfile profile))
                return 1f;

            return Mathf.Max(0f, profile.stressConductivity);
        }

        public static float GetEdgeStrengthMultiplier(
            TriDestructionConfig config,
            int materialIdA,
            int materialIdB,
            bool hasSecondMaterial)
        {
            float a = GetSingleEdgeStrengthMultiplier(config, materialIdA);
            if (!hasSecondMaterial)
                return a;

            float b = GetSingleEdgeStrengthMultiplier(config, materialIdB);
            return Mathf.Max(MinEdgeStrengthMultiplier, (a + b) * 0.5f);
        }

        static float GetSingleEdgeStrengthMultiplier(TriDestructionConfig config, int materialId)
        {
            if (!TryGetProfile(config, materialId, out TriMaterialProfile profile))
                return 1f;

            float authored = profile.edgeStrengthMultiplier;
            if (authored <= 0.0001f)
                return 1f;

            return authored;
        }
    }
}