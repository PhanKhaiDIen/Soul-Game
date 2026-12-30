// Khói, bụi, đất văng và cầu lửa lấy từ mô phỏng chất lưu (rong-than/cong-cu/khoi-lua). Mỗi điểm ảnh nhớ nó sáng ra sao
// khi nắng rọi từ phải, trái, trên, dưới, nên ăn đúng hướng nắng và chớp lửa quanh nó thay vì mang sẵn bóng vẽ
Shader "Soul/Boss Smoke"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("8x8 frames", 2D) = "gray" {}
        _Tint ("Albedo", Color) = (0.5,0.45,0.4,1)
        [Toggle(_HEAT)] _Heat ("Fire: R heat, G light, B top-bottom", Float) = 0
        _Intensity ("Fire brightness", Float) = 1
        _SoftDistance ("Depth fade (m)", Float) = 0.6
        _Thick ("Opacity", Float) = 1
        _Rift ("Dark soot rifts in the fire", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            #pragma shader_feature_local _HEAT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "BossLight.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Heat, _Intensity, _SoftDistance, _Thick, _Rift;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; float blend : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
                float4 world : TEXCOORD1;       // w: hoà hai khung
                float4 flash : TEXCOORD2;       // w: khoảng cách tới máy quay
                float4 way : TEXCOORD3;         // w: sương
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS), way;
                o.positionCS = TransformWorldToHClip(world);
                o.uv = v.uv;
                o.color = v.color;
                o.world = float4(world, v.blend);
                o.flash.rgb = Flashes(world, way);
                o.flash.w = -TransformWorldToView(world).z;
                o.way = float4(way, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float4 d = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy), SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.zw), i.world.w);
                float alpha = saturate(d.a * _Thick) * i.color.a;
                if (alpha < 0.004) discard;
                // Trục phải và trục trên của tấm khói trong thế giới, suy từ uv nên hạt xoay hay lật vẫn đúng
                float3 px = ddx(i.world.xyz), py = ddy(i.world.xyz);
                float2 ux = ddx(i.uv.xy), uy = ddy(i.uv.xy);
                float turn = ux.x * uy.y - uy.x * ux.y;
                float3 right = normalize((px * uy.y - py * ux.y) * turn + 1e-9), up = normalize((py * ux.x - px * uy.x) * turn + 1e-9);
                float3 view = normalize(_WorldSpaceCameraPos - i.world.xyz);
                #if defined(_HEAT)
                    float2 lean = float2(0.0, d.b * 2.0 - 1.0);
                    float body = d.g;
                #else
                    float2 lean = d.rg * 2.0 - 1.0;
                    float body = d.b;
                #endif
                float3 sun = _MainLightPosition.xyz;
                float back = saturate(-dot(sun, view));
                float side = lean.x * dot(sun, right) + lean.y * dot(sun, up);
                float lit = max(0.0, body * (0.72 + 0.2 * dot(sun, view)) + 1.35 * side);
                lit += back * back * (1.0 - alpha) * 0.7;       // Ngược nắng thì mép mỏng sáng viền
                float glow = max(0.0, body + 0.8 * (lean.x * dot(i.way.xyz, right) + lean.y * dot(i.way.xyz, up)));
                float3 sky = lerp(unity_AmbientGround.rgb, unity_AmbientSky.rgb, saturate(0.5 + 0.5 * lean.y + 0.25 * (body - 0.5)));
                float3 col = _Tint.rgb * i.color.rgb * (_MainLightColor.rgb * lit * 0.55 + sky * (0.25 + 0.95 * body) + i.flash.rgb * glow);
                col = MixFog(col, i.way.w) * alpha;
                #if defined(_HEAT)
                    // Muội cuộn thành khe tối trong cầu lửa, lõi nóng chỉ lộ qua kẽ. Mượn sợi khói của một khung cuối trong cùng tấm phim 8x8
                    float rift = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, (float2(4.5, 2.5) + (frac(i.uv.xy * 8.0) - 0.5) * 0.7) / 8.0, ux * 0.7, uy * 0.7).a;
                    float heat = pow(d.r, 1.5) * lerp(1.0, 0.16 + 1.2 * smoothstep(0.25, 0.95, rift), _Rift);
                    col += Ramp(heat * i.color.r) * (_Intensity * d.a * i.color.a);
                #endif
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float deep = IsPerspectiveProjection() ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
                float soft = saturate((deep - i.flash.w) / _SoftDistance) * smoothstep(1.2, 7.0, i.flash.w);        // Khói sát máy quay thì mỏng đi, không che mất nhân vật
                return float4(col, alpha) * soft;
            }
            ENDHLSL
        }
    }
}
