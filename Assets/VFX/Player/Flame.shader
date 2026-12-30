// Lưỡi lửa của kiếm: mép trước sắc như thép nung, phía sau xé thành lưỡi lửa cuộn lên rồi hóa muội
// uv: x = tuổi 0 (sát lưỡi kiếm) .. 1 (tàn), y = từ chuôi tới mũi, z = mét dọc đường kiếm
Shader "Soul/Flame"
{
    Properties
    {
        [NoScaleOffset] _Fire("Dải lửa, chân lửa nằm dưới", 2D) = "black" {}
        [NoScaleOffset] _Noise("Nhiễu xé lửa", 2D) = "grey" {}
        _Heat("Độ rực", Float) = 1
        _Power("Độ dày của lửa", Float) = 1
        _Sheet("0: vệt kiếm, 1: lưỡi liềm bay", Range(0, 1)) = 0
        _Seed("Số riêng", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+2" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            #include "Heat.hlsl"

            TEXTURE2D(_Fire); SAMPLER(sampler_Fire);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float _Heat, _Power, _Sheet, _Seed;
            CBUFFER_END

            struct Input { float3 position : POSITION; float3 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float3 uv : TEXCOORD0; float depth : TEXCOORD1; };

            Output Vert(Input v)
            {
                Output o;
                float3 at = v.position;
                at.y += (1 - _Sheet) * v.uv.x * v.uv.x * 0.4 * _Power;      // Lửa nóng bốc lên khỏi đường kiếm
                VertexPositionInputs p = GetVertexPositionInputs(at);
                o.position = p.positionCS;
                o.uv = v.uv;
                o.depth = -p.positionVS.z;
                return o;
            }

            // Một lớp lửa. at.y: 0 ở chân lửa, 1 ở ngọn. Nhiễu uốn lưỡi lửa và đẩy nó chạy về ngọn, chân lửa đứng yên
            float3 Tongues(float2 at, float2 wide, float2 tall, float bend)
            {
                float2 roll = float2(at.x * 2.0, at.y * 0.8 - _Time.y * 1.1);
                float2 curl = SAMPLE_TEXTURE2D_GRAD(_Noise, sampler_Noise, roll * 0.5, wide, tall).rb - 0.5;
                float2 uv = float2(at.x + curl.x * 0.16 * bend * at.y, saturate(at.y + curl.y * 0.30 * bend * at.y) * 0.97 + 0.015);
                return SAMPLE_TEXTURE2D_GRAD(_Fire, sampler_Fire, uv, wide, tall).rgb;
            }

            float4 Frag(Output i) : SV_Target
            {
                float age = saturate(i.uv.x), side = i.uv.y, way = i.uv.z + _Seed;
                float2 noise = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(way * 0.22, (_Sheet > 0.5 ? age : side) * 0.6 - _Time.y * 0.4)).rg;
                float grain = noise.r * 0.6 + noise.g * 0.4;
                // Mảng lớn cháy mạnh yếu khác nhau, để không chỗ nào của vòng hay của vệt giống chỗ nào
                float patch = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(way * 0.22 + 0.4, _Time.y * 0.25 + _Seed)).b;
                float strong = saturate(0.55 + 0.45 * _Power);

                float3 fire;
                float left;
                if (_Sheet > 0.5)
                {
                    // Lưỡi liềm, tường lửa: chân lửa bám mép trước, ngọn tuôn về phía sau
                    float2 at = float2(way * 0.22, age);
                    fire = Tongues(at, ddx(at), ddy(at), 1);
                    left = _Power * 0.5 + 0.95 - (1 - grain) * 0.75 - (1 - patch) * (0.55 + 0.5 * age) - age * 0.3;
                }
                else
                {
                    // Vệt kiếm: một lớp bám lưỡi kiếm kéo dài ra sau, một lớp cháy dọc đường mũi kiếm vừa đi
                    float2 drag = float2(side * 0.42 + _Seed, age * 1.05), path = float2(way * 0.17, (1.02 - side) * 1.05 + age * 0.25);
                    float3 a = Tongues(drag, ddx(drag), ddy(drag), 0.8), b = Tongues(path, ddx(path), ddy(path), 1);
                    fire = max(a * saturate(side * 1.6 + 0.1), b * saturate(1.25 - age));
                    // Sát lưỡi kiếm thì liền một nét, qua một phần ba tuổi là rách nhanh thành từng sợi rời
                    left = 1.3 * strong + side * 0.3 - (1 - grain) * (0.3 + 0.8 * age) - (1 - patch) * 0.55 * age - 1.3 * max(age - 0.35, 0);
                }
                // Tàn dần thì rách theo thớ nhiễu, mép cắt gọn vài điểm ảnh nên luôn sắc
                float edge = saturate(left / max(fwidth(left) * 2, 0.10));
                float glow = max(fire.r, max(fire.g, fire.b));
                float ripe = saturate(1.1 - age * (_Sheet > 0.5 ? 0.35 : 0.75)) * edge;
                // Mép trước cháy trắng chỗ có chỗ không, không thành đường viền đều
                float lead = exp2(-age * lerp(34.0, 26.0, _Sheet)) * edge * lerp(0.4 + 0.9 * grain, saturate(grain * 2.4 - 1.1) * 0.7, _Sheet) * saturate(side * 3);

                float behind = LinearEyeDepth(SampleSceneDepth(i.position.xy / _ScaledScreenParams.xy), _ZBufferParams);
                float soft = saturate((behind - i.depth) * 4) * saturate((i.depth - 0.5) * 1.5);
                float open = _Sheet > 0.5 ? saturate((side + 0.02) * 40) * saturate((1.02 - side) * 40) : saturate(side * 9) * saturate((1 - side - (0.05 + 0.65 * age) * (1 - grain)) * 22);
                float3 light = Heat(fire, ripe) + float3(1.0, 0.72, 0.34) * lead * 2.4;
                float cover = saturate(glow * 1.6 * edge);        // Che nền phía sau, lửa mới nổi trên trời sáng
                // Sát lưỡi kiếm lửa còn mỏng, nhìn xuyên qua được; bùng dày lên phía sau
                float4 body = float4(light * _Heat, cover) * (open * lerp(lerp(0.22, 0.75, grain * grain), 1, saturate(age * 4.5 + _Sheet)));
                // Mũi kiếm rạch một sợi sáng mảnh, ở lại lâu hơn thân lửa, mòn dần rồi rã thành đốm tàn dài ngắn không đều
                float coarse = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_Noise, float2(way * 0.31, _Seed + 0.3), 0).r, fine = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_Noise, float2(way * 2.3, _Seed), 0).g;
                float alive = saturate((coarse * 0.65 + fine * 0.55 + 0.62 - 1.5 * age) * 5);
                float thin = max(fwidth(side) * lerp(1.0, 0.6, age), 0.009 * (1 - age) * (0.5 + coarse)), off = (side - 0.965 + (fine - 0.5) * 0.05 * age) / thin, thread = exp2(-off * off) * (1 - _Sheet) * alive;
                body += float4(lerp(float3(1.0, 0.80, 0.45), float3(1.0, 0.26, 0.04), saturate(age * 2)) * (thread * lerp(2.6, 0.7, saturate(age * 1.6)) * (0.5 + coarse) * _Heat), thread * 0.4);
                return body * soft * saturate((1 - age) * 6);
            }
            ENDHLSL
        }
    }
}
