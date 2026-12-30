// Hạt hiệu ứng của người chơi. Glow: sáng cộng dồn (tia lửa, chớp). Smoke: khói bụi nhận nắng từ ảnh sáng 3 hướng. Decal: vết nứt trên sàn
Shader "Soul/Player Fx"
{
    Properties
    {
        [MainTexture] _BaseMap("Ảnh", 2D) = "white" {}
        [NoScaleOffset] _Noise("Thớ lửa, chỉ dùng cho Fire", 2D) = "grey" {}
        [HDR] _Tint("Màu", Color) = (1, 1, 1, 1)
        [KeywordEnum(Glow, Smoke, Decal, Fire)] _Mode("Kiểu", Float) = 0
        _Erode("Rách dần thay vì mờ dần (0..1)", Range(0, 1)) = 0
        _Soft("Mờ dần khi chạm vật (m)", Float) = 0.25
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _MODE_GLOW _MODE_SMOKE _MODE_DECAL _MODE_FIRE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            #include "Heat.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Tint;
                float _Soft, _Erode;
            CBUFFER_END

            struct Input { float3 position : POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; float blend : TEXCOORD1; };
            struct Output { float4 position : SV_POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; float4 blendFogDepth : TEXCOORD1; };

            Output Vert(Input v)
            {
                Output o;
                VertexPositionInputs p = GetVertexPositionInputs(v.position);
                o.position = p.positionCS;
                o.color = v.color;
                o.uv = v.uv;
                o.blendFogDepth = float4(v.blend, ComputeFogFactor(p.positionCS.z), -p.positionVS.z, 0);
                return o;
            }

            float4 Frag(Output i) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
                float soft = 1;
            #if !_MODE_DECAL
                float behind = LinearEyeDepth(SampleSceneDepth(i.position.xy / _ScaledScreenParams.xy), _ZBufferParams);
                soft = saturate((behind - i.blendFogDepth.z) / max(_Soft, 0.001)) * saturate((i.blendFogDepth.z - 0.35) * 2);
            #endif
            #if _MODE_GLOW
                // Phần tối của ảnh mất trước nên nét sáng rách ra từng sợi
                float eaten = saturate((tex.r - (1 - i.color.a) * _Erode) / max(1 - (1 - i.color.a) * _Erode, 0.05));
                float3 glow = eaten * i.color.rgb * lerp(i.color.a, sqrt(i.color.a), _Erode) * _Tint.rgb * soft;
                glow *= 1 + _Erode * float3(2.5, 3.6, 7) * pow(eaten, 6);      // Chỉ mép dày nhất cháy trắng, thân giữ màu đậm
                return float4(MixFogColor(glow, 0, i.blendFogDepth.y), 0);
            #elif _MODE_FIRE
                // Ảnh lửa chụp nhanh, giữ nguyên màu thật. Màu hạt: đỏ là độ nóng còn lại, lam là số riêng, alpha là phần chưa cháy hết
                float2 roll = i.uv.xy * 2.6 + float2(i.color.b * 7.3, i.color.b * 3.1 - _Time.y * 0.5);
                float grain = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, roll).r * 0.6 + SAMPLE_TEXTURE2D(_Noise, sampler_Noise, roll * 2.1).g * 0.4;
                float3 fire = lerp(tex, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.zw), i.blendFogDepth.x).rgb;
                float glow = max(fire.r, max(fire.g, fire.b)), left = i.color.a * 1.3 - (1 - grain) * 0.95;
                float edge = saturate(left / max(fwidth(left) * 2, 0.12)), ripe = i.color.r * edge;
                return float4(Heat(fire, ripe) * _Tint.rgb, saturate(glow * _Tint.a) * edge * i.color.g) * soft;
            #else
                Light sun = GetMainLight();
                float3 lit;
                float alpha;
                #if _MODE_SMOKE
                    tex = lerp(tex, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.zw), i.blendFogDepth.x);
                    float3 l = TransformWorldToViewDir(sun.direction, true);
                    float shade = (l.x > 0 ? tex.r : 1.05 - tex.r) * abs(l.x) + tex.g * saturate(l.y) + (l.z > 0 ? tex.b : 0.35) * abs(l.z);
                    lit = sun.color * shade * 0.75 + SampleSH(float3(0, 1, 0)) * lerp(0.45, 1.1, tex.g);
                    alpha = tex.a * i.color.a * _Tint.a * soft;
                    lit *= i.color.rgb * _Tint.rgb;
                #else
                    lit = tex.rgb * _Tint.rgb * i.color.rgb * (sun.color * saturate(sun.direction.y) + SampleSH(float3(0, 1, 0)));
                    alpha = tex.a * i.color.a * _Tint.a;
                #endif
                return float4(MixFog(lit, i.blendFogDepth.y) * alpha, alpha);
            #endif
            }
            ENDHLSL
        }
    }
}
