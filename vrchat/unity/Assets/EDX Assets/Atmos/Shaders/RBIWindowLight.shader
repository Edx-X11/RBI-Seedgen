// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// The patch of sunlight a window throws across the floor and walls, moving through the day with RBI Daylight: long
// and golden in the evening, gone at night, dimmed by cloud, broken by the bars between panes, with rain running
// down it while it rains and dust drifting in the beam. Drawn as an overlay on copies of the floor and walls the
// tool makes, so it works in fully baked rooms (no realtime light or shadow needed). Matches WindowLightRules (tested).
Shader "RBI/Atmos/Window Light"
{
    Properties
    {
        _Strength ("Strength", Range(0, 4)) = 1.4
        _Tint ("Tint", Color) = (1, 0.92, 0.8, 1)
        _Soft ("Edge softness", Range(0.001, 0.3)) = 0.04
        [IntRange] _PanesX ("Panes across", Range(1, 8)) = 2
        [IntRange] _PanesY ("Panes up", Range(1, 8)) = 2
        _Bar ("Bar width", Range(0, 0.3)) = 0.06
        _Dust ("Dust in the light", Range(0, 1)) = 0.3
        _RainShadow ("Rain running down the light", Range(0, 1)) = 0.6
        _WinCentre ("Window centre (set by the tool)", Vector) = (0, 1.5, 0, 0)
        _WinRight ("Window half-width vector", Vector) = (0.6, 0, 0, 0)
        _WinUp ("Window half-height vector", Vector) = (0, 0.7, 0, 0)
        [Header(Without RBI Daylight)]
        _ManualSun ("Sun direction", Vector) = (0.4, 0.5, -0.7, 0)
    }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Transparent" "IgnoreProjector"="True" "VRCFallback"="Hidden" }
        Blend One One
        ZWrite Off
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "RBIAtmosSky.cginc"
            float4 _Tint, _WinCentre, _WinRight, _WinUp, _ManualSun;
            float _Strength, _Soft, _PanesX, _PanesY, _Bar, _Dust, _RainShadow;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 wn : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wn = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            float bars(float x)
            {
                float f = frac(x), d = min(f, 1.0 - f);
                return saturate((d - _Bar * 0.5) / _Soft + 0.5);
            }
            fixed4 frag(v2f i) : SV_Target
            {
                bool driven = dot(_Udon_RBISunDir.xyz, _Udon_RBISunDir.xyz) > 0.01;
                float3 L = normalize(driven ? _Udon_RBISunDir.xyz : _ManualSun.xyz);
                float sunlight = driven ? _Udon_RBISunlight : 1.0;
                float3 sunCol = driven ? _Udon_RBISunColour.rgb : 1.0;
                float3 r = _WinRight.xyz, u = _WinUp.xyz, c = _WinCentre.xyz;
                float3 n = cross(r, u);
                float denom = dot(L, n);
                float t = dot(c - i.wp, n) / (abs(denom) < 1e-6 ? 1e-6 : denom);
                float3 h = i.wp + L * t - c;
                float hu = dot(h, r) / max(dot(r, r), 1e-8), hv = dot(h, u) / max(dot(u, u), 1e-8);
                float inside = saturate(min(1.0 - abs(hu), 1.0 - abs(hv)) / _Soft) * step(0.0, t) * step(1e-6, abs(denom));
                float lit = inside * bars((hu * 0.5 + 0.5) * _PanesX) * bars((hv * 0.5 + 0.5) * _PanesY);
                // Light only lands on surfaces facing the sun.
                lit *= saturate(dot(normalize(i.wn), L) * 3.0);
                // Rain on the glass: streaks running down the patch.
                float col = floor((hu * 0.5 + 0.5) * 40.0);
                float run = frac((hv * 0.5 + 0.5) * 3.0 + _Time.y * (0.3 + rbis_hash(float2(col, 3)) * 0.4) + rbis_hash(float2(col, 9)));
                float streak = step(0.6, rbis_hash(float2(col, 1))) * smoothstep(0.0, 0.08, run) * smoothstep(0.5, 0.1, run);
                lit *= 1.0 - streak * _RainShadow * saturate(_Udon_RBIRain * 1.5);
                // Dust motes twinkling in the patch.
                float dust = step(0.985, rbis_hash(floor(i.wp.xz * 60.0 + _Time.y * 0.3))) * _Dust;
                float3 o = _Tint.rgb * sunCol * sunlight * _Strength * lit * (1.0 + dust * 2.0);
                return fixed4(o, 1);
            }
            ENDCG
        }
    }
}
