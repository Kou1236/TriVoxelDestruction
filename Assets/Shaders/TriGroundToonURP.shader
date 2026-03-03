Shader "TriVoxel/TriGroundToonURP"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _UseBaseMap ("Use Base Map", Range(0, 1)) = 0
        _AlphaClip ("Alpha Clip", Range(0, 1)) = 0.1
        _LightStrength ("Light Strength", Range(0, 1)) = 0.35
        _AmbientStrength ("Ambient Strength", Range(0, 1)) = 0.25
        _ToonThreshold1 ("Toon Threshold 1", Range(0, 1)) = 0.35
        _ToonThreshold2 ("Toon Threshold 2", Range(0, 1)) = 0.7
        _ToonDark ("Toon Dark Band", Range(0, 1.5)) = 0.35
        _ToonMid ("Toon Mid Band", Range(0, 1.5)) = 0.7
        _ToonLight ("Toon Light Band", Range(0, 2)) = 1.05
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Base"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _BaseMap_ST;
                float _UseBaseMap;
                float _AlphaClip;
                float _LightStrength;
                float _AmbientStrength;
                float _ToonThreshold1;
                float _ToonThreshold2;
                float _ToonDark;
                float _ToonMid;
                float _ToonLight;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS);
                output.positionCS = pos.positionCS;
                output.normalWS = nrm.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half useMap = saturate(_UseBaseMap);
                half4 texColor = half4(1.0h, 1.0h, 1.0h, 1.0h);
                if (useMap > 0.001h)
                    texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);

                half alpha = lerp(1.0h, texColor.a, useMap) * _BaseColor.a;
                clip(alpha - _AlphaClip);

                half3 albedo = lerp(half3(1.0h, 1.0h, 1.0h), texColor.rgb, useMap) * _BaseColor.rgb;
                Light mainLight = GetMainLight();
                half3 normalWS = normalize(input.normalWS);
                half ndotl = saturate(abs(dot(normalWS, normalize(mainLight.direction))));
                half t1 = saturate(_ToonThreshold1);
                half t2 = max(t1 + 0.001h, saturate(_ToonThreshold2));
                half toonBand = ndotl < t1 ? _ToonDark : (ndotl < t2 ? _ToonMid : _ToonLight);
                half3 lit = albedo * (_AmbientStrength + mainLight.color * toonBand);
                half3 finalColor = lerp(albedo, lit, saturate(_LightStrength));
                return half4(finalColor, alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
