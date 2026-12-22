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
                half4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * (half4)input.color;

                // Sparkle only over translucent water surface (preserve solid buoys & bamboo stakes)
                half isTranslucentWater = saturate(((half)0.82 - texCol.a) * (half)4.0) * saturate((texCol.b - texCol.r + (half)0.05) * (half)6.0);

                float t = _Time.y * _FlowSpeed;
                float2 wp = input.positionWS.xz;

                half w1 = (half)sin(wp.x * 3.8 - t * 2.4 + sin(wp.y * 2.6 + t) * 0.75);
                half w2 = (half)cos((wp.x + wp.y) * 2.9 - t * 1.9);
                half shimmer = smoothstep((half)0.35, (half)0.92, (w1 * (half)0.6 + w2 * (half)0.4) * (half)0.5 + (half)0.5);

                texCol.rgb = lerp(texCol.rgb, (half3)_ShimmerColor.rgb, shimmer * (half)_ShimmerStrength * isTranslucentWater);
                texCol.a = saturate(texCol.a + shimmer * (half)0.06 * isTranslucentWater);

                return texCol;
            }
            ENDHLSL
        }
    }
}