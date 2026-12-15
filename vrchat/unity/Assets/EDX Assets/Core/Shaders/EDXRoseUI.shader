// E_DX Rose UI, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// One shader for world-space UI Images (it also works in screen-space canvases):
//   Panel mode: a rounded rectangle with a border and a soft outer glow, sized from the Image itself,
//               so one material fits panels and buttons of any size.
//   Ring mode:  a ring that fills clockwise from the top (progress, countdowns, timers).
//   Scanlines:  optional moving CRT lines and a dark edge, for terminals and screens.
// The Image's colour is the fill colour, so buttons still tint on hover and press. Masks and RectMask2D work.
// Cheap enough for Quest: no textures needed, no extra passes.
//
// Values come from the material, so use one material per look (EDXUIKit makes and reuses them). A ring's fill
// is a material value: give each ring its own material and set it from Udon with material.SetFloat("_Fill", 0.42f).
Shader "E_DX/Rose UI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Shape)]
        [Enum(Panel,0,Ring,1)] _Mode ("Mode", Float) = 0
        _Radius ("Corner radius (share of height)", Range(0, 0.5)) = 0.18
        _Border ("Border width (share of height)", Range(0, 0.25)) = 0.02
        _BorderColor ("Border colour", Color) = (0.906, 0.639, 0.678, 1)
        _Glow ("Glow strength", Range(0, 1)) = 0
        _GlowColor ("Glow colour", Color) = (0.906, 0.639, 0.678, 1)
        _GlowSize ("Glow size (share of height)", Range(0, 0.5)) = 0.08

        [Header(Ring)]
        _Fill ("Ring fill", Range(0, 1)) = 0.5
        _Thickness ("Ring thickness (share of radius)", Range(0.02, 1)) = 0.18
        _TrackColor ("Ring track colour", Color) = (0.2, 0.1, 0.15, 1)

        [Header(Screen)]
        _Scanlines ("Scanlines", Range(0, 1)) = 0
        _ScanDensity ("Scanline density", Float) = 220
        _ScanSpeed ("Scanline speed", Float) = 1.5
        _Vignette ("Dark edges", Range(0, 1)) = 0

        // Unity UI masking
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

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
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 worldPos : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color, _BorderColor, _GlowColor, _TrackColor;
            float4 _ClipRect;
            float _Mode, _Radius, _Border, _Glow, _GlowSize;
            float _Fill, _Thickness;
            float _Scanlines, _ScanDensity, _ScanSpeed, _Vignette;

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPos = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            // Signed distance to a rounded box centred on 0 (negative inside)
            float roundedBox(float2 p, float2 halfSize, float r)
            {
                float2 q = abs(p) - halfSize + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 fill = tex2D(_MainTex, i.uv) * i.color;

                // The Image's aspect ratio from how fast the UVs change across the screen, so one material
                // fits every size. Units below are "shares of the Image's height".
                // The Image's width:height from how its canvas position changes with its UVs. Exact from any angle
                // (screen-space fwidth alone misjudges it when the board is seen at a slant, which shrank and shifted
                // panels away from their text). Images are axis-aligned on their canvas: u runs along x, v along y.
                float2 uvx = ddx(i.uv), uvy = ddy(i.uv);
                float2 px = ddx(i.worldPos.xy), py = ddy(i.worldPos.xy);
                float det = uvx.x * uvy.y - uvy.x * uvx.y;
                float aspect;
                if (abs(det) > 1e-12)
                {
                    float w = abs((px.x * uvy.y - py.x * uvx.y) / det);   // canvas units per 1 of u
                    float h = abs((uvx.x * py.y - uvy.x * px.y) / det);   // canvas units per 1 of v
                    aspect = w / max(h, 1e-6);
                }
                else
                {
                    float2 dx = fwidth(i.uv);
                    aspect = dx.y / max(dx.x, 1e-6);
                }
                float2 p = (i.uv - 0.5) * float2(aspect, 1.0);
                float aa = max(fwidth(p.y), 1e-5);   // one pixel, for smooth edges

                fixed4 col;
                if (_Mode < 0.5)
                {
                    // Panel: fills the whole Image, so it always sits exactly behind what's laid out on it. The glow is
                    // drawn just inside the edge.
                    float2 halfSize = float2(aspect * 0.5, 0.5);
                    float r = min(_Radius, min(halfSize.x, halfSize.y));
                    float d = roundedBox(p, halfSize, r);
                    float inside = 1.0 - smoothstep(-aa, aa, d);
                    float border = _Border > 0.0001 ? smoothstep(-_Border - aa, -_Border + aa, d) : 0.0;
                    col = lerp(fill, fixed4(_BorderColor.rgb, _BorderColor.a * fill.a), border);
                    col.a *= inside;
                    if (_Glow > 0.001)
                    {
                        float g = (1.0 - smoothstep(0.0, _GlowSize, -d)) * inside * _Glow;
                        col.rgb = lerp(col.rgb, _GlowColor.rgb, g * g * 0.6);
                    }
                }
                else
                {
                    // Ring, filling clockwise from 12 o'clock
                    float2 c = (i.uv - 0.5) * float2(aspect, 1.0);
                    float radius = 0.5 * min(aspect, 1.0);
                    float dist = length(c);
                    float width = radius * _Thickness;
                    float ring = (1.0 - smoothstep(radius - aa, radius + aa, dist)) * smoothstep(radius - width - aa, radius - width + aa, dist);
                    float angle = atan2(c.x, c.y);                          // 0 at the top, growing clockwise
                    float t = frac(angle / 6.2831853 + 1.0);
                    float amount = saturate(_Fill);
                    float edge = max(fwidth(t), 1e-4);
                    float filled = 1.0 - smoothstep(amount - edge, amount + edge, t);
                    if (amount >= 0.9999) filled = 1.0;
                    col = lerp(_TrackColor, fill, filled);
                    col.a *= ring;
                }

                if (_Scanlines > 0.001)
                {
                    float lines = 0.5 + 0.5 * sin((i.uv.y * _ScanDensity + _Time.y * _ScanSpeed) * 6.2831853);
                    col.rgb *= 1.0 - _Scanlines * 0.35 * lines;
                }
                if (_Vignette > 0.001)
                {
                    float2 v = i.uv - 0.5;
                    col.rgb *= 1.0 - _Vignette * smoothstep(0.25, 0.75, dot(v, v) * 2.0);
                }

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.worldPos.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif
                return col;
            }
            ENDCG
        }
    }
    Fallback "UI/Default"
}
