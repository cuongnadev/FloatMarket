Shader "FloatMarket/WaterLane"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _ShimmerColor ("Current Shimmer Color", Color) = (0.90, 0.99, 1.0, 1)
        _ShimmerStrength ("Shimmer Strength", Range(0, 0.6)) = 0.20
        _FlowSpeed ("Flow Speed", Range(0, 3)) = 0.38
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "WaterLaneSprite"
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
                float4 _ShimmerColor;
                float _ShimmerStrength;
                float _FlowSpeed;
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
                float3 positionWS : TEXCOORD0;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.color = input.color * _Color;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;

                // Chi cho lap lanh tren phan mat nuoc ban trong suot (khong lam nhat phao do & coc tre dac)
                float isTranslucentWater = saturate((0.82 - texCol.a) * 4.0) * saturate((texCol.b - texCol.r + 0.05) * 6.0);

                float t = _Time.y * _FlowSpeed;
                float2 wp = input.positionWS.xz;

                float w1 = sin(wp.x * 3.8 - t * 2.4 + sin(wp.y * 2.6 + t) * 0.75);
                float w2 = cos((wp.x + wp.y) * 2.9 - t * 1.9);
                float shimmer = smoothstep(0.35, 0.92, (w1 * 0.6 + w2 * 0.4) * 0.5 + 0.5);

                texCol.rgb = lerp(texCol.rgb, _ShimmerColor.rgb, shimmer * _ShimmerStrength * isTranslucentWater);
                texCol.a = saturate(texCol.a + shimmer * 0.06 * isTranslucentWater);

                return texCol;
            }
            ENDHLSL
        }
    }
}