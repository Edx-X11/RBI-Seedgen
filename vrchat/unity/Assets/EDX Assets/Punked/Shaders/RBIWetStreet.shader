// RBI Punked, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Rain-soaked street: asphalt (or paving) that gets darker and mirror-like as it gets wet, with puddles that pick up
// the neon and windows around it as long, stretched reflections (the way a wet road at night looks). Rain rings ripple
// across the puddles. Wetness and rain come from RBI Atmos (_Udon_RBIWetness / _Udon_RBIRain), or the sliders here.
// Reflections use the scene's reflection probes: put a box-projected probe over the street for the best result.
Shader "RBI/Punked/Wet Street"
{
    Properties
    {
        _MainTex ("Albedo (asphalt, paving)", 2D) = "gray" {}
        [Normal] _BumpMap ("Normal map", 2D) = "bump" {}
        _Colour ("Tint", Color) = (0.32, 0.32, 0.34, 1)
        _Wet ("Wetness (without Atmos)", Range(0, 1)) = 0.8
        _RainAmount ("Rain (without Atmos)", Range(0, 1)) = 0.5
        [Toggle] _UseAtmos ("Use RBI Atmos weather", Float) = 1
        _Puddles ("Puddles", Range(0, 1)) = 0.55
        _PuddleScale ("Puddle size", Float) = 0.25
        _Stretch ("Reflection streaks (wet-road stretch)", Range(0, 1)) = 0.65
        _RippleScale ("Ripple size", Float) = 2.5
        _Lines ("Road paint", 2D) = "black" {}
        _LineColour ("Road paint colour", Color) = (0.9, 0.85, 0.6, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5   // the Standard lighting plus this Input needs more than 3.0's 10 interpolators
        #include "RBIPunked.cginc"

        sampler2D _MainTex, _BumpMap, _Lines;
        float4 _Colour, _LineColour;
        float _Wet, _RainAmount, _UseAtmos, _Puddles, _PuddleScale, _Stretch, _RippleScale;

        struct Input { float2 uv_MainTex; float2 uv_Lines; float3 worldPos; float3 worldNormal; float3 viewDir; INTERNAL_DATA };

        float2 ripple(float2 p, float rain)
        {
            float2 cell = floor(p), f = frac(p) - 0.5;
            float2 off = rbiHash22(cell) - 0.5;
            float ph = frac(_Time.y * 1.4 + rbiHash21(cell) * 7.0);
            float2 dv = f - off * 0.6;
            float d = length(dv);
            float ring = sin((d - ph * 0.5) * 45.0) * smoothstep(0.5 * ph + 0.06, 0.5 * ph, d) * (1.0 - ph);
            return normalize(dv + 1e-4) * ring * rain;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float wet = _UseAtmos > 0.5 ? max(_Udon_RBIWetness, 0.0) : _Wet;
            float rain = _UseAtmos > 0.5 ? _Udon_RBIRain : _RainAmount;
            float4 c = tex2D(_MainTex, IN.uv_MainTex) * _Colour;
            float paint = tex2D(_Lines, IN.uv_Lines).r;
            c.rgb = lerp(c.rgb, _LineColour.rgb, paint);
            float3 n = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));

            float mask = rbiNoise(IN.worldPos.xz * _PuddleScale) * 0.65 + rbiNoise(IN.worldPos.xz * _PuddleScale * 3.7) * 0.35;
            float puddle = smoothstep(1.0 - _Puddles * wet, 1.0 - _Puddles * wet + 0.06, mask);

            // the wet-road look: the surface tilts toward you along the view, stretching reflections into streaks
            float3 v = normalize(IN.viewDir);
            float2 stretch = float2(0, _Stretch * wet * 0.35);
            float2 rip = ripple(IN.worldPos.xz * _RippleScale, rain * puddle);
            n = normalize(lerp(n, float3(0, 0, 1), saturate(puddle + wet * 0.5)) + float3(rip + stretch * (1.0 - puddle) * (rbiNoise(IN.worldPos.xz * 9.0) - 0.5), 0));

            c.rgb *= lerp(1.0, 0.45, wet * (1.0 - paint * 0.5));
            o.Albedo = c.rgb * (1.0 - puddle * 0.7);
            o.Normal = n;
            o.Metallic = 0;
            o.Smoothness = lerp(0.18, 0.82, wet) * (1.0 - puddle) + 0.98 * puddle;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Standard"
}
