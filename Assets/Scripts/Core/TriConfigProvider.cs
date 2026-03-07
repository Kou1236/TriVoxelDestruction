using UnityEngine;

namespace TriVoxel.Runtime
{
    public static class TriConfigProvider
    {
        private static TriDestructionConfig generatedDefaultConfig;
        private static bool loggedMissingConfigWarning;

        public static TriDestructionConfig Resolve(TriDestructionConfig configured)
        {
            if (configured)
            {
                configured.EnsureMaterialProfileCompatibility();
                return configured;
            }

            if (!generatedDefaultConfig)
            {
                generatedDefaultConfig = ScriptableObject.CreateInstance<TriDestructionConfig>();
                generatedDefaultConfig.name = "GeneratedDefaultTriDestructionConfig";
                generatedDefaultConfig.hideFlags = HideFlags.DontSave;
            }

            if (!loggedMissingConfigWarning)
            {
                Debug.LogWarning(
                    "[TriConfigProvider] No TriDestructionConfig asset was assigned. Falling back to an in-memory default config.");
                loggedMissingConfigWarning = true;
            }

            generatedDefaultConfig.EnsureMaterialProfileCompatibility();
            return generatedDefaultConfig;
        }
    }
}