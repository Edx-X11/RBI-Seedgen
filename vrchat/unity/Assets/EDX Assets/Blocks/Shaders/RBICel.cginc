// RBI Blocks & Cel, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Cel lighting for surface shaders: light snapped into bands with soft edges, shadows tinted (not grey), a sharp
// highlight, and baked lightmaps / light probes snapped the same way so baked worlds look drawn too.
// Band() matches VoxelRules.Band in C#, which is tested.
#ifndef RBI_CEL_INCLUDED
#define RBI_CEL_INCLUDED
#include "UnityPBSLighting.cginc"

float _Bands, _Softness, _ShadowStrength, _HighlightSize, _HighlightStrength, _CelBaked;
float4 _ShadowTint;

float rbic_band(float light, float bands, float softness)
{
    light = saturate(light);
    if (bands < 1) return light;
    float x = light * bands;
    float stp = floor(x);
    float f = x - stp;
    float s = max(softness, 0.0001) * 0.5;
    float e = saturate((f - (1.0 - s)) / s);
    e = e * e * (3.0 - 2.0 * e);
    return min(1.0, (stp + e) / bands);
}

struct SurfaceOutputCel
{
    fixed3 Albedo;
    fixed3 Normal;
    half3 Emission;
    half Specular;   // 0..1: how much this surface takes the cel highlight
    fixed Alpha;
    fixed Occlusion;
};

// Shadowed parts are the albedo pushed towards the shadow tint, so dark sides keep their colour (Night plum by default).
half3 rbic_shade(half3 albedo, half lit)
{
    half3 dark = albedo * lerp(1.0.xxx, _ShadowTint.rgb, _ShadowStrength);
    return lerp(dark, albedo, lit);
}

inline half4 LightingCel(SurfaceOutputCel s, half3 viewDir, UnityGI gi)
{
    half3 l = gi.light.dir;
    half ndl = dot(s.Normal, l) * 0.5 + 0.5;            // wrapped, so the terminator sits in a band, not at 90 degrees
    half bright = max(gi.light.color.r, max(gi.light.color.g, gi.light.color.b));
    half lit = rbic_band(ndl * saturate(bright * 4.0), _Bands, _Softness);
    half3 c = rbic_shade(s.Albedo, lit) * gi.light.color / max(bright, 0.001) * min(bright, 1.5);

    half3 h = normalize(l + viewDir);
    half spec = pow(saturate(dot(s.Normal, h)), lerp(400.0, 12.0, _HighlightSize));
    c += step(0.5, spec) * _HighlightStrength * s.Specular * gi.light.color * lit;

    // Ambient / baked light: snapped too, unless turned off.
    half3 ind = gi.indirect.diffuse * s.Occlusion;
    half indL = max(ind.r, max(ind.g, ind.b));
    half snapped = lerp(indL, rbic_band(indL, max(_Bands, 1) + 1, _Softness), _CelBaked);
    // Ambient in shade carries the shadow tint, so shadowed sides stay coloured, not grey.
    c += rbic_shade(s.Albedo, lit) * ind / max(indL, 0.0001) * snapped;
    return half4(c, s.Alpha);
}

inline void LightingCel_GI(SurfaceOutputCel s, UnityGIInput data, inout UnityGI gi)
{
    gi = UnityGlobalIllumination(data, s.Occlusion, s.Normal);
}
#endif
