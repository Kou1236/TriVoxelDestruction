using System.Collections.Generic;
using TriVoxel.Runtime.Application.Config;

namespace TriVoxel.Runtime
{
    public readonly struct TriTerrainRuntimeInitializedEvent
    {
        public TriTerrainRuntimeInitializedEvent(
            TriDestructionOrchestrator orchestrator,
            TriVoxelMeshContext context,
            TriDestructionConfig destructionConfig,
            TriGameplayPresentationConfig presentationConfig,
            TriGameplayPresentationSnapshot presentationSnapshot)
        {
            Orchestrator = orchestrator;
            Context = context;
            DestructionConfig = destructionConfig;
            PresentationConfig = presentationConfig;
            PresentationSnapshot = presentationSnapshot;
        }

        public TriDestructionOrchestrator Orchestrator { get; }
        public TriVoxelMeshContext Context { get; }
        public TriDestructionConfig DestructionConfig { get; }
        public TriGameplayPresentationConfig PresentationConfig { get; }
        public TriGameplayPresentationSnapshot PresentationSnapshot { get; }
    }

    public readonly struct TriTrianglesRemovedBatchEvent
    {
        public TriTrianglesRemovedBatchEvent(
            TriDestructionOrchestrator orchestrator,
            IReadOnlyList<int> removedTriangles,
            bool forceImmediateSupportRemoval)
        {
            Orchestrator = orchestrator;
            RemovedTriangles = removedTriangles;
            ForceImmediateSupportRemoval = forceImmediateSupportRemoval;
        }

        public TriDestructionOrchestrator Orchestrator { get; }
        public IReadOnlyList<int> RemovedTriangles { get; }
        public bool ForceImmediateSupportRemoval { get; }
    }

    public readonly struct TriRuntimeMeshAppliedEvent
    {
        public TriRuntimeMeshAppliedEvent(
            TriDestructionOrchestrator orchestrator,
            bool geometryChanged,
            bool forcedEvent,
            bool forceImmediate)
        {
            Orchestrator = orchestrator;
            GeometryChanged = geometryChanged;
            ForcedEvent = forcedEvent;
            ForceImmediate = forceImmediate;
        }

        public TriDestructionOrchestrator Orchestrator { get; }
        public bool GeometryChanged { get; }
        public bool ForcedEvent { get; }
        public bool ForceImmediate { get; }
    }

    public readonly struct TriCollapseChunkSpawnedEvent
    {
        public TriCollapseChunkSpawnedEvent(
            TriDestructionOrchestrator orchestrator,
            string chunkId,
            int triangleCount,
            float area,
            UnityEngine.GameObject chunkRoot)
        {
            Orchestrator = orchestrator;
            ChunkId = chunkId;
            TriangleCount = triangleCount;
            Area = area;
            ChunkRoot = chunkRoot;
        }

        public TriDestructionOrchestrator Orchestrator { get; }
        public string ChunkId { get; }
        public int TriangleCount { get; }
        public int RemovedTriangleCount => TriangleCount;
        public float Area { get; }
        public UnityEngine.GameObject ChunkRoot { get; }
    }
}
