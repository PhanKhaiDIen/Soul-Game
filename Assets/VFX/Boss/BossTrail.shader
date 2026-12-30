// Vệt vuốt: một lưỡi cong sắc, sống giữa nóng trắng, hai bên xé thành sợi rồi đứt vụn dần về đuôi
Shader "Soul/Boss Trail"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _Strip ("Photographed blade: R fire, G discharge", 2D) = "black" {}
        _Tint ("Air", Color) = (0.75,0.78,0.82,1)
        _Air ("Air opacity", Range(0,1)) = 0.3
        _Intensity ("Glow", Float) = 0.6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BossLight.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Strip); SAMPLER(sampler_Strip);
            float _BossArc;          // 0 lửa, 1 điện
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Air, _Intensity;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; };
            Varyings Vert(float3 pos : POSITION, float4 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(pos));
                o.uv = uv;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                // uv: x tuổi, y ngang vệt (0 mép ngoài sắc, 1 mép trong tan vào không khí), z mét dọc vệt, w số riêng của vệt
                float age = saturate(i.uv.x), across = i.uv.y;
                // Hoa văn tính theo mét nên đứng yên trong không gian; nhiễu lớn bẻ cong nhiễu nhỏ nên thành lưỡi lửa cuộn chứ không thành sợi chải
                float2 curl = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(i.uv.z * 0.085 + i.uv.w, across * 0.30 + age * 0.16)).rg - 0.5;
                float2 at = float2(i.uv.z, across) + curl * float2(2.6, 0.62) * (0.35 + 0.9 * across + age * 0.6);
                float strand = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(at.x * 0.10, at.y * 0.60 + i.uv.w)).r;
                float fine = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(at.x * 0.27 + 0.31, at.y * 1.7 + i.uv.w * 3.0)).g;
                float torn = strand * 0.6 + fine * 0.55;
                // Mép trong bị ăn mòn dần theo tuổi rồi cắt gọn đúng một điểm ảnh, nên sắc ở mọi khoảng cách
                float left = 1.02 - across * (0.75 + 1.3 * age) - (1.0 - torn) * (0.72 + 1.25 * age) - age * 0.12;
                float blade = saturate(left / max(fwidth(left), 0.015)) * saturate(across / max(fwidth(across), 0.004));
                float young = saturate(1.0 - age), hot = young * young * young;
                float spine = exp(-across * lerp(34.0, 15.0, hot)) * young;
                float heat = saturate(spine * (0.42 + 0.75 * hot) + (0.05 + 0.16 * hot) * torn);
                // Sợi lửa, sợi điện lấy từ ảnh chụp: mép trên là lưỡi nóng, càng vào trong càng rách. Cũ đi thì trôi khỏi mép và tắt dần từ sợi mờ
                float2 film = float2(i.uv.z * lerp(0.22, 0.30, _BossArc) + i.uv.w * 3.7, pow(saturate(across), lerp(0.80, 0.70, _BossArc)) * (0.80 - 0.18 * age) + 0.012 + age * 0.10);
                film += curl * float2(0.10, 0.05) * (0.4 + age);
                float2 shot = SAMPLE_TEXTURE2D(_Strip, sampler_Strip, float2(film.x, 1.0 - film.y)).rg;
                float fibre = lerp(shot.r, shot.g, _BossArc);
                fibre = saturate((fibre - age * 0.55) / (1.0 - age * 0.55));
                float ash = smoothstep(0.15, 0.55, age) * smoothstep(1.0, 0.6, age);     // Sáng tắt trước, muội khói còn lại
                float alpha = saturate(blade * (_Air * (0.3 + 0.7 * torn) * young + 0.26 * ash * torn * torn));
                float3 col = _Tint.rgb * (_MainLightColor.rgb * 0.3 + unity_AmbientSky.rgb) * alpha * lerp(0.5, 0.22, ash) + Ramp(heat * (1.0 - 0.45 * ash)) * (_Intensity * blade)
                    + Ramp(saturate(fibre * (0.55 + 0.75 * young))) * (fibre * _Intensity * 1.5 * saturate(young * 3.0) * saturate((1.0 - across) * 8.0));
                return float4(col, alpha);
            }
            ENDHLSL
        }
    }
}
