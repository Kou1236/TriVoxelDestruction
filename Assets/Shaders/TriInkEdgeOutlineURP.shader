Shader "TriVoxel/InkEdgeOutlineURP"
{
    Properties
    {
        _InkColor ("Ink Color", Color) = (0.09, 0.09, 0.09, 0.95)
        _InnerFeather ("Inner Feather", Range(0.05, 1.0)) = 0.45
        _NoiseAmount ("Noise Amount", Range(0, 1)) = 0.2
        _NoiseFrequency ("Noise Frequency", Float) = 18
        _AlphaClip ("Alpha Clip", Range(0, 1)) = 0.12
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "InkOutline"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _InkColor;
                float _InnerFeather;
                float _NoiseAmount;
                float _NoiseFrequency;
                float _AlphaClip;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float edgeFade = 1.0 - smoothstep(1.0 - _InnerFeather, 1.0, input.uv.y);
                float noise = Hash21(input.uv * float2(_NoiseFrequency, 11.37));
                float rough = (noise - 0.5) * 2.0;
                float alpha = saturate(edgeFade - rough * _NoiseAmount * 0.35);

                clip(alpha - _AlphaClip);
                return half4(_InkColor.rgb, _InkColor.a * alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
