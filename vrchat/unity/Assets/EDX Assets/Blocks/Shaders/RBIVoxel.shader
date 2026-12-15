// RBI Blocks & Cel, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Solid blocks (and leaves) from the block atlas: crisp pixels, soft corner shading baked by the mesher, cel bands
// or smooth light, and glowing lamp blocks. Works with lightmaps and light probes.
Shader "RBI/Blocks/Voxel"
{
    Properties
    {
        _Atlas ("Block atlas", 2D) = "white" {}
        _AtlasColumns ("Atlas columns", Float) = 8
        _AtlasRows ("Atlas rows", Float) = 4
        _TilePixels ("Pixels per tile", Float) = 16
        _AO ("Corner shading", Range(0, 1)) = 0.7
        [HDR] _GlowColour ("Lamp glow", Color) = (2.4, 1.9, 1.1, 1)
        [IntRange] _Bands ("Light bands (0 = smooth)", Range(0, 6)) = 3
        _Softness ("Band edge softness", Range(0, 1)) = 0.1
        _ShadowTint ("Shadow tint", Color) = (0.36, 0.22, 0.34, 1)
        _ShadowStrength ("Shadow tint strength", Range(0, 1)) = 0.5
        [Toggle] _CelBaked ("Snap baked light too", Float) = 1
        _HighlightSize ("Highlight size", Range(0, 1)) = 0.2
        _HighlightStrength ("Highlight strength", Range(0, 2)) = 0
        _Cutoff ("Leaf cutout", Range(0, 1)) = 0.5
        [Header(Weather)]
        [Toggle] _UseAtmos ("Snow on tops and wet with RBI Atmos", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "VRCFallback"="Standard" }
        CGPROGRAM
        #pragma surface surf Cel fullforwardshadows addshadow vertex:vert
        #pragma target 3.0
        #include "RBICel.cginc"
        #include "RBIVoxel.cginc"

        float _AO, _Cutoff, _UseAtmos;
        float4 _GlowColour;
        float _Udon_RBISnow, _Udon_RBIWetness;

        struct Input { float2 face; float3 data; float4 color : COLOR; float3 worldNormal; INTERNAL_DATA };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.face = v.texcoord.xy;
            o.data = v.texcoord2.xyz;
        }

        void surf(Input IN, inout SurfaceOutputCel o)
        {
            float4 c = rbiv_tile(IN.data.x, IN.face, 0);
            clip(c.a - _Cutoff);
            float3 albedo = c.rgb;
            // Atmos: snow settles on upward faces, rain darkens.
            float up = saturate(WorldNormalVector(IN, float3(0, 0, 1)).y);
            float snow = _UseAtmos * saturate(_Udon_RBISnow) * step(0.9, up);
            albedo = lerp(albedo, float3(0.93, 0.94, 0.97), snow * 0.9);
            albedo *= 1.0 - _UseAtmos * saturate(_Udon_RBIWetness) * 0.3 * (1.0 - snow);
            float shade = lerp(1.0, IN.color.r, _AO);
            o.Albedo = albedo;
            o.Occlusion = shade;
            o.Normal = float3(0, 0, 1);
            o.Specular = _UseAtmos * saturate(_Udon_RBIWetness);
            o.Alpha = 1;
            o.Emission = IN.data.z * c.rgb * _GlowColour.rgb;
        }
        ENDCG
    }
    FallBack "Legacy Shaders/Transparent/Cutout/Diffuse"
}
