// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Shared sky values from RBI Daylight and RBI Weather, and the cloud layer the sky draws and other shaders use
// for moving cloud shadows (so the shadows on the ground match the clouds overhead).
#ifndef RBI_ATMOS_SKY_INCLUDED
#define RBI_ATMOS_SKY_INCLUDED

float4 _Udon_RBISunDir;      // xyz towards the sun, w elevation in degrees
float4 _Udon_RBISunColour;
float _Udon_RBISunlight, _Udon_RBIDaylight, _Udon_RBIGolden;
float _Udon_RBIClouds, _Udon_RBIWind, _Udon_RBIRain, _Udon_RBIFlash, _Udon_RBIFog;

float rbis_hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

float rbis_noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(rbis_hash(i), rbis_hash(i + float2(1, 0)), f.x), lerp(rbis_hash(i + float2(0, 1)), rbis_hash(i + float2(1, 1)), f.x), f.y);
}

float rbis_fbm(float2 p)
{
    float v = 0, a = 0.5;
    [unroll] for (int i = 0; i < 5; i++) { v += a * rbis_noise(p); p = p * 2.07 + 13.1; a *= 0.5; }
    return v;
}

// Cloud cover is the weather's cloud amount unless no weather is running (then the fallback).
float rbis_cover(float fallback) { return max(_Udon_RBIClouds, fallback); }

// Cloud density at a point on the cloud layer (world xz in metres / scale). Drifts with the wind.
float rbis_cloud(float2 xz, float scale, float cover)
{
    float2 drift = float2(1.0, 0.35) * _Time.y * (0.004 + 0.02 * _Udon_RBIWind);
    float n = rbis_fbm(xz / scale + drift);
    float thresh = lerp(0.78, 0.25, saturate(cover));
    return saturate((n - thresh) / 0.22);
}

// How much a point on the ground is shaded by the cloud above it (looking up towards the sun).
float rbis_cloudShadow(float3 worldPos, float height, float scale, float cover, float strength)
{
    float3 s = normalize(_Udon_RBISunDir.xyz + float3(0, 0.0001, 0));
    float t = (height - worldPos.y) / max(s.y, 0.05);
    float2 xz = worldPos.xz + s.xz * t;
    return 1.0 - rbis_cloud(xz, scale, cover) * strength;
}
#endif
