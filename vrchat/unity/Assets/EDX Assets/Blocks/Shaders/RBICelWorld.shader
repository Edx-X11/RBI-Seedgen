// RBI Blocks & Cel, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Cel shading for whole worlds: lights and baked lightmaps snap into a few bands, shadows keep their colour (tinted
// Night plum by default rather than going grey), with a crisp highlight and a rim of light on edges. Works with
// realtime lights, shadows, lightmaps and light probes. For outlines use "RBI/Blocks/Cel Outlined".
Shader "RBI/Blocks/Cel World"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal map (optional)", 2D) = "bump" {}
        _EmissionMap ("Glow map", 2D) = "black" {}
        [HDR] _EmissionColor ("Glow colour", Color) = (0, 0, 0, 1)
        [Header(Cel)]
        [IntRange] _Bands ("Light bands", Range(1, 6)) = 2
        _Softness ("Band edge softness", Range(0, 1)) = 0.15
        _ShadowTint ("Shadow tint", Color) = (0.36, 0.22, 0.34, 1)
        _ShadowStrength ("Shadow tint strength", Range(0, 1)) = 0.7
        [Toggle] _CelBaked ("Snap baked light and probes too", Float) = 1
        _HighlightSize ("Highlight size", Range(0, 1)) = 0.3
        _HighlightStrength ("Highlight strength", Range(0, 2)) = 0.6
        _Shine ("Shine (how much takes the highlight)", Range(0, 1)) = 0.5
        _RimColour ("Rim light", Color) = (0.95, 0.75, 0.8, 1)
        _Rim ("Rim strength", Range(0, 1)) = 0.25
        _Cutoff ("Cutout (alpha)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "VRCFallback"="Toon" }
        CGPROGRAM
        #pragma surface surf Cel fullforwardshadows addshadow
        #pragma target 3.0
        #pragma multi_compile_instancing
        #include "RBICel.cginc"

        sampler2D _MainTex, _BumpMap, _EmissionMap;
        float4 _Color, _EmissionColor, _RimColour;
        float _Shine, _Rim, _Cutoff;

        struct Input { float2 uv_MainTex; float2 uv_BumpMap; float3 viewDir; };

        void surf(Input IN, inout SurfaceOutputCel o)
        {
            float4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            clip(c.a - _Cutoff);
            o.Albedo = c.rgb;
            o.Alpha = 1;
            o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_BumpMap));
            o.Specular = _Shine;
            o.Occlusion = 1;
            half rim = pow(1.0 - saturate(dot(normalize(IN.viewDir), o.Normal)), 4.0);
            o.Emission = tex2D(_EmissionMap, IN.uv_MainTex).rgb * _EmissionColor.rgb + step(0.5, rim) * _Rim * _RimColour.rgb * c.rgb;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
