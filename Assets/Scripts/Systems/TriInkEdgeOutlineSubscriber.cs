using UnityEngine;
using UnityEngine.Rendering;

namespace TriVoxel.Runtime
{
    [RequireComponent(typeof(TriDestructionOrchestrator), typeof(TriVoxelMeshContext))]
    public class TriInkEdgeOutlineSubscriber : MonoBehaviour
    {
        const string OutlineObjectName = "__TriInkEdgeOutline";
        const string OutlineShaderName = "TriVoxel/InkEdgeOutlineURP";
        static readonly int InkColorId = Shader.PropertyToID("_InkColor");
        static readonly int InnerFeatherId = Shader.PropertyToID("_InnerFeather");
        static readonly int NoiseAmountId = Shader.PropertyToID("_NoiseAmount");
        static readonly int NoiseFrequencyId = Shader.PropertyToID("_NoiseFrequency");
        static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");

        TriDestructionOrchestrator orchestrator;
        TriVoxelMeshContext context;
        readonly TriInkEdgeOutlineMeshBuilder outlineBuilder = new TriInkEdgeOutlineMeshBuilder();

        Mesh outlineMesh;
        Material outlineMaterial;
        MeshFilter outlineMeshFilter;
        MeshRenderer outlineMeshRenderer;

        void Awake()
        {
            orchestrator = GetComponent<TriDestructionOrchestrator>();
            context = GetComponent<TriVoxelMeshContext>();
        }

        void OnEnable()
        {
            if (!orchestrator)
                orchestrator = GetComponent<TriDestructionOrchestrator>();

            if (!orchestrator)
                return;

            orchestrator.RuntimeInitialized += OnRuntimeInitialized;
            orchestrator.RuntimeMeshCommitted += OnRuntimeMeshCommitted;
        }

        void OnDisable()
        {
            if (!orchestrator)
                return;

            orchestrator.RuntimeInitialized -= OnRuntimeInitialized;
            orchestrator.RuntimeMeshCommitted -= OnRuntimeMeshCommitted;
        }

        void OnDestroy()
        {
            if (outlineMesh)
                DestroyRuntimeObject(outlineMesh);
            if (outlineMaterial)
                DestroyRuntimeObject(outlineMaterial);
        }

        void Update()
        {
            if (!orchestrator || !outlineMeshRenderer || !outlineMaterial)
                return;

            bool enabledNow = orchestrator.enableInkEdgeOutline;
            if (!enabledNow)
            {
                outlineMeshRenderer.enabled = false;
                return;
            }

            ApplyMaterialSettings();
            if (!outlineMeshRenderer.enabled && outlineMesh && outlineMesh.vertexCount > 0)
                outlineMeshRenderer.enabled = true;
        }

        void OnRuntimeInitialized(TriTerrainRuntimeInitializedEvent runtimeEvent)
        {
            if (!context)
                context = runtimeEvent.Context ? runtimeEvent.Context : GetComponent<TriVoxelMeshContext>();

            EnsureOutlineObjects();
            RebuildOutline();
        }

        void OnRuntimeMeshCommitted(TriRuntimeMeshAppliedEvent runtimeEvent)
        {
            float telemetryStartAt = Time.realtimeSinceStartup;
            EnsureOutlineObjects();
            RebuildOutline();
            if (orchestrator)
            {
                float elapsedMs = (Time.realtimeSinceStartup - telemetryStartAt) * 1000f;
                orchestrator.ReportRuntimeMeshAppliedSubscriberElapsed("outline-rebuild", elapsedMs);
            }
        }

        void EnsureOutlineObjects()
        {
            if (!orchestrator)
                return;

            Transform existing = transform.Find(OutlineObjectName);
            GameObject outlineObject = existing ? existing.gameObject : new GameObject(OutlineObjectName);
            if (!existing)
                outlineObject.transform.SetParent(transform, false);

            outlineMeshFilter = outlineObject.GetComponent<MeshFilter>();
            if (!outlineMeshFilter)
                outlineMeshFilter = outlineObject.AddComponent<MeshFilter>();

            outlineMeshRenderer = outlineObject.GetComponent<MeshRenderer>();
            if (!outlineMeshRenderer)
                outlineMeshRenderer = outlineObject.AddComponent<MeshRenderer>();

            if (!outlineMesh)
            {
                outlineMesh = new Mesh
                {
                    name = "TriInkEdgeOutlineMesh"
                };
                outlineMesh.MarkDynamic();
            }

            outlineMeshFilter.sharedMesh = outlineMesh;
            EnsureMaterial();
            ApplyRendererSettings();
            ApplyMaterialSettings();
        }

        void EnsureMaterial()
        {
            Shader shader = ResolveOutlineShader();
            if (!shader)
            {
                if (outlineMaterial)
                {
                    DestroyRuntimeObject(outlineMaterial);
                    outlineMaterial = null;
                }

                Debug.LogWarning(
                    $"[TriInkEdgeOutlineSubscriber] Shader not found: {OutlineShaderName}. " +
                    "For build stability, assign TriGameplayPresentationConfig.inkEdgeOutlineShader.");
                return;
            }

            if (outlineMaterial && outlineMaterial.shader == shader)
                return;

            if (outlineMaterial)
                DestroyRuntimeObject(outlineMaterial);

            outlineMaterial = new Material(shader)
            {
                name = "TriInkEdgeOutlineRuntimeMaterial"
            };
        }

        Shader ResolveOutlineShader()
        {
            if (orchestrator &&
                orchestrator.gameplayPresentationConfig &&
                orchestrator.gameplayPresentationConfig.inkEdgeOutlineShader)
            {
                return orchestrator.gameplayPresentationConfig.inkEdgeOutlineShader;
            }

            return Shader.Find(OutlineShaderName);
        }

        void ApplyRendererSettings()
        {
            if (!outlineMeshRenderer)
                return;

            outlineMeshRenderer.sharedMaterial = outlineMaterial;
            outlineMeshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            outlineMeshRenderer.receiveShadows = false;
            outlineMeshRenderer.lightProbeUsage = LightProbeUsage.Off;
            outlineMeshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            outlineMeshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            outlineMeshRenderer.allowOcclusionWhenDynamic = false;
        }

        void ApplyMaterialSettings()
        {
            if (!outlineMaterial || !orchestrator)
                return;

            outlineMaterial.SetColor(InkColorId, orchestrator.inkEdgeOutlineColor);
            outlineMaterial.SetFloat(InnerFeatherId, orchestrator.inkEdgeOutlineInnerFeather);
            outlineMaterial.SetFloat(NoiseAmountId, orchestrator.inkEdgeOutlineNoiseAmount);
            outlineMaterial.SetFloat(NoiseFrequencyId, orchestrator.inkEdgeOutlineNoiseFrequency);
            outlineMaterial.SetFloat(AlphaClipId, orchestrator.inkEdgeOutlineAlphaClip);
        }

        void RebuildOutline()
        {
            if (!outlineMesh)
                return;

            bool enabledNow = orchestrator && orchestrator.enableInkEdgeOutline;
            if (!enabledNow || !outlineMaterial || context == null || context.cells == null || context.edges == null || context.vertices == null)
            {
                outlineMesh.Clear();
                if (outlineMeshRenderer)
                    outlineMeshRenderer.enabled = false;
                return;
            }

            int triangles = outlineBuilder.Build(
                outlineMesh,
                context.cells,
                context.edges,
                context.vertices,
                orchestrator.inkEdgeOutlineWidth,
                orchestrator.inkEdgeOutlineDepthOffset);

            if (outlineMeshRenderer)
                outlineMeshRenderer.enabled = triangles > 0;
        }

        static void DestroyRuntimeObject(Object obj)
        {
            if (!obj)
                return;

            if (UnityEngine.Application.isPlaying)
                Object.Destroy(obj);
            else
                Object.DestroyImmediate(obj);
        }
    }
}
