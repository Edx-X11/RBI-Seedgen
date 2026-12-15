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
        _Density ("Streaks around the cylinder", Float) = 70
        _FlakeSize ("Snowflake size", Range(0.05, 0.5)) = 0.18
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

            float _Rain, _Snow, _Wind, _Neon, _Flash, _RainSpeed, _SnowSpeed, _Density, _FadeTop, _FlakeSize;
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
            // Rain: thin streaks. `amount` decides how many columns have a drop at all, so drizzle is sparse and a storm
            // is full, instead of every column streaking at every strength.
            float streaks(float2 uv, float worldY, float layer, float speed, float amount)
            {
                float cols = _Density * (1.0 + layer);
                float u = uv.x * cols;
                float col = floor(u);
                float rnd = hash11(col + layer * 101.0);
                if (rnd > 0.12 + 0.6 * amount) return 0;
                float rnd2 = hash11(col * 1.7 + 9.0 + layer * 37.0);
                float fall = worldY * 0.35 + _Time.y * speed * (0.8 + 0.4 * rnd2) + rnd2 * 17.0;
                float along = frac(fall * (0.6 + rnd2 * 0.3));
                float body = smoothstep(0.05, 0.0, abs(frac(u) - 0.5));
                float len = 0.22 + 0.12 * rnd2;
                return body * smoothstep(0.0, len * 0.3, along) * smoothstep(len, len * 0.6, along);
            }

            // Snow: round flakes, each in its own cell, falling slowly and swaying side to side, the nearest layer the
            // fewest and biggest. Cells are about square on the cylinder (rows ~ columns x height / circumference).
            float flakes(float2 uv, float worldY, float layer, float amount)
            {
                float cols = _Density * 0.35 * (1.0 + layer * 1.5);
                float rows = cols * 0.55;
                float2 g = float2(uv.x * cols, uv.y * rows + worldY * 0.3 + _Time.y * _SnowSpeed * rows * 0.04);
                float2 cell = floor(g), f = frac(g) - 0.5;
                float rnd = hash11(cell.x * 13.1 + cell.y * 71.7 + layer * 5.3);
                if (rnd > 0.15 + 0.7 * amount) return 0;
                float2 at = float2(hash11(rnd * 91.0) - 0.5, hash11(rnd * 53.0) - 0.5) * 0.6;
                at.x += sin(_Time.y * (0.8 + rnd) + rnd * 6.28) * 0.18;   // sway
                float size = _FlakeSize * (0.6 + 0.6 * hash11(rnd * 17.0)) * lerp(0.6, 1.0, layer);
                float d = length(f - at);
                return smoothstep(size, size * 0.35, d);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                uv.x += uv.y * _Wind * 0.12;   // wind slants the fall
                float edge = smoothstep(0.0, _FadeTop, uv.y) * smoothstep(1.0, 1.0 - _FadeTop, uv.y);
                float nearness = 1.0 - i.layer;

                float r = _Rain > 0.001 ? streaks(uv, -i.wpos.y, i.layer, _RainSpeed, _Rain) * (0.5 + 0.5 * _Rain) : 0;
                float s = _Snow > 0.001 ? flakes(float2(i.uv.x + uv.y * _Wind * 0.05, i.uv.y), -i.wpos.y, i.layer, _Snow) : 0;

                float3 rainCol = lerp(_RainColour.rgb, lerp(_NeonA.rgb, _NeonB.rgb, frac(uv.x * 7.0)), _Neon);
                float3 c = rainCol * r + _SnowColour.rgb * s;
                c += _Flash * 0.8;
                float a = saturate((r * 0.3 + s * 0.85) * edge * (0.4 + 0.6 * nearness));
                fixed4 o = fixed4(c / max(0.001, r + s), a);
                UNITY_APPLY_FOG(i.fogCoord, o);
                return o;
            }
            ENDCG
        }
    }
    Fallback Off
}
