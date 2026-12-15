// RBI Punked, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Small helpers the Punked shaders share: hashes, value noise, a glitch band and the Atmos wetness hook.
#ifndef RBI_PUNKED_INCLUDED
#define RBI_PUNKED_INCLUDED

float rbiHash11(float p) { p = frac(p * 0.1031); p *= p + 33.33; p *= p + p; return frac(p); }
float rbiHash21(float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float2 rbiHash22(float2 p) { float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.xx + q.yz) * q.zy); }

float rbiNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(rbiHash21(i), rbiHash21(i + float2(1, 0)), f.x), lerp(rbiHash21(i + float2(0, 1)), rbiHash21(i + float2(1, 1)), f.x), f.y);
}

// Horizontal tearing: every now and then a thin band of the image slides sideways. Returns the u offset for height v.
float rbiGlitch(float v, float t, float amount)
{
    float slot = floor(t * 7.0);
    float on = step(1.0 - amount * 0.35, rbiHash11(slot));          // most moments: nothing
    float band = step(abs(v - rbiHash11(slot + 3.1)), 0.04 + 0.08 * rbiHash11(slot + 9.7));
    return on * band * (rbiHash11(slot + 5.3) - 0.5) * 0.25;
}

// RBI Atmos sets this every frame (0 dry to 1 soaked). Without Atmos it stays 0 unless the material overrides it.
float _Udon_RBIWetness;
float _Udon_RBIRain;
float _Udon_RBILitShare, _Udon_RBILitClock;   // set by RBI City Clock when there is one

#endif
