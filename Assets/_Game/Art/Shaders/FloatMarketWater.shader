Shader "FloatMarket/ToonWater"
{
    Properties
    {
        [Header(High Tide)]
        _HighDeepColor ("High Tide Deep", Color) = (0.105, 0.355, 0.405, 1)
        _HighShallowColor ("High Tide Current", Color) = (0.148, 0.448, 0.498, 1)

        [Header(Low Tide)]
        _LowDeepColor ("Low Tide Base", Color) = (0.215, 0.520, 0.490, 1)
        _LowShallowColor ("Low Tide Shallow", Color) = (0.315, 0.640, 0.575, 1)
        _SandBedColor ("Low Tide Sand Bed", Color) = (0.785, 0.695, 0.485, 1)

        [Header(River Ripples)]
        _RippleColor ("Ripple Highlight Color", Color) = (0.780, 0.955, 0.960, 1)
        _SparkleColor ("Sun Glint Color", Color) = (0.980, 0.990, 0.920, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.600, 0.720, 0.760, 1)
        _TideLerp ("Tide 1 High 0 Low", Range(0, 1)) = 1.0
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
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _HighDeepColor;
                float4 _HighShallowColor;
                float4 _LowDeepColor;
                float4 _LowShallowColor;
                float4 _SandBedColor;
                float4 _RippleColor;
                float4 _SparkleColor;
                float4 _ShadowTint;
                float _TideLerp;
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

            // Nhieu muot 2D (khong tao dom tron Voronoi)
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

                // Dong chay em diu xuoi ve huong +X (Nuoc Rong chay cham hon nua)
                // Giu toc do pha co dinh theo _FlowSpeed de khong bi truot UV khi _TideLerp thay doi
                float speed = _FlowSpeed;

                // 1. Nen song uon luon thuon dai theo chieu dong chay (khong dom tron)
                float2 streamUV = float2(wp.x * 0.42 - t * speed * 0.75, wp.y * 1.35);
                float warp = FbmWater(streamUV * 0.85 + float2(0.0, t * speed * 0.18));
                float streamVal = FbmWater(streamUV + float2(warp * 0.55, warp * 0.30));
                float streamMask = smoothstep(0.30, 0.72, streamVal);

                float3 deepCol = lerp(_LowDeepColor.rgb, _HighDeepColor.rgb, _TideLerp);
                float3 shallowCol = lerp(_LowShallowColor.rgb, _HighShallowColor.rgb, _TideLerp);
                float3 waterCol = lerp(deepCol, shallowCol, streamMask);

                // 2. Khi Nuoc Rong (_TideLerp -> 0), anh nhe lop cat phu sa duoi day nuoc can
                float sandVal = FbmWater(float2(wp.x * 0.55, wp.y * 0.75) + float2(4.2, 1.8));
                float sandMask = smoothstep(0.46, 0.76, sandVal) * (1.0 - _TideLerp) * 0.34;
                waterCol = lerp(waterCol, _SandBedColor.rgb, sandMask);

                // 3. Lop van song manh chinh (keo dai 4.5x theo dong +X -> net gon song ~~~ mem mai)
                float d = _RippleDensity;
                float sway1 = sin(wp.x * 0.90 - t * speed * 1.40) * 0.18;
                float2 uv1 = float2(wp.x * 0.55 * d - t * speed * 1.05, (wp.y + sway1) * 2.55 * d);
                float n1 = FbmWater(uv1);
                float line1 = smoothstep(0.036, 0.008, abs(n1 - 0.53));
                // Mat na ngat quang tu nhien de tung net song hien ra, troi cham roi tan di
                float fade1 = smoothstep(0.45, 0.72, ValueNoise(float2(wp.x * 0.80 - t * speed * 1.25, wp.y * 1.65 + 3.1)));
                float ripple1 = line1 * fade1;

                // 4. Lop van song phu manh & thuot tha hon (tao chieu sau gio thoi mat song)
                float sway2 = cos(wp.x * 1.15 - t * speed * 1.10) * 0.14;
                float2 uv2 = float2(wp.x * 0.85 * d - t * speed * 1.38 + 5.7, (wp.y + sway2) * 3.60 * d + 2.4);
                float n2 = ValueNoise(uv2);
                float line2 = smoothstep(0.032, 0.007, abs(n2 - 0.50));
                float fade2 = smoothstep(0.52, 0.78, ValueNoise(float2(wp.x * 1.05 - t * speed * 1.55 + 9.1, wp.y * 2.10)));
                float ripple2 = line2 * fade2 * 0.60;

                float totalRipple = saturate(ripple1 + ripple2) * _RippleStrength * lerp(0.75, 1.0, _TideLerp);
                waterCol = lerp(waterCol, _RippleColor.rgb, totalRipple);

                // 5. Tia nang nho lap lanh nhe tren dinh song
                float glint = smoothstep(0.72, 0.88, ripple1 * fade2) * 0.35;
                waterCol = lerp(waterCol, _SparkleColor.rgb, glint);

                // 6. Bong do thuc tu Ghe, Cau, Hang Dua
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float shadowFactor = lerp(0.58, 1.0, mainLight.shadowAttenuation);
                waterCol *= lerp(_ShadowTint.rgb, float3(1.0, 1.0, 1.0), shadowFactor);

                return half4(waterCol, 1.0);
            }
            ENDHLSL
        }
    }
}