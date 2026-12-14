// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// A standard-lit surface that gets wet with the weather: darker and glossier as _Udon_RBIWetness rises (set by RBI
// Weather), puddles in the low spots of a noise mask, rain ripples in the puddles while it rains, and snow settling on
// upward faces when it snows. Use it on ground, roofs, pavements and walls.
Shader "RBI/Atmos/Wet Surface"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Normal map", 2D) = "bump" {}
        _Glossiness ("Smoothness (dry)", Range(0,1)) = 0.25
        _Metallic ("Metallic", Range(0,1)) = 0
        _Puddles ("Puddle amount", Range(0,1)) = 0.5
        _PuddleScale ("Puddle size (world)", Float) = 0.35
        _RippleScale ("Ripple size (world)", Float) = 3
        _SnowColour ("Snow colour", Color) = (0.95, 0.97, 1, 1)
        [Toggle] _Override ("Preview without RBI Weather", Float) = 0
        _PreviewWet ("Preview wetness", Range(0,1)) = 0.8
        _PreviewRain ("Preview rain", Range(0,1)) = 0.6
        _PreviewSnow ("Preview snow", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex, _BumpMap;
        float4 _Color, _SnowColour;
        float _Glossiness, _Metallic, _Puddles, _PuddleScale, _RippleScale;
        float _Override, _PreviewWet, _PreviewRain, _PreviewSnow;
        float _Udon_RBIWetness, _Udon_RBIRain, _Udon_RBISnow;

        struct Input { float2 uv_MainTex; float3 worldPos; float3 worldNormal; INTERNAL_DATA };

        float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        float vnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x), lerp(hash(i + float2(0,1)), hash(i + float2(1,1)), f.x), f.y);
        }

        // Rain rings: a grid of cells, each with a ring that grows and fades at its own time.
        float3 ripples(float2 p, float rain)
        {
            float2 cell = floor(p), f = frac(p) - 0.5;
            float2 n = 0;
            float t = _Time.y * 1.6 + hash(cell) * 10.0;
            float ph = frac(t);
            float2 off = float2(hash(cell + 3.1), hash(cell + 7.7)) - 0.5;
            float d = length(f - off * 0.6);
            float ring = sin((d - ph * 0.5) * 40.0) * smoothstep(0.5 * ph + 0.05, 0.5 * ph, d) * (1.0 - ph);
            n = normalize(f - off * 0.6 + 1e-4) * ring * rain;
            return float3(n * 0.6, 1);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float wet = _Override > 0.5 ? _PreviewWet : _Udon_RBIWetness;
            float rain = _Override > 0.5 ? _PreviewRain : _Udon_RBIRain;
            float snow = _Override > 0.5 ? _PreviewSnow : _Udon_RBISnow;

            float4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            float3 n = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            float3 wn = WorldNormalVector(IN, float3(0,0,1));
            float up = saturate(wn.y);

            // puddles gather on flat, upward ground in the low parts of the noise
            float mask = vnoise(IN.worldPos.xz * _PuddleScale) * 0.7 + vnoise(IN.worldPos.xz * _PuddleScale * 3.1) * 0.3;
            float puddle = smoothstep(1.0 - _Puddles * wet, 1.0 - _Puddles * wet + 0.08, mask) * smoothstep(0.85, 0.97, up);

            float damp = wet * (0.6 + 0.4 * up);
            c.rgb *= lerp(1.0, 0.55, damp);                  // wet things look darker
            float smooth = lerp(_Glossiness, 0.85, damp);
            smooth = lerp(smooth, 0.97, puddle);

            float3 rip = ripples(IN.worldPos.xz * _RippleScale, rain * puddle);
            n = normalize(lerp(n, float3(0,0,1), puddle * 0.85) + float3(rip.xy, 0));

            float settle = smoothstep(0.55, 0.9, up) * snow;   // snow lies on upward faces
            c.rgb = lerp(c.rgb, _SnowColour.rgb, settle);
            smooth = lerp(smooth, 0.3, settle);

            o.Albedo = c.rgb;
            o.Normal = n;
            o.Metallic = _Metallic * (1.0 - settle);
            o.Smoothness = smooth;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Standard"
}
