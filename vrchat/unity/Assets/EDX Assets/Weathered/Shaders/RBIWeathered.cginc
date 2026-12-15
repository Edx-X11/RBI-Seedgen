// RBI Weathered, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Shared helpers: hashed value noise, fbm, the Age that every layer reads, and the RBI Atmos wetness hook.
#ifndef RBI_WEATHERED_INCLUDED
#define RBI_WEATHERED_INCLUDED

// Set by RBI Age Controller (shifts every weathered material older or newer at once) and RBI Atmos (rain).
float _Udon_RBIAgeShift;
float _Udon_RBIWetness;

float rbiw_hash(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float rbiw_noise(float3 x)
{
    float3 i = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(rbiw_hash(i), rbiw_hash(i + float3(1, 0, 0)), f.x),
                     lerp(rbiw_hash(i + float3(0, 1, 0)), rbiw_hash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(rbiw_hash(i + float3(0, 0, 1)), rbiw_hash(i + float3(1, 0, 1)), f.x),
                     lerp(rbiw_hash(i + float3(0, 1, 1)), rbiw_hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

// Four octaves: enough for chips and stains, cheap enough for Quest.
float rbiw_fbm(float3 p)
{
    float v = 0.0, a = 0.5;
    [unroll] for (int o = 0; o < 4; o++) { v += a * rbiw_noise(p); p = p * 2.03 + 11.7; a *= 0.5; }
    return v / 0.9375;
}

// The material's own age, moved by the world's controller when the material follows it. Matches WeatheredRules.Age.
float rbiw_age(float age, float follow)
{
    return saturate(age + _Udon_RBIAgeShift * follow);
}

// How much of a layer shows at this age: nothing until 'start', all of it by 'full'. Matches WeatheredRules.Coverage.
float rbiw_coverage(float age, float start, float full)
{
    return smoothstep(start, max(full, start + 0.001), age);
}

// A mask that grows as coverage goes up: noise above (1 - coverage) is "worn". soft keeps edges from aliasing.
float rbiw_reveal(float n, float coverage, float soft)
{
    return smoothstep(1.0 - coverage - soft, 1.0 - coverage + soft, n);
}

// A different pattern for each copy, from where the object stands (static-batched objects already differ).
float3 rbiw_place(float on)
{
    float3 t = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    return floor(t * 2.0) * 0.37 * on;
}

float rbiw_wet(float useAtmos, float own)
{
    return saturate(lerp(own, max(own, _Udon_RBIWetness), useAtmos));
}

// Darker and glossier when wet (porous things darken most).
void rbiw_wetten(inout float3 albedo, inout float smooth, float wet, float porous)
{
    albedo *= lerp(1.0, 0.55, wet * porous);
    smooth = lerp(smooth, 0.9, wet * 0.8);
}
#endif
