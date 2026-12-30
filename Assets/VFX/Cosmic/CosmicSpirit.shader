// Rồng linh hồn: thân là một khoảng trời sao, đường viền là năng lượng, phần dưới tan vào vũ trụ
Shader "Soul/Cosmic Spirit"
{
    Properties
    {
        [NoScaleOffset] _CosmicNoise ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _CosmicCells ("Star map", 2D) = "black" {}
        [NoScaleOffset] _Stars ("Stars", 2D) = "black" {}
        [NoScaleOffset] _Nebula ("Nebula", 2D) = "black" {}
        [NoScaleOffset] _Skin ("Dragon skin, alpha cuts the torn edges", 2D) = "gray" {}
        [NoScaleOffset] _SkinGlow ("Dragon runes", 2D) = "black" {}
        [NoScaleOffset] [Normal] _SkinBump ("Dragon scales", 2D) = "bump" {}
        _Reveal ("Reveal", Range(0,1)) = 1
        _Power ("Power", Float) = 1
        _Melt ("Dissolve below (rest height)", Float) = 0.42
        _White ("White dragon", Range(0,1)) = 0
        [Toggle] _DepthOnly ("Depth pass", Float) = 0
        _ColorMask ("Color mask", Float) = 15
        _Write ("Write depth", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite [_Write]
            ColorMask [_ColorMask]
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CosmicNoise); SAMPLER(sampler_CosmicNoise);
            TEXTURE2D(_CosmicCells); SAMPLER(sampler_CosmicCells);
            TEXTURE2D(_Stars); SAMPLER(sampler_Stars);
            TEXTURE2D(_Nebula); SAMPLER(sampler_Nebula);
            TEXTURE2D(_Skin); SAMPLER(sampler_Skin);
            TEXTURE2D(_SkinGlow); SAMPLER(sampler_SkinGlow);
            TEXTURE2D(_SkinBump); SAMPLER(sampler_SkinBump);
            CBUFFER_START(UnityPerMaterial)
                float _Reveal, _Power, _Melt, _White, _DepthOnly, _ColorMask, _Write;
            CBUFFER_END
            float _CosmicTime;
            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float3 rest : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 rest : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 view : TEXCOORD2; float2 uv : TEXCOORD3; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(world);
                o.rest = v.rest;
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.view = GetWorldSpaceViewDir(world);
                return o;
            }
            float4 Noise(float2 uv) { return SAMPLE_TEXTURE2D(_CosmicNoise, sampler_CosmicNoise, uv); }
            float4 Frag(Varyings i) : SV_Target
            {
                float t = _CosmicTime;
                float4 skin = SAMPLE_TEXTURE2D(_Skin, sampler_Skin, i.uv);
                clip(skin.a - 0.45);
                float2 p = i.rest.xy + i.rest.z * float2(0.37, 0.21);
                float4 n = Noise(p * 1.7 + float2(0.0, -t * 0.03));
                float whole = _Reveal * 1.35 - n.g * 0.35 - 0.35 + 0.35 * _Reveal;
                float keep = smoothstep(_Melt - 0.10, _Melt + 0.16, i.rest.y + (n.r - 0.5) * 0.34) * smoothstep(0.0, 0.25, whole);
                // Rồng trắng đặc hẳn, chỉ bụng dưới chìm vào mây, tay và cánh không bị thủng
                float solid = smoothstep(_Melt - 0.06, _Melt + 0.10, i.rest.y + (n.r - 0.5) * 0.12 + smoothstep(0.17, 0.27, abs(i.rest.x)) * smoothstep(0.16, 0.30, i.rest.y)) * smoothstep(0.0, 0.25, whole);
                keep = lerp(keep, solid, _White);
                clip(keep - 0.02);
                if (_DepthOnly > 0.5) { clip(keep - 0.35); return 0; }
                float3 N = normalize(i.normalWS), V = normalize(i.view);
                float facing = saturate(dot(N, V)), rim = pow(1.0 - facing, 2.4);
                float2 screen = i.positionCS.xy / _ScreenParams.y;
                float3 space = SAMPLE_TEXTURE2D(_Nebula, sampler_Nebula, frac(screen * 0.55 + float2(t * 0.004, 0.1))).rgb;
                float3 star = SAMPLE_TEXTURE2D(_Stars, sampler_Stars, p * 2.1 + t * 0.004).rgb;
                float4 cell = SAMPLE_TEXTURE2D(_CosmicCells, sampler_CosmicCells, p * 0.95);
                float flow = Noise(p * float2(2.3, 1.2) + float2(0.0, t * 0.11)).b, wisp = Noise(p * 4.5 - t * 0.05).a;

                // Da rồng thật làm khối: vảy, xương cánh, xương sườn vẫn đọc ra được dù cả thân là trời đêm
                float form = dot(skin.rgb, float3(0.35, 0.40, 0.25)), top = pow(saturate(N.y * 0.5 + 0.5), 1.5);
                float3 col = float3(0.007, 0.009, 0.015) + space * space * 0.22;
                col += float3(0.44, 0.53, 0.84) * form * (0.10 + 0.55 * top) * (0.55 + 0.6 * wisp);
                // Đầu và sừng sáng hơn thân để nhận ra ngay là rồng
                float head = smoothstep(0.80, 0.90, i.rest.y) * smoothstep(0.22, 0.10, abs(i.rest.x));
                col += (float3(0.47, 0.56, 0.88) * form * (0.7 + top) + float3(0.14, 0.17, 0.28) * (0.25 + 0.75 * rim)) * head * 1.4;
                col += (star.r * star.r * 1.3 + star.g * star.g * float3(0.8, 1.0, 1.6) * 1.8) * (1.0 - rim);
                // Cổ văn trên giáp rực vàng, chòm sao nối nhau trên màng cánh
                float rune = max(0.0, dot(SAMPLE_TEXTURE2D(_SkinGlow, sampler_SkinGlow, i.uv).rgb, 0.45));
                col += lerp(float3(1.9, 1.05, 0.30), float3(0.95, 1.15, 1.7), smoothstep(0.10, 0.45, abs(i.rest.x))) * rune * (1.1 + 0.6 * sin(t * 1.7 + i.rest.y * 9.0));
                col += float3(1.5, 0.95, 0.34) * smoothstep(0.045, 0.0, cell.r) * step(0.70, cell.g) * 0.5;
                col += float3(0.16, 0.20, 0.34) * pow(flow, 6.0) * 0.25;
                col += float3(0.42, 0.51, 0.84) * rim * (0.65 + 0.7 * flow) + float3(0.95, 1.05, 1.6) * pow(rim, 3.0) * 0.4;
                // Rồng trắng của chiêu gọi sét: da trắng thật, vảy nổi theo bản đồ gờ, viền xanh hắt từ mắt bão sau lưng
                UNITY_BRANCH
                if (_White > 0.001)
                {
                    float3 px = ddx(-i.view), py = ddy(-i.view);
                    float2 ux = ddx(i.uv), uy = ddy(i.uv);
                    float3 across = cross(py, N) , down = cross(N, px), T = across * ux.x + down * uy.x, B = across * ux.y + down * uy.y;
                    float size = rsqrt(max(max(dot(T, T), dot(B, B)), 1e-20));
                    float3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_SkinBump, sampler_SkinBump, i.uv), 0.75);
                    float3 S = normalize(T * (size * bump.x) + B * (size * bump.y) + N * bump.z);
                    float3 right = normalize(cross(float3(0, 1, 0), V)), key = normalize(V * 0.45 + float3(0, 0.85, 0) - right * 0.5);
                    float lit = saturate(dot(S, key) * 0.95 + 0.06), edge = pow(1.0 - saturate(dot(S, V)), 3.0), shine = pow(saturate(dot(S, normalize(key + V))), 28.0);
                    float3 hide = lerp(float3(0.10, 0.12, 0.17), float3(0.96, 0.98, 1.02), smoothstep(0.02, 0.26, form));
                    float3 pale = hide * (float3(0.030, 0.042, 0.080) + float3(0.95, 1.00, 1.12) * lit * lit * lit * 1.55 + float3(0.07, 0.10, 0.18) * saturate(dot(S, V))) + float3(0.75, 0.90, 1.20) * shine * 0.55
                        + float3(0.42, 0.68, 1.30) * edge * 1.25 + float3(0.55, 1.00, 2.10) * rune * 1.3;
                    col = lerp(col, pale, _White);
                }
                // Mép đang tan ra cháy sáng
                float ember = smoothstep(0.65, 0.05, keep);
                col += float3(0.50, 0.55, 0.80) * ember * (0.2 + 0.6 * wisp) * (1.0 - 0.7 * _White);
                return float4(col * _Power * keep, saturate(keep * 1.04));
            }
            ENDHLSL
        }
    }
}
