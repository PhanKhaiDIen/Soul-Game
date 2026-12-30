// Mặt sân: vết nứt toé từ tâm va chạm, bên trong là vũ trụ. Cùng shader vẽ vòng báo trước chỗ boss giáng xuống
Shader "Soul/Cosmic Ground"
{
    Properties
    {
        [NoScaleOffset] _CosmicNoise ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _CosmicCells ("Broken glass", 2D) = "black" {}
        [NoScaleOffset] _Nebula ("Nebula", 2D) = "black" {}
        [NoScaleOffset] _Stars ("Stars", 2D) = "black" {}
        [NoScaleOffset] _Galaxy ("Galaxy", 2D) = "black" {}
        _Grow ("Cracks reach", Range(0,1)) = 1
        _Heat ("Cracks glow", Float) = 1
        _Scorch ("Burnt crater", Range(0,1)) = 1
        _Spiral ("Galaxy pattern", Float) = 0
        _Mark ("Warning 0-1", Range(0,1)) = 0
        _MarkSize ("Warning radius (share of the quad)", Float) = 0.2
        _Pulse ("Energy front", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-40" "RenderType"="Transparent" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Offset -2, -2
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CosmicNoise); SAMPLER(sampler_CosmicNoise);
            TEXTURE2D(_CosmicCells); SAMPLER(sampler_CosmicCells);
            TEXTURE2D(_Nebula); SAMPLER(sampler_Nebula);
            TEXTURE2D(_Stars); SAMPLER(sampler_Stars);
            TEXTURE2D(_Galaxy); SAMPLER(sampler_Galaxy);
            CBUFFER_START(UnityPerMaterial)
                float _Grow, _Heat, _Scorch, _Spiral, _Mark, _MarkSize, _Pulse;
            CBUFFER_END
            float _CosmicTime;
            float4 _CosmicFloor;        // Mép sân (x nhỏ, z nhỏ, x lớn, z lớn): ngoài mép thì không vẽ, kẻo vết nứt lơ lửng trên vực
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; float3 view : TEXCOORD1; float2 ground : TEXCOORD2; };
            Varyings Vert(float3 pos : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(pos);
                o.p = uv * 2.0 - 1.0;
                float3 world = TransformObjectToWorld(pos);
                o.view = GetWorldSpaceViewDir(world);
                o.ground = world.xz;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.p;
                float r = length(p), turn = atan2(p.y, p.x) * 0.159155, t = _CosmicTime;
                if (r > 1.0 || _CosmicFloor.z > _CosmicFloor.x && (any(i.ground < _CosmicFloor.xy) || any(i.ground > _CosmicFloor.zw))) discard;
                float3 view = normalize(i.view);
                float2 slant = view.xz / max(view.y, 0.2);
                float3 col = 0;
                float cover = 0;
                float4 n = SAMPLE_TEXTURE2D(_CosmicNoise, sampler_CosmicNoise, p * 0.9);
                if (_Grow > 0.001)
                {
                    // Ô kính vỡ trên toạ độ cực: gần tâm vụn nhỏ, ra xa mảnh to dần, như nền đá bị đấm thủng
                    float depth = log(r + 0.03);
                    float2 uv = float2(turn * 2.0, depth * 0.26) + (n.rg - 0.5) * 0.012;
                    float2 dx = ddx(p), dy = ddy(p);
                    float2 gx = float2((p.x * dx.y - p.y * dx.x) / max(r * r, 0.0009) * 0.318, dot(p, dx) / max(r * r, 0.0009) * 0.26);
                    float2 gy = float2((p.x * dy.y - p.y * dy.x) / max(r * r, 0.0009) * 0.318, dot(p, dy) / max(r * r, 0.0009) * 0.26);
                    float4 c = SAMPLE_TEXTURE2D_GRAD(_CosmicCells, sampler_CosmicCells, uv, gx, gy);
                    float front = _Grow * (0.70 + 0.55 * SAMPLE_TEXTURE2D_LOD(_CosmicNoise, sampler_CosmicNoise, float2(turn * 3.0, 0.4), 0).g);
                    float reach = smoothstep(front, front * 0.82, r);
                    float wide = lerp(0.30, 0.05, saturate(r / max(front, 0.01)));
                    float gap = smoothstep(wide, wide * 0.45, c.r) * reach;
                    float hair = smoothstep(0.10, 0.02, c.b) * smoothstep(front * 0.62, front * 0.2, r);
                    // Vũ trụ nằm sâu dưới khe nứt: trượt theo góc nhìn nên thấy có chiều sâu
                    float2 deep = p * 1.6 - slant * 0.16;
                    float3 space = SAMPLE_TEXTURE2D(_Nebula, sampler_Nebula, frac(deep * 0.32 + 0.5)).rgb;
                    space.b = min(space.b, space.r * 0.45 + space.g * 0.75);
                    float star = SAMPLE_TEXTURE2D(_Stars, sampler_Stars, deep * 0.9).r;
                    float lip = smoothstep(wide * 0.35, wide * 0.8, c.r) * gap;
                    float heat = _Heat * (0.75 + 0.45 * sin(t * 2.1 + n.r * 14.0));
                    float3 inside = space * space * 2.2 + float3(0.05, 0.055, 0.08) * heat + star * star * 1.4;
                    inside += (float3(1.25, 1.35, 1.75) * lip * 0.9 + float3(1.1, 0.40, 0.12) * gap * n.b * 0.8) * heat * lerp(1.0, 0.45, r);
                    col = inside * gap + float3(0.75, 0.8, 1.0) * hair * heat * 0.25;
                    // Đá quanh tâm cháy thành than, loang lổ theo hai cỡ vân, hơi nóng hắt đỏ hai bên mép khe
                    float soot = SAMPLE_TEXTURE2D(_CosmicNoise, sampler_CosmicNoise, p * 5.3 + 0.31).g;
                    float burn = _Scorch * smoothstep(front * 0.75, 0.0, r + (n.g - 0.5) * 0.18) * saturate(0.35 + 0.55 * n.r + 0.6 * (soot - 0.4));
                    col += float3(1.5, 0.34, 0.05) * exp(-c.r * 9.0) * burn * soot * _Heat * (1.0 - gap) * 0.55;
                    cover = saturate(max(gap, burn * 0.86));
                    // Sóng năng lượng chạy dọc vết nứt
                    float wave = exp(-pow((r - _Pulse) * 16.0, 2.0));
                    col += float3(1.35, 1.45, 1.9) * wave * (gap * 1.6 + n.b * 0.25) * step(0.0, _Pulse);
                }
                if (_Spiral > 0.001)
                {
                    float s, k; sincos(-t * 0.5, s, k);
                    float2 g = float2(p.x * k - p.y * s, p.x * s + p.y * k) / 1.7;
                    float3 disc = SAMPLE_TEXTURE2D(_Galaxy, sampler_Galaxy, g + 0.5).rgb;
                    // Nhuộm xám xanh, chỉ giữ chút vàng ở lõi, nếu để nguyên màu ảnh thì mặt sân trông như thịt
                    float glow = dot(disc, float3(0.35, 0.4, 0.25));
                    col += glow * glow * float3(0.62, 0.66, 0.85) * 0.35 * _Spiral * smoothstep(1.0, 0.5, r) * (0.35 + n.r);
                }
                if (_Mark > 0.001)
                {
                    // Vùng chết nung nóng dần: đá cháy sém, khe nứt đỏ lên thành vàng, mép cháy lởm chởm. Vành lửa ngoài khép vào đúng lúc va chạm
                    float4 grain = SAMPLE_TEXTURE2D(_CosmicNoise, sampler_CosmicNoise, p * 4.3 + 0.17), web = SAMPLE_TEXTURE2D(_CosmicCells, sampler_CosmicCells, p / _MarkSize * 0.42 + (n.rg - 0.5) * 0.05);
                    float m = r / _MarkSize + (n.r - 0.5) * 0.16 + (grain.g - 0.5) * 0.10, hot = _Mark * _Mark;
                    float inside = smoothstep(1.02, 0.94, m), edge = m - 1.0, shut = m - lerp(3.4, 1.0, _Mark);
                    float rim = exp(-edge * edge * 420.0) * (0.35 + 1.3 * grain.r) + exp(-abs(edge) * 9.0) * 0.16;
                    float close = exp(-shut * shut * 260.0) * grain.b * grain.b * 1.6 * _Mark;
                    float vein = (exp(-web.r * 34.0) + exp(-web.r * 8.0) * 0.12) * inside * (0.35 + 1.2 * grain.r);
                    float3 fire = lerp(float3(0.95, 0.13, 0.02), float3(4.2, 1.55, 0.34), hot);
                    float char1 = inside * (0.30 + 0.45 * _Mark) * (0.75 + 0.5 * grain.g);
                    col = col * (1.0 - char1) + fire * (rim * 1.1 + close + vein * (0.5 + 0.9 * hot) + inside * hot * 0.035);
                    cover = max(cover, saturate(char1));
                }
                return float4(col, cover);
            }
            ENDHLSL
        }
    }
}
