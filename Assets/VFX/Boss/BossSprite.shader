// Ảnh chụp thật của tia lửa và đất đá, mỗi hạt một trong bốn ảnh. Tia lửa tự sáng, đất đá ăn theo nắng và chớp gần đó
Shader "Soul/Boss Sprite"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("2x2 pictures", 2D) = "black" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        [Toggle] _Lit ("Lit by the scene", Float) = 0
        _Intensity ("Glow", Float) = 4
        _SoftDistance ("Fade at the floor", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "BossLight.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Lit, _Intensity, _SoftDistance;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float2 depthFog : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS);
                o.positionCS = p.positionCS;
                o.world = p.positionWS;
                o.uv = v.uv.xy;
                o.color = v.color;
                o.depthFog = float2(-p.positionVS.z, ComputeFogFactor(p.positionCS.z));
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                // color.a: còn lại bao nhiêu phần đời. Chỗ mảnh tan trước, cục dày và lõi nóng giữ tới cuối
                float left = i.color.a;
                float4 result;
                if (_Lit > 0.5)
                {
                    float solid = smoothstep((1.0 - left) * 0.85, (1.0 - left) * 0.85 + 0.35, tex.a) * tex.a;
                    // Hạt không có khối nên lấy độ sáng của ảnh làm độ gồ ghề: chỗ sáng quay về phía đèn nhiều hơn
                    float relief = dot(tex.rgb, 0.333) * 2.0;
                    float3 way, near = Flashes(i.world, way);
                    float3 light = _MainLightColor.rgb * (0.12 + 0.34 * relief) + unity_AmbientSky.rgb * 0.75 + near * (0.10 + 0.34 * relief);
                    // Đất sân khô và xám hơn đất trong ảnh chụp, bụi mảnh nhạt màu hơn cục đất
                    float3 soil = lerp(dot(tex.rgb, float3(0.35, 0.45, 0.20)), tex.rgb, 0.34) * lerp(1.0, 0.72, smoothstep(0.25, 0.7, relief));
                    float3 col = MixFog(soil * _Tint.rgb * light, i.depthFog.y);
                    result = float4(col * solid, solid);
                }
                else
                {
                    float hot = max(tex.r, max(tex.g, tex.b));
                    // Nguội dần: sợi mờ biến mất trước rồi tới sợi sáng, màu ngả từ trắng sang cam
                    float keep = saturate((hot - (1.0 - left) * 0.8) / 0.2);
                    float3 warm = tex.rgb * lerp(float3(1.0, 0.42, 0.12), 1.0, left);
                    result = float4(warm * (hot * keep * _Intensity) * _Tint.rgb, 0.0);
                }
                UNITY_BRANCH
                if (_SoftDistance > 0.0)
                {
                    float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                    result *= saturate((LinearEyeDepth(raw, _ZBufferParams) - i.depthFog.x) / _SoftDistance);
                }
                return result;
            }
            ENDHLSL
        }
    }
}
