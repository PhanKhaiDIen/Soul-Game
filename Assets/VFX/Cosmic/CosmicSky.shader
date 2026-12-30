// Bầu trời của tuyệt kỹ: bão xoáy, vết rách không gian và vũ trụ nhiều lớp phía sau
Shader "Soul/Cosmic Sky"
{
    Properties
    {
        [NoScaleOffset] _CosmicNoise ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _CosmicCells ("Broken glass", 2D) = "black" {}
        [NoScaleOffset] _Nebula ("Nebula", 2D) = "black" {}
        [NoScaleOffset] _Galaxy ("Galaxy", 2D) = "black" {}
        [NoScaleOffset] _Planet ("Dying planet", 2D) = "black" {}
        [NoScaleOffset] _Tempest ("Thunderstorm", 2D) = "black" {}
        [NoScaleOffset] _TempestLit ("Thunderstorm lit from inside", 2D) = "black" {}
        _CalmTop ("Calm sky", Color) = (0.03,0.045,0.08,1)
        _CalmHorizon ("Calm horizon", Color) = (0.1,0.14,0.22,1)
        _Storm ("Storm", Range(0,1)) = 1
        _Eye ("Hollow in the clouds", Range(0,1)) = 0
        _Cosmos ("Universe brightness", Float) = 1
        _Shafts ("Light shafts", Float) = 0
        _Detail ("Quality 0-2", Float) = 2
        _Call ("Thunderstorm", Range(0,1)) = 0
        _Called ("Thunderstorm seconds", Float) = 0
        _Bare ("Clouds burnt off the whole sky", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CosmicSky.hlsl"
            TEXTURE2D(_Nebula); SAMPLER(sampler_Nebula);
            TEXTURE2D(_Galaxy); SAMPLER(sampler_Galaxy);
            TEXTURE2D(_Planet); SAMPLER(sampler_Planet);
            TEXTURE2D(_Tempest); SAMPLER(sampler_Tempest);
            TEXTURE2D(_TempestLit);
            float4 _CalmTop, _CalmHorizon, _Parallax;
            float4 _Flash0, _Flash1, _Flash2;       // xy chỗ chớp, z bề rộng, w độ sáng
            float _Storm, _Eye, _Cosmos, _Shafts, _Detail, _Bare, _Call, _Called;

            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings Vert(float4 v : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.xyz);
                o.dir = v.xyz;
                return o;
            }

            float2 Turn(float2 p, float a) { float s, c; sincos(a, s, c); return float2(p.x * c - p.y * s, p.x * s + p.y * c); }
            float4 Noise(float2 uv) { return SAMPLE_TEXTURE2D(_CosmicNoise, sampler_CosmicNoise, uv); }
            float4 NoiseGrad(float2 uv, float2 dx, float2 dy) { return SAMPLE_TEXTURE2D_GRAD(_CosmicNoise, sampler_CosmicNoise, uv, dx, dy); }
            float Flash(float4 f, float2 q) { float2 d = (q - f.xy) / max(f.z, 0.01); return f.w * exp(-dot(d, d)); }

            // Cuộn mặt phẳng quanh gốc thành đường xoắn ốc mà không kéo dãn hoa văn. arms, twist phải là số nguyên để khép kín vòng
            struct Coil { float2 uv, dx, dy; };
            Coil Wind(float4 polar, float4 slope, float arms, float twist, float2 drift)
            {
                Coil c;
                float4 m = float4(arms, twist * 0.159155, -twist, arms * 0.159155);
                c.uv = float2(dot(polar.xy, m.xy), dot(polar.xy, m.zw)) + drift;
                c.dx = float2(dot(slope.xy, m.xy), dot(slope.xy, m.zw));
                c.dy = float2(dot(slope.zw, m.xy), dot(slope.zw, m.zw));
                return c;
            }
            float4 NoiseAt(Coil c, float2 shift) { return NoiseGrad(c.uv + shift, c.dx, c.dy); }

            // Mây bão cuốn quanh tâm rách, ba tầng quay nhanh chậm khác nhau
            float3 StormSky(float2 q, float e, float flash)
            {
                float r = max(length(q), 0.02), t = _CosmicTime;
                float4 polar = float4(atan2(q.y, q.x) * 0.159155, log(r), 0, 0);
                // Đạo hàm tính tay để chỗ góc nhảy từ 1 về 0 không thành một đường kẻ
                float2 dx = ddx(q) / (r * r), dy = ddy(q) / (r * r);
                float4 slope = float4((q.x * dx.y - q.y * dx.x) * 0.159155, dot(q, dx), (q.x * dy.y - q.y * dy.x) * 0.159155, dot(q, dy));
                Coil big = Wind(polar, slope, 3, 2, float2(-t * 0.014, t * 0.004));
                float4 n1 = NoiseAt(big, 0);
                Coil mid = Wind(polar, slope, 6, 5, float2(-t * 0.034, t * 0.010) + (n1.rg - 0.5) * 0.22);
                float4 n2 = NoiseAt(mid, 0);
                float4 n3 = n2.gbra;
                if (_Detail > 0.5) n3 = NoiseAt(Wind(polar, slope, 14, 9, float2(-t * 0.06, 0) + (n2.rg - 0.5) * 0.30), 0);
                float cloud = n1.r * 0.60 + n2.r * 0.30 + n3.r * 0.14;
                // Mặt mây quay về phía tâm rách bắt sáng, mặt sau chìm trong bóng
                float2 sun1 = float2(-0.02, -0.045), sun2 = float2(-0.03, -0.06);
                float inner = NoiseAt(big, sun1).r * 0.60 + NoiseAt(mid, sun2).r * 0.30 + n3.r * 0.14;
                float lit = saturate((cloud - inner) * 3.4 + 0.22), hollow = smoothstep(0.62, 0.30, cloud);
                float eye = _Eye * exp(-r * r * 4.0);

                float3 col = lerp(float3(0.0110, 0.0125, 0.0180), float3(0.0018, 0.0022, 0.0038), hollow);
                col += float3(0.048, 0.055, 0.074) * lit * lit * (0.5 + 0.5 * n3.a);
                col *= 0.70 + 0.55 * smoothstep(2.0, 0.5, r);
                // Ánh sáng từ vết rách và khoảng rỗng hắt vào mây
                float open = saturate(_Rift.x * 3.0), glow = exp(-max(e, 0.0) * 3.0) * open + eye * 0.5;
                col += (float3(0.25, 0.26, 0.35) * lit * lit + float3(0.060, 0.036, 0.030) * cloud * cloud) * glow;
                col *= 1.0 - eye * 0.5 * hollow;
                // Sấm chớp bên trong mây: sáng ở phần mây mỏng, viền mây hiện rõ
                col += float3(0.58, 0.66, 0.95) * flash * (0.03 + lit * 0.55 + cloud * cloud * 0.30);
                // Tia sáng trời xuyên xuống
                if (_Shafts > 0.001)
                {
                    float ray = NoiseGrad(float2(polar.x * 2.0 + t * 0.004, 0.37), 0, 0).g * NoiseGrad(float2(polar.x * 5.0 - t * 0.009, 0.71), 0, 0).r;
                    col += float3(0.50, 0.55, 0.72) * smoothstep(0.20, 0.70, ray) * exp(-max(e, 0.0) * 1.5) * (0.5 + 0.5 * cloud) * _Shafts * 0.30;
                }
                return col;
            }

            // Trời giông: tranh mây vẽ sẵn thật nét, xoay chậm quanh mắt bão và cuộn nhẹ ở rìa mây. Chớp thì chuyển sang bản mây sáng từ bên trong
            float4 Tempest(float2 q, float flash)
            {
                float t = _CosmicTime;
                float2 p = Turn(q, 0.05 - _Called * 0.011) * (1.02 - 0.010 * min(_Called, 10.0));
                p += (Noise(q * 0.55 + t * 0.010).rg - 0.5) * 0.030 + (Noise(q * 1.9 - t * 0.016).gb - 0.5) * 0.010;
                float2 uv = p / float2(3.0, 2.0) + 0.5;
                float2 inside = smoothstep(0.0, 0.10, min(uv, 1.0 - uv));
                float3 calm = SAMPLE_TEXTURE2D(_Tempest, sampler_Tempest, uv).rgb, lit = SAMPLE_TEXTURE2D(_TempestLit, sampler_Tempest, uv).rgb;
                lit = lerp(dot(lit, float3(0.3, 0.5, 0.2)), lit, 0.75) * float3(0.86, 0.95, 1.18);
                float peak = max(calm.r, max(calm.g, calm.b));
                float3 col = calm * (0.85 + 1.9 * peak * peak);
                float bolt = saturate(flash * 0.75);
                col = lerp(col, lit * (0.8 + 1.5 * lit.b * lit.b), bolt) + lit * lit * max(flash - 1.0, 0.0) * 0.6;
                return float4(col, inside.x * inside.y);
            }

            float3 Hash3(float2 p)
            {
                float3 h = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                h += dot(h, h.yzx + 33.33);
                return frac((h.xxy + h.yzz) * h.zyx);
            }

            // Sao tính bằng số chứ không lấy từ ảnh: cỡ đo theo điểm ảnh nên luôn là những chấm nhọn, phóng to mấy cũng không nhoè
            float3 Points(float2 q, float px, float grid, float rare, float big)
            {
                float2 p = q * grid, id = floor(p);
                float3 h = Hash3(id), k = Hash3(id + 71.7);
                float2 d = (p - id - 0.2 - 0.6 * h.xy) / (grid * px);
                float bright = pow(h.z, rare), far = dot(d, d);
                float dot1 = exp(-far * (0.75 - 0.5 * big * bright));
                // Sao sáng nhất có bốn tia nhọn như qua ống kính
                float2 a = abs(d);
                float spike = big * bright * bright * (exp(-a.x * 0.16 - a.y * 2.2) + exp(-a.y * 0.16 - a.x * 2.2)) * 0.55;
                float shine = 0.75 + 0.25 * sin(_CosmicTime * (2.0 + 5.0 * k.x) + k.y * 6.28);
                float3 tint = k.z < 0.22 ? float3(1.0, 0.66, 0.42) : k.z < 0.5 ? float3(1.0, 0.93, 0.82) : float3(0.62, 0.80, 1.0);
                return tint * ((dot1 + spike) * bright * shine);
            }

            float3 Teal(float3 c) { float v = max(c.r, max(c.g, c.b)); return v * lerp(float3(0.10, 0.28, 0.75), float3(0.62, 0.95, 1.0), v * v); }

            // Trải hướng nhìn lên sáu mặt hộp để sao rải đều cả vòm trời, không dồn đặc lại ở phía đối diện vết rách
            float2 Dome(float3 d)
            {
                float3 a = abs(d);
                if (a.x >= a.y && a.x >= a.z) return d.yz / a.x + (d.x > 0.0 ? 20.0 : 40.0);
                if (a.y >= a.z) return d.xz / a.y + (d.y > 0.0 ? 60.0 : 80.0);
                return d.xy / a.z + (d.z > 0.0 ? 100.0 : 120.0);
            }

            // Một hành tinh tròn thật: mặt có mây hoặc đất, nửa sáng quay về phía thiên hà, viền khí quyển
            float4 World(float2 q, float px, float2 center, float radius, float3 land, float3 air, float bands, float seed)
            {
                float2 v = (q - center) / radius;
                float d = dot(v, v);
                if (d > 2.2) return 0.0;
                float3 light = normalize(float3(-center, -0.12 + 0.34 * length(center)));
                float r = sqrt(d), edge = saturate((1.0 - r) * radius / px + 0.5);
                float3 n = float3(v, sqrt(saturate(1.0 - d)));
                float2 uv = float2(asin(clamp(n.x / sqrt(max(1.0 - n.y * n.y, 0.001)), -1.0, 1.0)), asin(clamp(n.y, -1.0, 1.0))) * 0.30;
                uv = Turn(uv, 0.35) + float2(seed + _CosmicTime * 0.003, seed * 1.7);
                float4 a = SAMPLE_TEXTURE2D_LOD(_CosmicNoise, sampler_CosmicNoise, uv * float2(1.0 - 0.85 * bands, 1.0 + 0.6 * bands), 1);
                float4 b = SAMPLE_TEXTURE2D_LOD(_CosmicNoise, sampler_CosmicNoise, uv * float2(3.1 - 2.4 * bands, 3.1) + a.rg * 0.12, 0);
                float ground = saturate((a.r * 0.65 + b.g * 0.55 - 0.32) * 1.9);
                float3 face = lerp(land * 0.22, land, ground) + air * pow(saturate(b.r), 3.0) * 0.5;
                float day = saturate(dot(n, light) * 1.12 + 0.02 + (b.g - 0.5) * 0.22);
                float limb = pow(saturate(1.0 - n.z), 3.0);
                float3 col = face * (day * day * 1.7 + 0.012) + air * limb * (0.10 + 1.5 * day);
                float halo = exp(-max(r - 1.0, 0.0) * 16.0) * (1.0 - edge) * saturate(dot(normalize(v + 1e-5), light.xy) * 0.7 + 0.45);
                return float4(col * edge + air * halo * 0.55, edge);
            }

            // Vũ trụ phía sau vết rách, mỗi lớp trôi theo máy quay một khoảng khác nhau
            float3 Universe(float3 dir, float2 q, float e, float4 cells, float flash, float px)
            {
                float t = _CosmicTime;
                // Mảnh kính ở sát mép bẻ lệch hình phía sau nó
                float2 plain = q;
                q += (cells.ga - 0.5) * 0.22 * exp(min(e, 0.0) * 7.0) * (1.0 - _Bare);
                // Lõi tối bẻ cong ánh sáng quanh nó
                float2 hole = float2(0.47, 0.20) + _Parallax.xy * 0.5, v = plain - hole;      // Mảnh kính không được cắt ngang lõi tối
                float far = length(v), size = 0.072;
                float2 bent = q - v * (size * size * 2.6) / max(far * far, size * size * 0.8);

                float3 col = float3(0.0016, 0.0018, 0.0060);
                // Dải Ngân Hà vắt chéo cả vòm trời: lõi ấm, rìa xanh, khe bụi tối ở giữa
                float3 d3 = float3(dot(dir, _RiftRight.xyz), dot(dir, _RiftUp.xyz), dot(dir, _RiftForward.xyz));
                float across = dot(d3, float3(-0.452, 0.872, 0.187));
                float2 along = Turn(bent, -0.478);
                float4 dust = Noise(along * float2(0.30, 0.52) + float2(t * 0.0006, 0.21));
                float4 fine = Noise(along * float2(0.95, 1.5) + dust.rg * 0.25);
                float wave = across + (dust.r - 0.5) * 0.22;
                float band = exp(-wave * wave * 13.0), lane = smoothstep(0.46, 0.66, dust.g * 0.6 + fine.r * 0.5) * exp(-wave * wave * 60.0);
                float haze = band * (0.35 + 1.0 * dust.r * dust.r + 0.35 * fine.g) * (1.0 - 0.9 * lane);
                col += lerp(float3(0.045, 0.115, 0.34), float3(0.50, 0.40, 0.32), exp(-wave * wave * 60.0)) * haze * 0.42;
                col += float3(0.55, 0.12, 0.26) * pow(saturate(fine.a * 1.1), 9.0) * band * 0.4;      // Vùng khí hồng nơi sao đang sinh ra

                // Ba lớp sao gần xa: rất nhiều sao mờ, ít sao sáng, dày hẳn lên dọc dải Ngân Hà
                float crowd = 0.75 + 2.4 * band * (1.0 - 0.8 * lane);
                float2 dome = Dome(d3) + (bent - q);
                float dx = px / (1.0 + dot(q, q) * 0.25);        // Bề rộng một điểm ảnh tính theo góc
                col += Points(dome, dx, 11.0, 16.0, 1.0) * 7.0;
                col += Points(dome + 3.7, dx, 31.0, 12.0, 0.3) * 2.6 * crowd;
                if (_Detail > 0.5) col += Points(dome + 7.3, dx, 90.0, 6.0, 0.0) * 0.8 * crowd;

                float4 flow = Noise(bent * 0.55 + float2(t * 0.0035, -t * 0.002));
                // Tinh vân ở hai bên, nhường khoảng giữa cho thiên hà
                float2 nq = (bent + _Parallax.xy * 0.6 + float2(1.02, 0.20)) / float2(1.9, 1.3) + 0.5 + (flow.rg - 0.5) * 0.022;
                float2 nr = (Turn(bent - float2(1.22, 0.42), 2.3) + _Parallax.xy * 0.6) / float2(2.2, 1.5) + 0.5 + (flow.gr - 0.5) * 0.022;
                float2 fq = smoothstep(0.0, 0.22, nq) * smoothstep(1.0, 0.78, nq), fr = smoothstep(0.0, 0.22, nr) * smoothstep(1.0, 0.78, nr);
                float3 cloud = 0.0;
                float4 slope = float4(ddx(q), ddy(q)) * 0.6;
                UNITY_BRANCH
                if (fq.x * fq.y > 0.0) cloud += SAMPLE_TEXTURE2D_GRAD(_Nebula, sampler_Nebula, nq, slope.xy, slope.zw).rgb * (fq.x * fq.y);
                UNITY_BRANCH
                if (fr.x * fr.y > 0.0) cloud += Teal(SAMPLE_TEXTURE2D_GRAD(_Nebula, sampler_Nebula, nr, slope.xy, slope.zw).rgb) * (fr.x * fr.y);
                float mass = max(cloud.r, max(cloud.g, cloud.b));
                col = col * saturate(1.0 - mass * 1.4) + cloud * cloud * 1.5 + cloud * 0.12;
                col += cloud * flash * float3(0.6, 1.0, 2.6);
                // Thiên hà khổng lồ ngay sau lưng boss, nằm nghiêng và quay chậm
                float2 g = Turn(bent - float2(0.02, 0.03) + _Parallax.xy * 0.45, 0.42) * float2(1.0, 1.75);
                float gr = dot(g, g);
                UNITY_BRANCH
                if (gr < 0.90)
                {
                    float2 gu = Turn(g, -t * 0.012) / 1.90 + 0.5;
                    float3 disc = SAMPLE_TEXTURE2D(_Galaxy, sampler_Galaxy, gu).rgb;
                    float dense = max(disc.r, max(disc.g, disc.b));
                    // Rắc thêm sao li ti theo nhánh xoắn để nhánh tan thành hạt chứ không thành mảng màu
                    float3 seeds = Points(Turn(g, -t * 0.012), px * 1.3, 95.0, 4.0, 0.0);
                    col = col * saturate(1.0 - dense * 1.2) + disc * disc * 1.9 + disc * 0.12 + seeds * (dense * dense * 3.4);
                    col += float3(1.0, 0.80, 0.55) * exp(-gr * 110.0) * 0.55;
                }
                if (_Detail > 0.5)
                {
                    float2 h = Turn(bent - float2(-0.52, 0.27) + _Parallax.xy * 0.25, -0.9) * float2(1.0, 1.5);
                    if (dot(h, h) < 0.022) { float3 disc = SAMPLE_TEXTURE2D(_Galaxy, sampler_Galaxy, Turn(h, t * 0.03) / 0.30 + 0.5).rgb; col += disc * disc * 3.0; }
                    // Dòng năng lượng và bụi vàng
                    float4 silk = Noise(bent * float2(0.42, 0.9) + float2(-t * 0.010, t * 0.004) + flow.rg * 0.12);
                    col += float3(1.0, 0.62, 0.22) * pow(abs(silk.b), 7.0) * flow.g * 0.05 + float3(0.16, 0.30, 1.0) * pow(abs(flow.b), 8.0) * silk.r * 0.10;
                }
                // Mây tối ở gần che bớt, để có vùng nghỉ mắt
                UNITY_BRANCH
                if (_Bare < 0.999)
                {
                float veil = smoothstep(0.52, 0.86, Noise(q * 0.34 + _Parallax.xy * 0.9 + float2(0.11 - t * 0.004, 0.62)).r);
                col = lerp(col, float3(0.010, 0.008, 0.026) + cloud * 0.10, veil * 0.80 * (1.0 - _Bare));
                }
                // Cả một hệ hành tinh xếp thành vòng cung: khí khổng lồ có vành đai, băng, đất, dung nham
                float2 pq = q + _Parallax.xy * 0.8;
                float2 giant = float2(-0.70, -0.13), gv = Turn((pq - giant) / 0.165, -0.38) * float2(1.0, 4.2);
                float hoop = length(gv), belt = 0.0;
                if (hoop < 2.7)
                {
                    float grain = SAMPLE_TEXTURE2D_LOD(_CosmicNoise, sampler_CosmicNoise, float2(hoop * 0.9, 0.43), 0).r;
                    belt = smoothstep(1.35, 1.42, hoop) * smoothstep(2.62, 2.5, hoop) * saturate(grain * 1.9 - 0.25) * (1.0 - 0.9 * smoothstep(0.045, 0.02, abs(hoop - 2.05)));
                }
                // Sao băng, vẽ trước hành tinh để bị hành tinh che
                for (int i = 0; i < 5; i++)
                {
                    float cycle = t * (0.37 + 0.05 * i) + i * 0.37, id = floor(cycle) + i * 7.0, life = frac(cycle);
                    float2 h2 = frac(sin(float2(id * 12.99, id * 78.23)) * 43758.5) - 0.5, way = normalize(float2(h2.y - 0.6, -0.55));
                    float2 m = q - (h2 * float2(2.4, 1.4) + float2(0.0, 0.25) + way * life * 0.9);
                    float along = dot(m, -way), off = abs(dot(m, float2(way.y, -way.x)));
                    col += float3(0.8, 0.9, 1.4) * step(0.0, along) * exp(-along * 9.0 - off * 0.55 / px) * sin(life * 3.14159) * 3.0;
                }
                float4 body = World(pq, px, giant, 0.165, float3(0.80, 0.55, 0.34), float3(0.55, 0.60, 0.80), 1.0, 0.13);
                body.a = max(body.a, 0.0);
                float ahead = step(gv.y, 0.0);
                float3 ringed = float3(0.92, 0.78, 0.60) * belt * 0.75;
                col = lerp(col, ringed, belt * 0.8 * (1.0 - ahead));
                col = col * (1.0 - body.a) + body.rgb;
                col = lerp(col, ringed, belt * 0.85 * ahead);
                body = World(pq, px, float2(-0.40, -0.41), 0.062, float3(0.16, 0.34, 0.62), float3(0.35, 0.65, 1.3), 0.0, 0.57); col = col * (1.0 - body.a) + body.rgb;
                body = World(pq, px, float2(-0.62, 0.115), 0.028, float3(0.62, 0.64, 0.68), float3(0.10, 0.12, 0.16), 0.0, 0.31); col = col * (1.0 - body.a) + body.rgb;
                body = World(pq, px, float2(0.27, -0.45), 0.036, float3(1.15, 0.30, 0.10), float3(0.8, 0.25, 0.08), 0.0, 0.83); col = col * (1.0 - body.a) + body.rgb;
                body = World(pq, px, float2(0.20, 0.66), 0.135, float3(0.35, 0.62, 0.70), float3(0.30, 0.75, 1.0), 0.8, 0.44); col = col * (1.0 - body.a) + body.rgb;
                body = World(pq, px, float2(-0.55, 0.78), 0.07, float3(0.70, 0.42, 0.30), float3(0.6, 0.4, 0.3), 0.3, 0.71); col = col * (1.0 - body.a) + body.rgb;
                // Hành tinh đang vỡ
                float2 w = q - float2(0.68, -0.24) + _Parallax.xy * 0.95;
                if (max(abs(w.x), abs(w.y)) < 0.31)
                {
                    float2 uv = w / 0.62 + 0.5;
                    float3 rock = SAMPLE_TEXTURE2D(_Planet, sampler_Planet, uv).rgb;
                    float solid = smoothstep(0.348, 0.338, length(uv - float2(0.5, 0.528)));
                    col = col * (1.0 - saturate(solid + max(rock.r, rock.b) * 2.0)) + rock * rock * 1.5 + rock * 0.35;
                }
                // Lõi tối và vành sáng của nó
                float ring = far / size;
                float2 disk = Turn(v, 0.35) / size;
                float gas = exp(-disk.y * disk.y * 26.0) * smoothstep(3.6, 1.6, abs(disk.x)) * smoothstep(0.75, 1.25, ring + (disk.y > 0.0 ? 0.0 : 1.0));
                col *= smoothstep(0.92, 1.12, ring);
                col += float3(1.0, 0.72, 0.38) * (exp(-pow((ring - 1.2) * 14.0, 2.0)) * (0.5 + 2.4 * smoothstep(-1.2, 1.2, disk.y)) + gas * gas * (0.5 + 2.6 * flow.a * flow.a) + exp(-ring * 1.1) * 0.13 * step(1.0, ring));
                return col * _Cosmos;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float2 q = RiftPlane(dir);
                // Trời đã cháy trọn thì không còn mép rách, khỏi tính
                float4 cells = 0.5;
                float e = -1.0;
                UNITY_BRANCH
                if (_Bare < 0.999) e = RiftEdge(q, cells);
                float open = saturate(_Rift.x * 9.0);
                float flash = Flash(_Flash0, q) + Flash(_Flash1, q) + Flash(_Flash2, q);

                float px = max(length(fwidth(q)) * 0.62, 1e-5);

                float up = saturate(dir.y);
                float3 col = lerp(_CalmHorizon.rgb, _CalmTop.rgb, pow(up, 0.45));
                // _Bare: mây cháy rụi từ vết rách lan ra tới chân trời, lộ nguyên vòm sao
                float burn = -1.0;
                if (_Bare > 0.0)
                {
                    float ragged = Noise(dir.xz * 0.42 + dir.y * 0.31).r * 0.7 + Noise(dir.xz * 1.3 - dir.y * 0.8).g * 0.3;
                    burn = _Bare * 1.30 - acos(clamp(dot(dir, _RiftForward.xyz), -1.0, 1.0)) * 0.3183 - (ragged - 0.35) * 0.30;
                }
                float see = max(e < 0.0 ? open : 0.0, saturate(burn * 16.0));
                UNITY_BRANCH
                if (see < 0.999 && _Storm > 0.001)
                {
                    // Không gian quanh mép bị hút cong vào trong
                    float2 bent = q * (1.0 + 0.30 * open * exp(-max(e, 0.0) * 5.0));
                    float3 storm = StormSky(bent, e, flash);
                    UNITY_BRANCH
                    if (_Call > 0.001)
                    {
                        // Tranh giông loang dần từ mắt bão ra
                        float4 gale = Tempest(q, flash);
                        float spread = saturate((_Call * 2.6 - length(q) * 0.8 - Noise(q * 0.8).r * 0.5) * 2.5);
                        storm = lerp(storm, gale.rgb, gale.a * spread);
                    }
                    col = lerp(col, storm, _Storm);
                }
                UNITY_BRANCH
                if (see > 0.001) col = lerp(col, Universe(dir, q, e, cells, flash, px), see);
                // Mép mây đang cháy: viền trắng xanh mảnh, quầng loang vào phần mây chưa cháy
                if (burn > -0.5 && _Bare < 0.999) col += (float3(1.6, 2.4, 4.0) * exp(-abs(burn - 0.012) * 170.0) + float3(0.10, 0.26, 0.85) * exp(-max(-burn, 0.0) * 16.0) * (1.0 - see)) * saturate(_Bare * 8.0) * saturate((1.0 - _Bare) * 6.0);

                // Mép rách: đường gãy trắng nóng, plasma xanh tím loang ra hai bên
                float seam = min(cells.r * 0.5, cells.b * 0.30 + 0.02);
                float hot = _Rift.z * open * (1.0 - _Bare);
                UNITY_BRANCH
                if (hot > 0.001)
                {
                    float4 boil = Noise(q * 0.9 + float2(_CosmicTime * 0.05, -_CosmicTime * 0.08));
                    float near = exp(-abs(e) * 13.0), wide = exp(-abs(e) * 4.5);
                    float line1 = exp(-seam * 60.0) * near;
                    float skin = exp(-abs(e) * 90.0);
                    col += (float3(1.0, 1.05, 1.2) * (line1 * 3.2 + skin * 1.6) + float3(0.34, 0.40, 0.66) * near * boil.b * boil.b * 1.1
                        + float3(0.24, 0.12, 0.07) * wide * boil.r * boil.r * 0.7) * hot;
                }
                // Vết nứt sáng trắng lan khắp trời, thưa dần khi xa tâm
                float reach = _Rift.w;
                UNITY_BRANCH
                if (reach > 0.001 && _Bare < 0.999)
                {
                    float r = length(q), front = saturate((reach - r) * 3.0);
                    float pick = smoothstep(0.50, 0.62, Noise(q * 0.23 + 0.4).g + cells.g * 0.22 - r * 0.10);
                    // Sợi mảnh, chỗ sáng chỗ tối, không đều như lưới vẽ
                    float vary = Noise(q * 1.3 + 0.2).a;
                    float line2 = (exp(-cells.r * (78.0 + 40.0 * r)) * 3.4 * (0.12 + 1.9 * vary * vary) + exp(-cells.r * 7.5) * 0.035);
                    col += float3(0.86, 0.92, 1.14) * line2 * pick * front * (1.0 - open * step(e, 0.0)) * (0.65 + 0.35 * flash) * (1.0 - _Bare);
                }
                // Dưới chân trời là biển mây tối, tan vào sương
                float below = saturate(-dir.y * 9.0);
                if (below > 0.0)
                {
                    float2 sea = dir.xz / (0.05 - min(dir.y, 0.0)) * 0.055;
                    float s = Noise(sea + _CosmicTime * 0.003).r * 0.6 + Noise(sea * 2.7).r * 0.4;
                    col = lerp(col, unity_FogColor.rgb * (0.12 + 0.62 * s * s), below);
                }
                col = lerp(col, unity_FogColor.rgb, exp(-abs(dir.y) * lerp(13.0, 24.0, _Bare)) * 0.86);
                col += float3(0.05, 0.10, 0.24) * exp(-abs(dir.y) * 7.0) * _Bare * 0.32;       // Chân trời ửng xanh dưới ánh thiên hà
                return float4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
