// Vệt chém: không khí bị xé (bẻ cong hình phía sau), vân thép kéo theo đường kiếm rồi rách dần, mép ngoài sáng gắt
// uv: x = tuổi 0..1, y = từ chuôi tới mũi, z = quãng đường mũi kiếm đã đi (m)
Shader "Soul/Sword Trail"
{
    Properties
    {
        [NoScaleOffset] _Streak("Vân vệt chém", 2D) = "grey" {}
        [HDR] _Hot("Màu sát lưỡi kiếm", Color) = (5, 4.4, 3.6, 1)
        [HDR] _Cool("Màu phần đuôi", Color) = (0.55, 0.62, 0.75, 1)
        [HDR] _Ember("Màu vụn lửa", Color) = (6, 2.2, 0.6, 1)
        _Warp("Độ bẻ cong", Float) = 0.022
        _Power("Lực của đòn", Float) = 1
        [HideInInspector] _Head("Quãng đường lưỡi kiếm đã đi", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_Streak); SAMPLER(sampler_Streak);
            CBUFFER_START(UnityPerMaterial)
                float4 _Hot, _Cool, _Ember;
                float _Warp, _Power, _Head;
            CBUFFER_END

            struct Input { float3 position : POSITION; float3 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float3 uv : TEXCOORD0; };

            Output Vert(Input v)
            {
                Output o;
                o.position = TransformObjectToHClip(v.position);
                o.uv = v.uv;
                return o;
            }

            float4 Frag(Output i) : SV_Target
            {
                float age = saturate(i.uv.x), side = saturate(i.uv.y), way = i.uv.z, fade = 1 - age;
                float3 wide = SAMPLE_TEXTURE2D(_Streak, sampler_Streak, float2(way * 0.16, side * 0.9)).rgb;
                float3 fine = SAMPLE_TEXTURE2D(_Streak, sampler_Streak, float2(way * 0.31 + 0.37, side * 2.6 + 0.2)).rgb;

                // Rách dần từ chuôi ra mũi, mảng thưa mất trước
                float grain = wide.r * 0.6 + fine.r * 0.4;
                float keep = smoothstep(age * 1.1 - 0.12, age * 1.1 + 0.2, grain * 0.75 + side * 0.32);
                float reach = smoothstep(age * 0.7, 0.75 + age * 0.25, side);     // Càng cũ càng thon về phía mũi, thành hình lưỡi liềm
                float lead = exp2(-(_Head - way) * 4.5) * fade;      // Chỉ nóng sáng một dải mỏng ngay sau lưỡi kiếm
                float rim = exp2(-(1 - side) * 34) * (0.55 + fine.r);

                float gaps = smoothstep(0.38, 0.72, wide.r);      // Từng luồng thưa, chừa chỗ nhìn xuyên qua thay vì một dải đặc
                float3 light = _Cool.rgb * keep * reach * fade * fade * gaps * (0.03 + fine.r * fine.r * fine.r * 0.55);
                light += lerp(_Cool.rgb, _Hot.rgb, fade * fade) * rim * fade * fade * keep * 0.4;
                light += _Hot.rgb * lead * reach * reach * (0.08 + 0.5 * fine.r * fine.r) * _Power;
                light += _Ember.rgb * fine.b * reach * fade * keep * 0.45;

                float mask = smoothstep(age * 0.7, age * 0.7 + 0.3, side) * smoothstep(0, 0.35, fade) * smoothstep(1, 0.96, side);
                float2 along = float2(ddx(way), ddy(way));
                along /= max(length(along), 1e-6);
                float2 at = i.position.xy / _ScaledScreenParams.xy;
                float3 bent = SampleSceneColor(at + along * (wide.g - 0.35) * _Warp * mask * _Power);
                float cover = mask * 0.75;
                return float4(bent * cover + light, cover);
            }
            ENDHLSL
        }
    }
}
