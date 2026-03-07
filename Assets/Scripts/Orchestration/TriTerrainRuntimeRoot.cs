using UnityEngine;

namespace TriVoxel.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TriDestructionOrchestrator))]
    public sealed class TriTerrainRuntimeRoot : MonoBehaviour
    {
        [SerializeField] private TriDestructionOrchestrator orchestrator;
        [SerializeField] private Camera runtimeCamera;
        [SerializeField] private TriDestructionConfig destructionConfig;
        [SerializeField] private TriGameplayPresentationConfig presentationConfig;
        [SerializeField] private bool initializeOnAwake = true;

        void Reset()
        {
            BindRuntimeDependencies();
        }

        void Awake()
        {
            BindRuntimeDependencies();
            if (initializeOnAwake)
                EnsureBoundAndInitialized();
        }

        public void BindRuntimeDependencies()
        {
            if (!orchestrator)
                orchestrator = GetComponent<TriDestructionOrchestrator>();
            if (!orchestrator)
                return;

            if (runtimeCamera && !orchestrator.cam)
                orchestrator.cam = runtimeCamera;
            if (destructionConfig && !orchestrator.tuning)
                orchestrator.tuning = destructionConfig;
            if (presentationConfig && !orchestrator.gameplayPresentationConfig)
                orchestrator.gameplayPresentationConfig = presentationConfig;
        }

        public void EnsureBoundAndInitialized()
        {
            BindRuntimeDependencies();
            orchestrator?.EnsureRuntimeInitialized();
        }
    }
}
