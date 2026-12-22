Shader "FloatMarket/ToonWater"
{
    Properties
    {
        [Header(River Water)]
        _HighDeepColor ("River Deep Color", Color) = (0.105, 0.355, 0.405, 1)
        _HighShallowColor ("River Shallow Color", Color) = (0.148, 0.448, 0.498, 1)

        [Header(River Ripples)]
        _RippleColor ("Ripple Highlight Color", Color) = (0.780, 0.955, 0.960, 1)
        _SparkleColor ("Sun Glint Color", Color) = (0.980, 0.990, 0.920, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.600, 0.720, 0.760, 1)
        _FlowSpeed ("Flow Speed", Range(0, 1)) = 0.22
        _RippleDensity ("Ripple Density", Range(0.5, 2.5)) = 1.15
        _RippleStrength ("Ripple Opacity", Range(0, 1)) = 0.42
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _HighDeepColor;
                float4 _HighShallowColor;
                float4 _RippleColor;
                float4 _SparkleColor;
                float4 _ShadowTint;
                float _FlowSpeed;
                float _RippleDensity;
                float _RippleStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            // Smooth 2D noise (avoids Voronoi circular blobs)
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float FbmWater(float2 p)
            {
                float v = 0.65 * ValueNoise(p);
                v += 0.35 * ValueNoise(p * 2.05 + float2(13.7, 7.9));
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 wp = input.positionWS.xz;

                // Gentle river current flowing North (+Z / wp.y in Portrait)
                float speed = _FlowSpeed;

                // 1. Undulating stream bands elongated along +Z (single-octave ValueNoise for mobile FPS)
                float2 streamUV = float2(wp.y * 0.42 - t * speed * 0.75, wp.x * 1.35);
                half warp = (half)ValueNoise(streamUV * 0.85 + float2(0.0, t * speed * 0.18));
                half streamVal = (half)ValueNoise(streamUV + float2(warp * 0.55, warp * 0.30));
                half streamMask = smoothstep((half)0.30, (half)0.72, streamVal);

                half3 waterCol = lerp((half3)_HighDeepColor.rgb, (half3)_HighShallowColor.rgb, streamMask);

                // 2. Primary crisp ripple streaks flowing along +Z (analytic fade avoids extra noise tap)
                float d = _RippleDensity;
                float sway1 = sin(wp.y * 0.90 - t * speed * 1.40) * 0.18;
                float2 uv1 = float2(wp.y * 0.55 * d - t * speed * 1.05, (wp.x + sway1) * 2.55 * d);
                half n1 = (half)ValueNoise(uv1);
                half line1 = smoothstep((half)0.024, (half)0.006, abs(n1 - (half)0.53));
                half fade1 = smoothstep((half)0.42, (half)0.80, (half)(sin(wp.y * 0.95 - t * speed * 1.35 + wp.x * 1.45) * 0.5 + 0.5));
                half ripple1 = line1 * fade1;

                // 3. Secondary finer ripple streaks reusing warp for depth modulation
                float sway2 = cos(wp.y * 1.15 - t * speed * 1.10) * 0.14;
                float2 uv2 = float2(wp.y * 0.85 * d - t * speed * 1.38 + 5.7, (wp.x + sway2) * 3.60 * d + 2.4);
                half n2 = (half)ValueNoise(uv2);
                half line2 = smoothstep((half)0.020, (half)0.005, abs(n2 - (half)0.50));
                half fade2 = smoothstep((half)0.48, (half)0.82, warp);
                half ripple2 = line2 * fade2 * (half)0.52;

                half totalRipple = saturate(ripple1 + ripple2) * (half)(_RippleStrength * 0.72);
                waterCol = lerp(waterCol, (half3)_RippleColor.rgb, totalRipple);

                // 4. Subtle sun glints sparkling along wave crests
                half glint = smoothstep((half)0.72, (half)0.88, ripple1 * fade2) * (half)0.35;
                waterCol = lerp(waterCol, (half3)_SparkleColor.rgb, glint);

                // 5. Real-time soft shadows cast by Boats, Hyacinths, and Palm Trees
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half softShadow = smoothstep((half)0.04, (half)0.96, (half)mainLight.shadowAttenuation);
                half shadowFactor = lerp((half)0.66, (half)1.0, softShadow);
                waterCol *= lerp((half3)_ShadowTint.rgb, half3(1.0, 1.0, 1.0), shadowFactor);

                return half4(waterCol, 1.0);
            }
            ENDHLSL
        }
    }
}