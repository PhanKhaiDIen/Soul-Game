// Sóng khí: bẻ cong hình phía sau theo một vòng đang nở ra
Shader "Soul/Air Warp"
{
    Properties
    {
        _Strength("Độ bẻ cong", Float) = 0.035
        _Width("Bề dày vòng", Range(0.02, 0.4)) = 0.1
        [HDR] _Glint("Ánh sáng ở mép", Color) = (0.12, 0.12, 0.13, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Glint;
                float _Strength, _Width;
            CBUFFER_END

            struct Input { float3 position : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            Output Vert(Input v)
            {
                Output o;
                o.position = TransformObjectToHClip(v.position);
                o.color = v.color;
                o.uv = v.uv - 0.5;
                return o;
            }

            float4 Frag(Output i) : SV_Target
            {
                float r = length(i.uv) * 2;
                float x = (r - (1 - _Width * 1.6)) / _Width;
                float ring = exp(-x * x) * i.color.a;
                // Hướng tỏa ra ngoài trên màn hình, đúng cả khi vòng nằm nghiêng
                float2 out2d = float2(ddx(r), ddy(r));
                out2d /= max(length(out2d), 1e-5);
                float2 at = i.position.xy / _ScaledScreenParams.xy;
                float3 bent = SampleSceneColor(at - out2d * ring * _Strength * float2(_ScaledScreenParams.y / _ScaledScreenParams.x, 1));
                return float4(bent + _Glint.rgb * ring * i.color.rgb, saturate(ring * 3));
            }
            ENDHLSL
        }
    }
}
