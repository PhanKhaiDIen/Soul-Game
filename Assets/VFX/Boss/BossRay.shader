// Chùm sáng phụt qua kẽ nứt: mỗi tia là một dải mỏng luôn quay về máy quay, mờ dần khi ra xa, lấp lánh bụi
Shader "Soul/Boss Ray"
{
    Properties { [NoScaleOffset] _MembraneMap ("Grain", 2D) = "white" {} _Heat ("Light", Float) = 1 _Length ("Reach", Float) = 7 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+6" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "BossLight.hlsl"
            TEXTURE2D(_MembraneMap); SAMPLER(sampler_MembraneMap);
            CBUFFER_START(UnityPerMaterial)
                float _Heat, _Length;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float depth : TEXCOORD1; };
            // normal: hướng tia. uv.x ngang -1..1, uv.y dọc 0..1. uv1: ngẫu nhiên, lúc bắt đầu hiện
            Varyings Vert(float4 p : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0, float2 r : TEXCOORD1)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(p.xyz), way = normalize(TransformObjectToWorldDir(n)), sway = float3(sin(_Time.y * 0.9 + r.x * 40.0), cos(_Time.y * 0.7 + r.x * 23.0), sin(_Time.y * 0.8 + r.x * 61.0)) * 0.07;
                way = normalize(way + sway);
                float3 mid = at + way * (uv.y * _Length * (0.55 + 0.75 * r.x)), side = normalize(cross(way, _WorldSpaceCameraPos - mid));
                mid += side * uv.x * lerp(0.05, 0.30 + 0.55 * r.x * r.x, uv.y);
                o.positionCS = TransformWorldToHClip(mid);
                o.uv = float4(uv, r);
                o.depth = -TransformWorldToView(mid).z;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float shown = saturate((_Heat - i.uv.w) * 2.0);
                float grain = SAMPLE_TEXTURE2D(_MembraneMap, sampler_MembraneMap, float2(i.uv.x * 0.10 + i.uv.z * 7.0, i.uv.y * 0.35 - _Time.y * 0.10)).g;
                float across = saturate(1.0 - abs(i.uv.x)), soft = saturate((LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams) - i.depth) * 1.2);
                float a = across * across * pow(saturate(1.0 - i.uv.y), 1.7) * (0.35 + 0.9 * grain) * shown * soft * saturate(i.depth * 0.25 - 0.4);
                return float4(lerp(_BossMid.rgb, _BossHot.rgb, a * a) * (a * 0.15 * min(_Heat, 2.5)), 0.0);
            }
            ENDHLSL
        }
    }
}
