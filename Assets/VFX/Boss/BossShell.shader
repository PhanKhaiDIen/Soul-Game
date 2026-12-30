// Lớp da cũ hoá vỏ: chết xám dần, nứt từ sống lưng lan ra, sáng trong khe, rồi vỡ rời từng mảnh bay theo quỹ đạo tính sẵn
Shader "Soul/Boss Shell"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Skin", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _BumpMap ("Scales", 2D) = "bump" {}
        [NoScaleOffset] _OcclusionMap ("Shade", 2D) = "white" {}
        [NoScaleOffset] _CrackMap ("R distance to a break, G splinters, B when it breaks, A plate", 2D) = "white" {}
        [NoScaleOffset] _InnerMap ("Broken inside of the shell", 2D) = "gray" {}
        [NoScaleOffset] _MembraneMap ("Living membrane", 2D) = "blue" {}
        _Stone ("Turned to shell", Range(0,1)) = 0
        _Grow ("Cracks spread", Range(0,2)) = 0
        _Heat ("Light inside", Float) = 0
        _Lift ("Plates pushed out", Float) = 0
        _Burst ("Seconds since it burst, below 0 is whole", Float) = -1
        _Floor ("Floor height", Float) = 0
        _Fade ("Shrink away", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "BossLight.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);
        TEXTURE2D(_CrackMap); SAMPLER(sampler_CrackMap);
        TEXTURE2D(_InnerMap); SAMPLER(sampler_InnerMap);
        TEXTURE2D(_MembraneMap); SAMPLER(sampler_MembraneMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _Core;           // tâm quả trứng trong thế giới
            float _Stone, _Grow, _Heat, _Lift, _Burst, _Floor, _Fade;
        CBUFFER_END
        struct Attributes
        {
            float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0;
            float4 plate : TEXCOORD1;       // x số mảnh, y 1 là vách vỡ, z lúc nứt tới, w ngẫu nhiên
            float4 center : TEXCOORD2;      // tâm mảnh lúc nổ (thế giới), w cỡ mảnh
        };
        float3 Hash3(float n) { return frac(sin(float3(n, n + 1.7, n + 4.3) * float3(127.1, 311.7, 74.7)) * 43758.5453); }
        float3 Spin(float3 p, float3 axis, float angle) { float s, c; sincos(angle, s, c); return p * c + cross(axis, p) * s + axis * dot(axis, p) * (1.0 - c); }
        // Đưa đỉnh từ thân ra chỗ của nó trong thế giới: còn nguyên thì phồng nhẹ theo mảnh, nổ rồi thì bay, xoay, rơi và nằm lại
        void Place(Attributes v, out float3 world, out float3 normal, out float3 tangent)
        {
            world = TransformObjectToWorld(v.positionOS.xyz);
            normal = TransformObjectToWorldNormal(v.normalOS);
            tangent = TransformObjectToWorldDir(v.tangentOS.xyz);
            float opened = saturate((_Grow - v.plate.z * 0.45) * 2.0 - 0.15);
            if (_Burst < 0.0)
            {
                // Mỗi mảnh bị đẩy ra xa tâm một ít khác nhau nên khe hở thật sự há ra
                world += normalize(world - _Core.xyz + 0.001) * (_Lift * saturate((opened - 0.5) * 2.0) * (0.35 + v.plate.w));
                return;
            }
            float3 h = Hash3(v.plate.x * 1.37 + 3.1), k = Hash3(v.plate.x * 2.11 + 9.7), away = normalize(v.center.xyz - _Core.xyz + (h - 0.5) * 1.2);
            float light = saturate(1.35 - v.center.w * 0.55);
            float3 speed = away * lerp(5.0, 17.0, h.x * h.x) * (0.55 + 0.45 * light) + float3(0.0, lerp(2.5, 10.5, k.x), 0.0);
            speed.y = max(speed.y, 1.0);
            const float G = 17.0;
            float drop = v.center.y - _Floor - 0.06, land = (speed.y + sqrt(speed.y * speed.y + 2.0 * G * max(drop, 0.0))) / G;
            float t = min(_Burst, land), after = max(_Burst - land, 0.0), slide = (1.0 - exp(-after * 5.0)) * 0.16;
            float3 at = v.center.xyz + float3(speed.x, 0.0, speed.z) * (t * (1.0 - 0.10 * t) + slide) + float3(0.0, speed.y * t - 0.5 * G * t * t, 0.0);
            // Nảy một nhịp thấp rồi nằm
            float hop = 0.24 * land;
            at.y += after < hop ? speed.y * 0.24 * after * (1.0 - after / hop) : 0.0;
            float3 axis = normalize(k - 0.5 + 0.01);
            float turn = (t + min(after, hop) * 0.6) * lerp(3.0, 15.0, h.z) * (h.y > 0.5 ? 1.0 : -1.0);
            float size = 1.0 - smoothstep(0.0, 1.0, _Fade * 1.6 - v.plate.w * 0.6);
            world = at + Spin(world - v.center.xyz, axis, turn) * size;
            world.y = max(world.y, _Floor + 0.015 + 0.03 * v.plate.w);
            normal = Spin(normal, axis, turn);
            tangent = Spin(tangent, axis, turn);
        }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; float4 tangent : TEXCOORD3; float4 plate : TEXCOORD4; float fog : TEXCOORD5; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 t;
                Place(v, o.world, o.normal, t);
                o.tangent = float4(t, v.tangentOS.w);
                o.positionCS = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                o.plate = v.plate;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            // Nghiêng pháp tuyến theo một độ cao vẽ trên màn hình, để mép vết nứt có gờ bắt sáng
            float3 Bevel(float3 n, float3 world, float height)
            {
                float3 dx = ddx(world), dy = ddy(world), a = cross(dy, n), b = cross(n, dx);
                float det = dot(dx, a);
                // Mép UV và mép mảnh làm độ cao nhảy vọt giữa hai điểm ảnh: chặn lại, không thì ra đốm đen
                float limit = 0.9 * max(length(dx), length(dy));
                float3 slope = sign(det) * (clamp(ddx(height), -limit, limit) * a + clamp(ddy(height), -limit, limit) * b), bent = abs(det) * n - slope;
                return dot(bent, bent) > 1e-16 ? normalize(bent) : n;
            }
            float4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(i.world), n = normalize(i.normal);
                // Đảo UV của thân rất vụn, hạ mức mip kẻo vết nứt của đảo bên cạnh lem sang
                float4 crack = SAMPLE_TEXTURE2D_BIAS(_CrackMap, sampler_CrackMap, i.uv, -1.5);
                float whole = _Burst < 0.0 ? 1.0 : 0.0, beat = _Time.y;
                float late = crack.b * 0.45, came = saturate((_Grow - late) * 6.5), fine = saturate((_Grow - late - 0.08) * 2.2);
                float gap = crack.r * crack.r;                                  // 0 ở ngay vết vỡ
                // Khe mảnh như sợi chỉ lúc mới nứt, chỗ há rộng chỗ khít tuỳ mảnh, chỉ toác ra ở hai nhịp cuối
                float width = lerp(0.03, 0.17, came) * (0.35 + 0.85 * crack.a) + 0.16 * saturate((_Grow - 0.95) * 1.6) * (0.25 + crack.a), main1 = 1.0 - smoothstep(width * 0.35, width + 0.002, gap);
                main1 *= step(0.001, came);
                // Vách mảnh nằm sát mặt ngoài: chưa há ra thì bỏ, không thì lấm tấm đen dọc mép
                if (whole > 0.5 && i.plate.y > 0.5) clip(saturate((_Grow - i.plate.z * 0.45) * 2.0 - 0.15) - 0.56);
                float splinter = smoothstep(lerp(1.02, 0.34, fine), lerp(1.04, 0.62, fine), crack.g);
                float3 albedo, glow = 0.0;
                float smooth1 = 0.22, shade = 1.0, inner = saturate(i.plate.y);
                float3 flesh = SAMPLE_TEXTURE2D(_MembraneMap, sampler_MembraneMap, i.uv * 7.0).rgb;
                if (front && inner < 0.5)
                {
                    float3 skin = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                    float3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), 1.0);
                    float3 t = normalize(i.tangent.xyz), b = cross(n, t) * i.tangent.w;
                    n = normalize(t * bump.x + b * bump.y + n * bump.z);
                    shade = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, i.uv).g;
                    // Da chết: mất màu, khô, phủ một lớp vôi xám lấm tấm, đậm nhạt theo từng mảng
                    float3 lime = SAMPLE_TEXTURE2D(_InnerMap, sampler_InnerMap, i.uv * 9.0).rgb;
                    float grey = dot(skin, float3(0.35, 0.5, 0.15));
                    float3 dead = (grey * 1.35 + 0.15) * lerp(float3(0.95, 0.97, 1.0), lime * 2.1, 0.6) * (0.78 + 0.45 * crack.a);
                    float turned = smoothstep(crack.b * 0.75, crack.b * 0.75 + 0.25, _Stone * 1.05);
                    albedo = lerp(skin, dead, turned);
                    n = Bevel(n, i.world, (smoothstep(0.0, width * 2.2 + 0.05, gap) * came - splinter * 0.35) * 0.035);
                    // Mép vỡ sứt ra lớp vôi nhạt hơn, lòng khe tối đen rồi mới tới ánh sáng
                    albedo = lerp(albedo, lime * 0.85, came * smoothstep(width * 1.9 + 0.05, width, gap) * 0.8);
                    albedo *= 1.0 - 0.92 * max(main1, splinter * 0.85);
                    float core = main1 * smoothstep(width * 0.55, width * 0.02, gap), leak = came * exp(-gap * 7.0) * 0.05 + fine * splinter * 0.42;
                    glow = (flesh * flesh * 1.5 + 0.28) * core * core * 1.6 + leak * (0.35 + flesh);
                }
                else
                {
                    // Mặt trong và vách mảnh vỏ: xương vôi nhiều lớp, dính màng ướt
                    if (!front) n = -n;
                    float3 bone = SAMPLE_TEXTURE2D(_InnerMap, sampler_InnerMap, i.uv * 6.0).rgb;
                    albedo = bone * lerp(0.62, 0.95, inner);
                    float wet = smoothstep(0.35, 0.75, flesh.b) * (1.0 - inner);
                    albedo = lerp(albedo, flesh * 0.35, wet * 0.5);
                    smooth1 = lerp(0.25, 0.75, wet);
                    glow = whole * (flesh * 1.1 + 0.1) + (1.0 - whole) * (inner * 0.8 * flesh + 0.12 * wet);
                }
                float pulse = _Heat;
                if (_Burst >= 0.0) pulse *= exp(-_Burst * 2.3);

                InputData look = (InputData)0;
                look.positionWS = i.world;
                look.positionCS = i.positionCS;
                look.normalWS = n;
                look.viewDirectionWS = view;
                look.shadowCoord = TransformWorldToShadowCoord(i.world);
                look.bakedGI = SampleSH(n);
                look.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                look.shadowMask = 1;
                SurfaceData face = (SurfaceData)0;
                face.albedo = albedo;
                face.smoothness = smooth1;
                face.occlusion = shade;
                face.alpha = 1;
                float3 col = UniversalFragmentPBR(look, face).rgb;
                float3 way, near = Flashes(i.world, way);
                col += albedo * near * saturate(dot(n, way) * 0.6 + 0.4);
                col += Ramp(saturate(dot(glow, 0.333) * 0.62 * min(pulse, 1.6))) * saturate(dot(glow, 0.6)) * pulse;
                return float4(MixFog(col, i.fog), 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 w, n, t;
                Place(v, w, n, t);
                float4 p = TransformWorldToHClip(ApplyShadowBias(w, n, _LightDirection));
                #if UNITY_REVERSED_Z
                    p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return p;
            }
            float4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 normal : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; float3 w, t; Place(v, w, o.normal, t); o.positionCS = TransformWorldToHClip(w); return o; }
            float4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target { return float4(normalize(front ? i.normal : -i.normal), 0.0); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(Attributes v) : SV_POSITION { float3 w, n, t; Place(v, w, n, t); return TransformWorldToHClip(w); }
            float4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
