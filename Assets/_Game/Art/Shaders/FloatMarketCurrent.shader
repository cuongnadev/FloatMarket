Shader "FloatMarket/WaterCurrent"
{
    Properties
    {
        _MainTex ("Current Arrow Texture", 2D) = "white" {}
        _Color ("Base Tint", Color) = (0.76, 0.98, 1.0, 0.95)
        _GlowColor ("Streak Glow", Color) = (1.0, 1.0, 1.0, 1.0)
        _ScrollSpeed ("Scroll Speed", Range(0.2, 5.0)) = 1.25
        _PulseSpeed ("Pulse Speed", Range(0.0, 8.0)) = 2.4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+1"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "WaterCurrentForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float4 _GlowColor;
                float _ScrollSpeed;
                float _PulseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.color = input.color * _Color;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 scrolledUv = float2(input.uv.x, frac(input.uv.y - _Time.y * _ScrollSpeed));
                half4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, scrolledUv) * (half4)input.color;

                // Bright rhythmic shimmer traveling downstream
                half wave = (half)(sin(_Time.y * _PulseSpeed + input.uv.y * 6.2831853) * 0.5 + 0.5);
                texCol.rgb = lerp(texCol.rgb, (half3)_GlowColor.rgb, wave * (half)0.36 * texCol.a);

                // Soft edge fade along top & bottom tile entry/exit seams
                half edgeMask = smoothstep((half)0.0, (half)0.12, (half)input.uv.y) * smoothstep((half)1.0, (half)0.88, (half)input.uv.y);
                texCol.a *= lerp((half)0.65, (half)1.0, edgeMask);

                return texCol;
            }
            ENDHLSL
        }
    }
}
