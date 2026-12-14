// E_DX Studio, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Noise for the E_DX shaders, computed in the shader: no noise textures to import.
//   edxGradientNoise(p)  Perlin-style gradient noise (the same quintic fade as Perlin's improved noise), about -1 to 1
//   edxFbm(p, octaves)   up to 4 octaves of it, -1 to 1
//   edxWarp(p, amount)   p pushed around by noise, for curling smoke and water
// On the CPU, E_DX Udon Core's EDXNoise gives Perlin's own reference noise for scripts.
#ifndef EDX_NOISE_INCLUDED
#define EDX_NOISE_INCLUDED

// A random unit-ish gradient for each lattice point (Dave Hoskins' hash, no sin(), so it's stable on mobile GPUs)
float3 edxHash33(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return -1.0 + 2.0 * frac((p.xxy + p.yxx) * p.zyx);
}

float edxGradientNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float n000 = dot(edxHash33(i + float3(0, 0, 0)), f - float3(0, 0, 0));
    float n100 = dot(edxHash33(i + float3(1, 0, 0)), f - float3(1, 0, 0));
    float n010 = dot(edxHash33(i + float3(0, 1, 0)), f - float3(0, 1, 0));
    float n110 = dot(edxHash33(i + float3(1, 1, 0)), f - float3(1, 1, 0));
    float n001 = dot(edxHash33(i + float3(0, 0, 1)), f - float3(0, 0, 1));
    float n101 = dot(edxHash33(i + float3(1, 0, 1)), f - float3(1, 0, 1));
    float n011 = dot(edxHash33(i + float3(0, 1, 1)), f - float3(0, 1, 1));
    float n111 = dot(edxHash33(i + float3(1, 1, 1)), f - float3(1, 1, 1));
    float x00 = lerp(n000, n100, u.x), x10 = lerp(n010, n110, u.x);
    float x01 = lerp(n001, n101, u.x), x11 = lerp(n011, n111, u.x);
    return lerp(lerp(x00, x10, u.y), lerp(x01, x11, u.y), u.z) * 1.4;
}

// octaves is 1 to 4: fewer is cheaper (2 is plenty on Quest)
float edxFbm(float3 p, float octaves)
{
    float sum = 0.0, amplitude = 0.5, total = 0.0;
    [unroll] for (int i = 0; i < 4; i++)
    {
        if (i < octaves)
        {
            sum += amplitude * edxGradientNoise(p);
            total += amplitude;
        }
        p = p * 2.03 + float3(17.1, 9.2, 4.7);
        amplitude *= 0.5;
    }
    return total > 0.0 ? sum / total : 0.0;
}

float3 edxWarp(float3 p, float amount, float octaves)
{
    float3 q = float3(edxFbm(p, octaves), edxFbm(p + float3(5.2, 1.3, 2.8), octaves), edxFbm(p + float3(1.7, 9.2, 3.1), octaves));
    return p + amount * q;
}

#endif
