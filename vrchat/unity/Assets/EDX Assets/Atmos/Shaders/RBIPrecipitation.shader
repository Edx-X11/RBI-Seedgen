// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Minecraft-style rain and snow: drawn on a few nested open cylinders that follow the player's head (made by the
// builder). Each layer scrolls streaks (rain) or flakes (snow) down its wall, slanted by the wind; the inner layers are
// closer and sharper. Driven by RBI Weather through _Rain, _Snow, _Wind, _Neon and _Flash (0 to 1). No grab pass;
// Quest friendly (one texture-free pass, additive-ish alpha).
Shader "RBI/Atmos/Precipitation"
{
    Properties
    {
        _Rain ("Rain", Range(0,1)) = 0.7
        _Snow ("Snow", Range(0,1)) = 0
        _Wind ("Wind", Range(0,1)) = 0.3
        _Neon ("Neon rain (city light in the drops)", Range(0,1)) = 0
        _Flash ("Lightning flash", Range(0,1)) = 0
        _RainColour ("Rain colour", Color) = (0.72, 0.78, 0.86, 1)
        _NeonA ("Neon colour A", Color) = (1.0, 0.25, 0.75, 1)
        _NeonB ("Neon colour B", Color) = (0.2, 0.85, 1.0, 1)
        _SnowColour ("Snow colour", Color) = (1, 1, 1, 1)
        _RainSpeed ("Rain fall speed", Float) = 9
        _SnowSpeed ("Snow fall speed", Float) = 0.9
        _Density ("Streaks around the cylinder", Float) = 90
        _FadeTop ("Fade near top and bottom", Range(0.01,0.5)) = 0.25
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            float _Rain, _Snow, _Wind, _Neon, _Flash, _RainSpeed, _SnowSpeed, _Density, _FadeTop;
            float4 _RainColour, _NeonA, _NeonB, _SnowColour;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 colour : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float layer : TEXCOORD1; float3 wpos : TEXCOORD2; UNITY_FOG_COORDS(3) UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.layer = v.colour.r;   // 0 = nearest layer, 1 = furthest (set by the builder)
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float hash11(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            // One sheet of falling marks. u goes round the cylinder, v up it. World height keeps the pattern still when you
            // move up and down; only falling moves it.
            float marks(float2 uv, float worldY, float layer, float speed, float len, float width, float density, float wobble)
            {
                float cols = density * (1.0 + layer);
                float u = uv.x * cols;
                float col = floor(u);
                float rnd = hash11(col + layer * 101.0);
                float fall = worldY * 0.35 + _Time.y * speed * (0.8 + 0.4 * rnd) + rnd * 17.0;
                float local = frac(u) - 0.5 + sin(_Time.y * 1.3 + rnd * 6.28) * wobble;
                float along = frac(fall * (0.6 + rnd * 0.3));
                float body = smoothstep(width, 0.0, abs(local));
                float streak = smoothstep(0.0, len * 0.3, along) * smoothstep(len, len * 0.6, along);
                return body * streak * step(0.35, rnd + 0.25);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                uv.x += uv.y * _Wind * 0.12;   // wind slants the fall
                float edge = smoothstep(0.0, _FadeTop, uv.y) * smoothstep(1.0, 1.0 - _FadeTop, uv.y);
                float nearness = 1.0 - i.layer;

                float r = marks(uv, -i.wpos.y, i.layer, _RainSpeed, 0.35, 0.06, _Density, 0.0) * _Rain;
                float s = marks(uv * float2(0.5, 1.5), -i.wpos.y * 0.4, i.layer, _SnowSpeed, 0.08, 0.22, _Density * 0.6, 0.15) * _Snow;

                float3 rainCol = lerp(_RainColour.rgb, lerp(_NeonA.rgb, _NeonB.rgb, frac(uv.x * 7.0)), _Neon);
                float3 c = rainCol * r + _SnowColour.rgb * s;
                c += _Flash * 0.8;
                float a = saturate((r * 0.45 + s * 0.9) * edge * (0.45 + 0.55 * nearness));
                fixed4 o = fixed4(c / max(0.001, r + s), a);
                UNITY_APPLY_FOG(i.fogCoord, o);
                return o;
            }
            ENDCG
        }
    }
    Fallback Off
}
