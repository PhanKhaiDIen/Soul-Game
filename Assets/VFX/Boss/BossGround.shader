// Nền đá vỡ, rãnh vuốt: vẽ lại chính mặt sàn nhưng theo cao độ mới, nên khe nứt sâu thật khi nhìn nghiêng và ăn bóng, ăn đèn như sàn
Shader "Soul/Boss Ground"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("RG normal, B height, A coverage", 2D) = "bump" {}
        [NoScaleOffset] _FloorMap ("Floor", 2D) = "gray" {}
        [NoScaleOffset][Normal] _FloorBump ("Floor normal", 2D) = "bump" {}
        _Deep ("Depth (share of half the size)", Float) = 1
        _Ember ("Embers in the cracks", Float) = 0
        _Scorch ("Soot", Range(0,1)) = 0
        _Show ("Show", Range(0,1)) = 1
        _Grow ("Grown from the middle", Range(0,1.2)) = 1.2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-60" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BossLight.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_FloorMap); SAMPLER(sampler_FloorMap);
            TEXTURE2D(_FloorBump); SAMPLER(sampler_FloorBump);
            float4 _FloorPlace;     // xy tỉ lệ, zw lệch: từ toạ độ xz sang uv của sàn
            float4 _FloorEdge;      // Mép sàn, ra ngoài thì không vẽ
            CBUFFER_START(UnityPerMaterial)
                float _Deep, _Ember, _Scorch, _Show, _Grow;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings Vert(float3 pos : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(pos);
                o.positionCS = TransformWorldToHClip(o.world);
                o.uv = uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float3 right = TransformObjectToWorldDir(float3(1, 0, 0), false), ahead = TransformObjectToWorldDir(float3(0, 1, 0), false);
                float2 size = float2(length(right), length(ahead));
                right /= size.x;
                ahead /= size.y;
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                // Dò tia xuống theo cao độ: khe nứt có thành, có đáy
                float2 slide = float2(dot(view, right), dot(view, ahead)) / max(view.y, 0.34) * 0.5 * _Deep;
                float2 dx = ddx(i.uv), dy = ddy(i.uv), uv = i.uv;
                float top = 0.10, floorY = -0.42, high = top, was = top, h = 0.0, last = 0.0;
                const int Steps = 14;
                for (int k = 0; k <= Steps; k++)
                {
                    was = high;
                    last = h;
                    high = lerp(top, floorY, k / (float)Steps);
                    h = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, i.uv + slide * high, dx, dy).b - 0.5;
                    if (h >= high) break;
                }
                float span = (was - last) + (h - high);
                high = lerp(high, was, saturate((h - high) / max(span, 0.0001)));
                uv = i.uv + slide * high;
                float4 d = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv, dx, dy);
                h = d.b - 0.5;
                float r = length(uv * 2.0 - 1.0), shown = smoothstep(_Grow, _Grow - 0.18, r) * _Show * d.a;
                float3 spot = i.world + (right * (uv.x - i.uv.x) * size.x + ahead * (uv.y - i.uv.y) * size.y);
                clip(shown - 0.004);
                clip(float4(i.world.xz - _FloorEdge.xy, _FloorEdge.zw - i.world.xz));

                float2 tile = spot.xz * _FloorPlace.xy + _FloorPlace.zw;
                float3 albedo = SAMPLE_TEXTURE2D(_FloorMap, sampler_FloorMap, tile).rgb;
                float3 grain = UnpackNormal(SAMPLE_TEXTURE2D(_FloorBump, sampler_FloorBump, tile));
                float2 bend = d.rg * 2.0 - 1.0;
                float3 normal = normalize(right * bend.x + ahead * bend.y + float3(0, 1, 0) * sqrt(saturate(1.0 - dot(bend, bend))) + float3(-grain.x, 0, -grain.y) * 0.7);
                float pit = saturate(-h * 3.4), fresh = saturate(length(bend) * 1.6);
                // Mặt đá mới vỡ nhạt và khô hơn mặt sàn cũ, càng sâu càng tối
                albedo = lerp(albedo, dot(albedo, 0.333) * float3(1.14, 1.09, 1.02) + 0.015, fresh * 0.6);
                albedo *= 1.0 - 0.72 * _Scorch * smoothstep(0.75, 0.05, r);

                InputData look = (InputData)0;
                look.positionWS = i.world;
                look.positionCS = i.positionCS;
                look.normalWS = normal;
                look.viewDirectionWS = view;
                look.shadowCoord = TransformWorldToShadowCoord(i.world);
                look.bakedGI = SampleSH(normal);
                look.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                look.shadowMask = 1;
                SurfaceData face = (SurfaceData)0;
                face.albedo = albedo * lerp(1.0, 0.16, pit);
                face.smoothness = 0.2;
                face.occlusion = lerp(1.0, 0.12, pit);
                face.alpha = 1;
                float3 col = UniversalFragmentPBR(look, face).rgb;
                // Than hồng chỉ còn trong lòng khe, chỗ sâu nhất nguội sau cùng
                float mottle = SAMPLE_TEXTURE2D(_FloorMap, sampler_FloorMap, tile * 1.7 + _Time.y * 0.004).g;
                float hot = saturate(_Ember * 0.95 - 0.45 * r - (1.0 - pit) * 1.15 + (mottle - 0.45) * 0.7);
                // Đáy hố rộng thì đá chảy đã đóng vỏ đen, chỉ gân nứt trên vỏ còn sáng; không có nó cả đáy là một mảng vàng phẳng
                float skin = SAMPLE_TEXTURE2D(_FloorMap, sampler_FloorMap, tile * 6.3 + mottle * 0.35).g;
                float vein = saturate(1.0 - abs(skin - 0.36) * 11.0);
                hot *= lerp(1.0, 0.10 + 0.9 * vein * vein, smoothstep(0.55, 0.95, saturate(-h * 2.6)));
                col += Ramp(hot * 0.74) * hot;
                col = MixFog(col, i.fog);
                return float4(col, shown);
            }
            ENDHLSL
        }
    }
}
