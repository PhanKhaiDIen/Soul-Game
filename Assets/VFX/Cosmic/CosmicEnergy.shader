// Năng lượng phát sáng của tuyệt kỹ, một shader cho mọi dạng để khỏi nhân bản:
// 0 sét, 1 cột trụ và đuôi sao băng, 2 vầng loé quay về máy quay, 3 vỏ cầu áp lực, 4 vòng ngưng tụ
Shader "Soul/Cosmic Energy"
{
    Properties
    {
        [NoScaleOffset] _CosmicNoise ("Noise", 2D) = "gray" {}
        [HDR] _Core ("Core", Color) = (4,4.4,5,1)
        [HDR] _Glow ("Glow", Color) = (0.48,0.62,1.2,1)
        [HDR] _Rim ("Rim", Color) = (0.24,0.24,0.42,1)
        _Kind ("Kind", Float) = 0
        _Power ("Power", Float) = 1
        _Life ("Life 0-1", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_CosmicNoise); SAMPLER(sampler_CosmicNoise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Core, _Glow, _Rim;
                float _Kind, _Power, _Life;
            CBUFFER_END
            float _CosmicTime;

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float4 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 view : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS);
                if (_Kind > 1.5 && _Kind < 2.5)
                {
                    // Tấm phẳng tự quay mặt về máy quay
                    float3 center = TransformObjectToWorld(float3(0, 0, 0));
                    float size = length(TransformObjectToWorldDir(float3(1, 0, 0), false));
                    world = center + (UNITY_MATRIX_I_V._m00_m10_m20 * v.positionOS.x + UNITY_MATRIX_I_V._m01_m11_m21 * v.positionOS.y) * size;
                }
                o.positionCS = TransformWorldToHClip(world);
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.view = float4(GetWorldSpaceViewDir(world), -TransformWorldToView(world).z);
                return o;
            }

            float4 Noise(float2 uv) { return SAMPLE_TEXTURE2D(_CosmicNoise, sampler_CosmicNoise, uv); }

            float4 Frag(Varyings i) : SV_Target
            {
                float t = _CosmicTime;
                float facing = abs(dot(normalize(i.normalWS), normalize(i.view.xyz)));
                float3 col = 0;
                if (_Kind < 0.5)
                {
                    // Lõi trắng rất mảnh, quầng sáng nhạt quanh nó. uv.z là độ sáng của từng tia
                    float x = abs(i.uv.x);
                    float fade = 1.0 - x;
                    col = (_Core.rgb * exp(-x * x * 620.0) * 1.25 + _Glow.rgb * exp(-x * 11.0) * 0.5 * fade + _Rim.rgb * exp(-x * 3.2) * 0.13 * fade) * i.uv.z;
                }
                else if (_Kind < 1.5)
                {
                    // uv.x quanh trụ, uv.y dọc trụ: 0 là đầu sáng nhất
                    float flow = Noise(float2(i.uv.x * 2.0 + t * 0.35, i.uv.y * 1.3 + t * 2.6)).b * 0.7 + Noise(float2(i.uv.x * 5.0 - t * 0.5, i.uv.y * 3.0 + t * 4.2)).r * 0.5;
                    float body = pow(facing, 1.6), tip = saturate(1.0 - i.uv.y);
                    float cut = smoothstep(0.75 - tip * 0.6, 1.55 - tip * 0.6, flow + tip * 0.35);
                    col = (_Core.rgb * pow(body, 14.0) * tip * tip * (0.35 + flow) * 0.8 + _Glow.rgb * body * body * cut * cut * 1.3 + _Rim.rgb * body * (1.0 - body) * cut * 0.8) * smoothstep(0.0, 0.05, i.uv.y);
                }
                else if (_Kind < 2.5)
                {
                    float2 p = i.uv.xy * 2.0 - 1.0;
                    float r = length(p), a = atan2(p.y, p.x) * 0.159155;
                    float2 swirl = float2(a * 2.0 + r * 0.9 - t * 0.35, r * 0.6 + t * 1.1);
                    float arms = SAMPLE_TEXTURE2D_LOD(_CosmicNoise, sampler_CosmicNoise, swirl, 1).b;
                    float rays = SAMPLE_TEXTURE2D_LOD(_CosmicNoise, sampler_CosmicNoise, float2(a * 3.0 + t * 0.12, 0.3), 1).g;
                    float edge = saturate(1.0 - r);
                    col = (_Core.rgb * exp(-r * r * 90.0) * 1.5 + _Core.rgb * exp(-r * 13.0) * 0.55 + _Glow.rgb * edge * edge * (arms * arms * 1.5 + 0.12)
                        + _Rim.rgb * edge * edge * smoothstep(0.45, 0.9, rays) * 0.8) * edge;
                }
                else if (_Kind < 3.5)
                {
                    // Vỏ cầu: chỉ thấy viền, thủng loang lổ chứ không tròn trịa
                    float rim = pow(1.0 - facing, 4.0);
                    float torn = Noise(i.uv.xy * float2(4.0, 2.0) + float2(t * 0.05, 0.0)).b * 0.8 + Noise(i.uv.xy * float2(9.0, 4.0)).a * 0.4;
                    float left = smoothstep(0.42 + _Life * 0.55, 0.78 + _Life * 0.55, torn);
                    col = (_Glow.rgb * rim * 0.22 + _Core.rgb * pow(rim, 5.0) * 0.03 + _Rim.rgb * rim * torn * 0.4) * left * smoothstep(0.0, 0.16, facing) * (1.0 - _Life);
                }
                else
                {
                    // Vòng ngưng tụ: uv.y từ mép trong ra mép ngoài
                    float band = sin(saturate(i.uv.y) * 3.14159), torn = Noise(float2(i.uv.x * 6.0, i.uv.y * 0.6 + _Life)).a;
                    col = (_Core.rgb * 0.16 + _Glow.rgb * 0.35) * band * band * smoothstep(_Life, _Life + 0.4, torn) * (1.0 - _Life);
                }
                // Mờ dần khi sát mặt sàn để không lộ đường cắt
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float soft = saturate((LinearEyeDepth(raw, _ZBufferParams) - i.view.w) * (_Kind < 0.5 ? 3.0 : _Kind < 1.5 ? 0.16 : 0.8));
                return float4(col * _Power * soft, 0.0);
            }
            ENDHLSL
        }
    }
}
