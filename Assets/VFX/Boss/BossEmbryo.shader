// Da non dưới lớp vỏ: màng phôi có mạch máu, sáng từ bên trong. Dùng làm lõi trong khe nứt, và làm lớp sáng nguội dần trên thân mới sinh
Shader "Soul/Boss Embryo"
{
    Properties
    {
        [NoScaleOffset] _MembraneMap ("Living membrane", 2D) = "blue" {}
        _Heat ("Light", Float) = 1
        _Inset ("Pulled in under the shell", Float) = 0
        _Cool ("Burnt off", Range(0,1)) = 0
        _Tile ("Tiles", Float) = 6
        [Enum(UnityEngine.Rendering.BlendMode)] _Into ("Blend into", Float) = 0
        _Pull ("Depth offset: -1 over the skin, 1 behind the shell", Float) = 1
        [Toggle] _Write ("Write depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+1" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One [_Into]
            ZWrite [_Write]
            ZTest LEqual
            Offset [_Pull], [_Pull]
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BossLight.hlsl"
            TEXTURE2D(_MembraneMap); SAMPLER(sampler_MembraneMap);
            CBUFFER_START(UnityPerMaterial)
                float _Heat, _Inset, _Cool, _Tile, _Into, _Write, _Pull;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 view : TEXCOORD2; float fog : TEXCOORD3; };
            Varyings Vert(float4 p : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.normal = TransformObjectToWorldNormal(n);
                float3 world = TransformObjectToWorld(p.xyz) - o.normal * _Inset;
                o.positionCS = TransformWorldToHClip(world);
                o.view = GetWorldSpaceViewDir(world);
                o.uv = uv * _Tile;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float3 skin = SAMPLE_TEXTURE2D(_MembraneMap, sampler_MembraneMap, i.uv).rgb, slow = SAMPLE_TEXTURE2D(_MembraneMap, sampler_MembraneMap, i.uv * 0.43 + float2(0.01, 0.017) * t).rgb;
                float facing = saturate(dot(normalize(i.normal), normalize(i.view))), rim = pow(1.0 - facing, 2.2);
                float vein = saturate(1.0 - skin.b * 1.35), body = skin.g * skin.g * 1.25 + slow.g * 0.30;
                // Nguội từ chỗ dày tới chỗ mỏng, mạch máu còn sáng sau cùng
                float left = saturate((1.0 - _Cool) * 1.7 - slow.b * 0.75 + vein * 0.22 * step(0.02, 1.0 - _Cool));
                left *= saturate((1.0 - _Cool) * 6.0);
                float h = lerp(body, 0.16 + body * 0.62 + rim * 0.75, _Into) + vein * 0.12;
                float3 col = Ramp(saturate(h * (0.45 + 0.55 * left) * min(_Heat, 1.5))) * (h * _Heat * left);
                return float4(_Into > 0.5 ? col : MixFog(col, i.fog), 1.0);
            }
            ENDHLSL
        }
    }
}
