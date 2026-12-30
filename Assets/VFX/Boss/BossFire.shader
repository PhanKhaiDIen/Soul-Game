Shader "Soul/Boss Fire"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("Heat / smoke / opacity", 2D) = "white" {}
        _Tint ("Smoke tint", Color) = (1,1,1,1)
        _Intensity ("Heat intensity", Float) = 1
        [Toggle(_FLIPBOOKBLENDING_ON)] _Flipbook ("Frame blending", Float) = 0
        _SoftDistance ("Depth fade (m, 0 = off)", Float) = 0.35
        _Smoke ("Smoke left after the heat is gone", Range(0,1)) = 1
        [Toggle] _Gold ("Gold sparks", Float) = 0
        [Toggle] _Streak ("Thin streak", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma shader_feature_local _FLIPBOOKBLENDING_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "BossLight.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Intensity, _SoftDistance, _Flipbook, _Gold, _Streak, _Smoke;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
                #if defined(_FLIPBOOKBLENDING_ON)
                    float blend : TEXCOORD1;
                #endif
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
                float3 blendDepthFog : TEXCOORD1;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS);
                o.positionCS = p.positionCS;
                o.uv = v.uv;
                o.color = v.color;
                o.blendDepthFog = float3(0.0, -p.positionVS.z, ComputeFogFactor(p.positionCS.z));
                #if defined(_FLIPBOOKBLENDING_ON)
                    o.blendDepthFog.x = v.blend;
                #endif
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float4 data = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
                #if defined(_FLIPBOOKBLENDING_ON)
                    float4 nextFrame = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.zw);
                    data = lerp(data, nextFrame, i.blendDepthFog.x);
                #endif
                if (_Streak > 0.5)
                {
                    float2 d = i.uv.xy * 2.0 - 1.0;
                    data = float4(saturate(1.0 - dot(d, d)), 0.0, 0.0, 0.0);
                }
                float h = saturate(data.r * i.color.r);
                float edge = saturate((h - (1.0 - i.color.a)) * 32.0);
                float3 fire = _Gold > 0.5 ? float3(2.5, 1.15, 0.19) * h : Ramp(h);
                float opacity = data.a * i.color.a * lerp(_Smoke, 1.0, saturate(h * 4.0));
                // Khói bụi ăn theo nắng và trời, nên tự tối đi và ngả xanh ở giai đoạn 2
                float3 smoke = data.g * _Tint.rgb * i.color.g * (_MainLightColor.rgb * 0.24 + unity_AmbientSky.rgb * 0.9);
                if (data.g > 0.0) smoke = MixFog(smoke, i.blendDepthFog.z);
                float4 result = float4(smoke * opacity + fire * (_Intensity * edge), opacity);
                UNITY_BRANCH
                if (_SoftDistance > 0.0)
                {
                    float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                    float depth = IsPerspectiveProjection() ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
                    result *= saturate((depth - i.blendDepthFog.y) / _SoftDistance);
                }
                return result;
            }
            ENDHLSL
        }
    }
}
