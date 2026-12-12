Shader "FloatMarket/TutorialSpotlight"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Dim Backdrop Color", Color) = (0.04, 0.03, 0.02, 0.68)
        _HoleRect ("Hole Rect (CenterUV.xy, HalfSizeUV.zw)", Vector) = (0.5, 0.5, 0.1, 0.1)
        _HoleRadius ("Hole Corner Radius (Height UV)", Range(0.001, 0.5)) = 0.08
        _Feather ("Edge Softness", Range(0.001, 0.05)) = 0.006
        _Aspect ("Viewport Aspect (Width/Height)", Float) = 0.5625
        _RingColor ("Highlight Ring Color", Color) = (1.0, 0.88, 0.36, 0.96)
        _RingWidth ("Highlight Ring Width", Range(0.0, 0.03)) = 0.0055
        _Pulse ("Pulse Amount (0..1)", Range(0.0, 1.0)) = 0.0
        _HasHole ("Has Hole Cutout (0 or 1)", Float) = 1.0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "TutorialSpotlight"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 uv       : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float4 _HoleRect;
            float _HoleRadius;
            float _Feather;
            float _Aspect;
            fixed4 _RingColor;
            float _RingWidth;
            float _Pulse;
            float _HasHole;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 dimCol = _Color * i.color;

                if (_HasHole < 0.5)
                {
                    return dimCol;
                }

                float aspect = max(0.1, _Aspect);
                float2 delta = float2((i.uv.x - _HoleRect.x) * aspect, i.uv.y - _HoleRect.y);
                float2 halfSize = float2(max(0.001, _HoleRect.z * aspect), max(0.001, _HoleRect.w));
                float r = clamp(_HoleRadius, 0.001, min(halfSize.x, halfSize.y));

                float2 q = abs(delta) - (halfSize - r);
                float sd = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;

                float feather = max(0.001, _Feather);
                float dimMask = smoothstep(-feather, feather, sd);

                float pulseHalf = _RingWidth * 0.5 + 0.0022 * _Pulse;
                float ringCenter = _RingWidth * 0.45;
                float ringDist = abs(sd - ringCenter);
                float ringAlpha = (1.0 - smoothstep(pulseHalf - feather * 0.45, pulseHalf + feather * 0.65, ringDist))
                                * _RingColor.a
                                * (0.72 + 0.28 * _Pulse);

                dimCol.a *= dimMask;
                fixed3 finalRgb = lerp(dimCol.rgb, _RingColor.rgb, saturate(ringAlpha));
                float finalAlpha = saturate(max(dimCol.a, ringAlpha));

                return fixed4(finalRgb, finalAlpha);
            }
            ENDCG
        }
    }
}
