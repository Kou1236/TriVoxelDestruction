using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    [RequireComponent(typeof(TriVoxelMeshContext))]
    [RequireComponent(typeof(MeshRenderer))]
    public partial class TriFractureSystem : MonoBehaviour
    {
        const int LocalResolveSeedMax = 192;
        const int LocalResolveExpandedSeedMax = 1024;
        const int LocalResolveVisitedMax = 4096;

        public TriDestructionConfig tuning;
        TriTraversalBackendMode traversalBackend = TriTraversalBackendMode.MainThread;
        readonly List<int> lastRemovedTriangles = new List<int>();
        readonly Queue<int> traversalQueue = new Queue<int>(512);
        readonly List<int> detachedGroupBuffer = new List<int>(256);
        readonly List<int> localResolveSeedBuffer = new List<int>(256);
        readonly List<int> localComponentBuffer = new List<int>(256);
        int[] supportedMarks;
        int supportedToken = 1;
        int[] componentMarks;
        int componentToken = 1;
        int[] localResolveSeedMarks;
        int localResolveSeedToken = 1;

        TriVoxelMeshContext context;

        public IReadOnlyList<int> LastRemovedTriangles => lastRemovedTriangles;

        void Awake()
        {
            context = GetComponent<TriVoxelMeshContext>();
            ApplyTuning();
        }

        public void ApplyExternalTuning(TriDestructionConfig externalTuning)
        {
            tuning = externalTuning;
            ApplyTuning();
        }

        void ApplyTuning()
        {
            tuning = TriConfigProvider.Resolve(tuning);
            if (!tuning)
                return;

            traversalBackend = tuning.traversalBackend;
        }

        void OnDestroy()
        {
            DisposeJobBuffers();
        }

    }
}