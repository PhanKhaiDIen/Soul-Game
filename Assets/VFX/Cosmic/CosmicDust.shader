// Bụi và khói cuộn: hình lấy từ nhiễu mây nên mỗi cụm một dáng, tự đổ bóng theo nắng, bụng khói ăn ánh sáng của vết nứt
Shader "Soul/Cosmic Dust"
{
    Properties
    {
        [NoScaleOffset] _CosmicNoise ("Noise", 2D) = "gray" {}
        _Tint ("Tint", Color) = (0.62,0.60,0.62,1)
        [HDR] _Glow ("Light from the cracks", Color) = (0.10,0.14,0.62,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "RenderType"="Transparent" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_CosmicNoise); SAMPLER(sampler_CosmicNoise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Glow;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; };       // uv.zw: số ngẫu nhiên của hạt
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; float2 sun : TEXCOORD1; float eye : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(world);
                o.color = v.color;
                o.uv = v.uv;
                o.sun = normalize(mul((float3x3)UNITY_MATRIX_V, _MainLightPosition.xyz) + 0.0001).xy;
                o.eye = -TransformWorldToView(world).z;
                return o;
            }
            float Puff(float2 p, float2 seed)
            {
                float a = SAMPLE_TEXTURE2D(_CosmicNoise, sampler_CosmicNoise, p * 0.19 + seed * 7.0).r, b = SAMPLE_TEXTURE2D(_CosmicNoise, sampler_CosmicNoise, p * 0.47 + seed.yx * 11.0).r;
                return a * 0.82 + b * 0.24 - dot(p, p) * 0.80;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv.xy * 2.0 - 1.0;
                float thick = Puff(p, i.uv.zw), life = i.color.a;
                float solid = smoothstep(0.34 - 0.42 * life, 0.98 - 0.42 * life, thick) * smoothstep(1.0, 0.72, length(p)) * saturate(life * 2.0);
                float toward = Puff(p + i.sun * 0.16, i.uv.zw), lit = saturate(0.45 + (thick - toward) * 2.4 + dot(p, i.sun) * 0.25);
                float3 col = _Tint.rgb * i.color.r * (_MainLightColor.rgb * (0.05 + 0.55 * lit * lit) + unity_AmbientSky.rgb * 0.75);
                col += _Glow.rgb * saturate(0.25 - p.y * 0.7) * (1.0 - thick * 0.6) * i.color.b;
                float depth = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                solid *= saturate((depth - i.eye) * 0.7) * saturate((i.eye - 1.0) * 0.35);
                return float4(col * solid, solid);
            }
            ENDHLSL
        }
    }
}
