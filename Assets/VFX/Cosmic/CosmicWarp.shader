// Không khí bị nén, trọng lực méo: bẻ cong hình phía sau một khối cầu
Shader "Soul/Cosmic Warp"
{
    Properties { [NoScaleOffset] _CosmicNoise ("Noise", 2D) = "gray" {} _Power ("Power", Float) = 0.05 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-60" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_CosmicNoise); SAMPLER(sampler_CosmicNoise);
            CBUFFER_START(UnityPerMaterial)
                float _Power;
            CBUFFER_END
            float _CosmicTime;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalVS : TEXCOORD1; float left : TEXCOORD2; };
            Varyings Vert(float3 p : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0, float4 color : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(p);
                o.normalVS = mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldNormal(n));
                o.uv = uv;
                o.left = color.a;       // Hạt thì yếu dần theo tuổi, lưới thường không có màu thì coi như 1
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalVS);
                float rim = saturate(1.0 - abs(n.z));
                float shell = smoothstep(0.0, 0.45, rim) * smoothstep(1.0, 0.7, rim);
                float2 boil = SAMPLE_TEXTURE2D(_CosmicNoise, sampler_CosmicNoise, i.uv * 3.0 + _CosmicTime * 0.2).rg - 0.5;
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS) - (n.xy + boil) * shell * (_Power * i.left);
                return float4(SampleSceneColor(uv), saturate(shell * 3.0));
            }
            ENDHLSL
        }
    }
}
