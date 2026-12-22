Shader "FloatMarket/ToonOutline"
{
    Properties
    {
        [Header(Base Color and Texture)]
        _BaseColor ("Base Color", Color) = (0.85, 0.22, 0.16, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.68, 0.58, 0.54, 1)
        _MainTex ("Albedo Texture", 2D) = "white" {}
        [Toggle] _UseTexture ("Use Texture (Enable for Textured Props)", Float) = 0

        [Header(Toon Shading)]
        _ShadowThreshold ("Shadow Threshold", Range(0, 1)) = 0.45
        _ShadowSmoothness ("Shadow Smoothness", Range(0.001, 0.2)) = 0.02
        _CastShadowStrength ("Cast Shadow Opacity", Range(0, 1)) = 0.78
        _CastShadowSoftness ("Cast Shadow Feather", Range(0.05, 0.5)) = 0.46

        [Header(Outline)]
        _OutlineColor ("Outline Color (#2D2118)", Color) = (0.176, 0.129, 0.094, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.05)) = 0.012
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        // ==========================================
        // PASS 1: 2-Tone Cel Shading (Light / Dark)
        // ==========================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _ShadowTint;
                float4 _MainTex_ST;
                float _UseTexture;
                float _ShadowThreshold;
                float _ShadowSmoothness;
                float _CastShadowStrength;
                float _CastShadowSoftness;
                float4 _OutlineColor;
                float _OutlineWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 N = (half3)normalize(input.normalWS);

                // Receive sunlight direction and cast shadows from Directional Light
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                // Half-Lambert (0..1) prevents self-shadowed cel regions from turning pitch black
                half NdotL = dot(N, (half3)normalize(mainLight.direction)) * (half)0.5 + (half)0.5;

                // Crisp cartoon toon terminator between lit and self-shadowed geometry
                half diffuseShade = smoothstep(
                    (half)(_ShadowThreshold - _ShadowSmoothness),
                    (half)(_ShadowThreshold + _ShadowSmoothness),
                    NdotL
                );

                // Separate feathered PCF cast-shadow reception to prevent jagged tree shadows on sandbanks
                half softShadow = smoothstep(
                    (half)(0.5 - _CastShadowSoftness),
                    (half)(0.5 + _CastShadowSoftness),
                    (half)mainLight.shadowAttenuation
                );
                half castAtten = lerp((half)(1.0 - _CastShadowStrength), (half)1.0, softShadow);
                half shade = diffuseShade * castAtten;

                half3 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                // When _UseTexture = 0 use _BaseColor; when = 1 tint texture with _BaseColor
                half3 baseCol = (half3)_BaseColor.rgb;
                half3 albedo = lerp(baseCol, texCol * baseCol, step((half)0.5, (half)_UseTexture));

                half3 darkSide = albedo * (half3)_ShadowTint.rgb;
                half3 lightSide = albedo * (half3)mainLight.color;
                half3 finalRGB = lerp(darkSide, lightSide, shade);

                return half4(finalRGB, 1.0);
            }
            ENDHLSL
        }

        // ==========================================
        // PASS 2: Inverted Hull - Draw #2D2118 Ink Outline
        // ==========================================
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _ShadowTint;
                float4 _MainTex_ST;
                float _UseTexture;
                float _ShadowThreshold;
                float _ShadowSmoothness;
                float _CastShadowStrength;
                float _CastShadowSoftness;
                float4 _OutlineColor;
                float _OutlineWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vertOutline(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                if (_OutlineWidth <= 0.0001)
                {
                    // Collapse zero-outline meshes (sandbanks, outer slabs) so mobile GPU skips rasterizing Pass 2
                    output.positionCS = float4(0.0, 0.0, 0.0, 1.0);
                    return output;
                }
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                // Extrude vertices outward along world normals
                posWS += normWS * _OutlineWidth;
                output.positionCS = TransformWorldToHClip(posWS);
                return output;
            }

            half4 fragOutline(Varyings input) : SV_Target
            {
                return half4(_OutlineColor.rgb, 1.0);
            }
            ENDHLSL
        }

        // ==========================================
        // PASS 3: ShadowCaster - Cast crisp shadows onto river & sandbanks
        // ==========================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _ShadowTint;
                float4 _MainTex_ST;
                float _UseTexture;
                float _ShadowThreshold;
                float _ShadowSmoothness;
                float _CastShadowStrength;
                float _CastShadowSoftness;
                float4 _OutlineColor;
                float _OutlineWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vertShadow(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = posCS;
                return output;
            }

            half4 fragShadow(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}