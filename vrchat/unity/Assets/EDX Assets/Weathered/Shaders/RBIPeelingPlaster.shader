// RBI Weathered, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// An old wall: painted plaster that cracks, blisters and peels away to show brick (drawn here, or your own texture),
// with damp tide marks rising from the floor and the lifted edges of peeling paint catching the light.
// The same Age slider as Aged Surface. World-space, so walls built from many pieces line up.
Shader "RBI/Weathered/Peeling Plaster"
{
    Properties
    {
        [Header(Age)]
        _Age ("Age (new to derelict)", Range(0, 1)) = 0.5
        [Toggle] _FollowWorld ("Follow the world's RBI Age Controller", Float) = 1
        _Seed ("Seed", Float) = 0
        _Scale ("Patch size", Float) = 0.8

        [Header(Plaster)]
        _PlasterColour ("Paint on the plaster", Color) = (0.82, 0.76, 0.66, 1)
        _PlasterTex ("Plaster texture (optional)", 2D) = "white" {}
        _Peel ("Peeling", Range(0, 1)) = 0.6
        _Cracks ("Cracks", Range(0, 1)) = 0.5

        [Header(Underneath)]
        [Toggle] _UseUnderTex ("Use my texture (off: draw bricks)", Float) = 0
        _UnderTex ("Under texture", 2D) = "white" {}
        _BrickColour ("Brick", Color) = (0.52, 0.24, 0.17, 1)
        _MortarColour ("Mortar", Color) = (0.62, 0.6, 0.55, 1)
        _BrickSize ("Brick size (m)", Vector) = (0.22, 0.075, 0, 0)

        [Header(Damp)]
        _Damp ("Damp from the floor", Range(0, 1)) = 0.5
        _DampHeight ("Damp height (m)", Float) = 0.9
        _Floor ("Floor height (world y)", Float) = 0
        _DampColour ("Damp stain", Color) = (0.55, 0.48, 0.35, 1)

        [Header(Weather)]
        [Toggle] _UseAtmos ("Wet with RBI Atmos rain (outdoor walls)", Float) = 0
        _Wet ("Wetness (own)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        #pragma multi_compile_instancing
        #include "RBIWeathered.cginc"

        sampler2D _PlasterTex, _UnderTex;
        float4 _PlasterColour, _BrickColour, _MortarColour, _BrickSize, _DampColour;
        float _Age, _FollowWorld, _Seed, _Scale, _Peel, _Cracks, _UseUnderTex, _Damp, _DampHeight, _Floor, _UseAtmos, _Wet;

        struct Input { float2 uv_PlasterTex; float2 uv_UnderTex; float3 worldPos; float3 worldNormal; INTERNAL_DATA };

        // Running-bond bricks on whichever wall plane faces most: x = along the wall, y = up.
        float3 bricks(float2 q, out float mortar)
        {
            float2 sz = max(_BrickSize.xy, 0.01);
            float row = floor(q.y / sz.y);
            q.x += frac(row * 0.5) * sz.x;
            float2 cell = floor(q / sz), f = frac(q / sz);
            float2 m = min(f, 1.0 - f) * sz;
            mortar = 1.0 - smoothstep(0.004, 0.009, min(m.x, m.y));
            float shade = 0.75 + 0.5 * rbiw_hash(float3(cell, 3.7));
            return lerp(_BrickColour.rgb * shade, _MortarColour.rgb, mortar);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float age = rbiw_age(_Age, _FollowWorld);
            float3 wn = normalize(WorldNormalVector(IN, float3(0, 0, 1)));
            float2 wall = abs(wn.x) > abs(wn.z) ? IN.worldPos.zy : IN.worldPos.xy;
            float3 p = IN.worldPos / max(_Scale, 0.01) + _Seed * 5.13;

            float h = saturate((IN.worldPos.y - _Floor) / max(_DampHeight, 0.01));
            float n = rbiw_fbm(p) + (1.0 - h) * 0.25 * _Damp;        // peels more where it's damp
            float cover = rbiw_coverage(age, 0.15, 1.0) * _Peel * 0.85;
            float gone = rbiw_reveal(n, cover, 0.01);
            // The lifted rim around each patch: paint curls up, catching light above and throwing shade below.
            float rim = rbiw_reveal(n, cover + 0.06, 0.01) - gone;
            float nUp = rbiw_fbm(p + float3(0, 0.06, 0) / max(_Scale, 0.01));
            float shadeBelow = saturate((rbiw_reveal(nUp, cover, 0.01) - gone) * 3.0);

            float3 plaster = _PlasterColour.rgb * tex2D(_PlasterTex, IN.uv_PlasterTex).rgb;
            plaster *= 0.92 + 0.16 * rbiw_noise(p * 9.0);

            // Hairline cracks: thin ridges of noise.
            float c = abs(rbiw_noise(p * 2.2 + 4.0) - 0.5);
            float crack = (1.0 - smoothstep(0.0, 0.025, c)) * rbiw_coverage(age, 0.25, 0.9) * _Cracks;
            plaster *= 1.0 - crack * 0.6;

            // Damp tide marks: bands with a darker line at the top of each.
            float dampTop = _Damp * rbiw_coverage(age, 0.1, 0.8);
            float tide = 1.0 - smoothstep(dampTop - 0.1, dampTop, h + (rbiw_fbm(p * 0.7) - 0.5) * 0.15);
            float tideLine = smoothstep(0.03, 0.0, abs(h - dampTop + (rbiw_fbm(p * 0.7) - 0.5) * 0.15));
            plaster = lerp(plaster, plaster * _DampColour.rgb * 1.2, tide * 0.6);
            plaster *= 1.0 - tideLine * 0.25 * _Damp;

            float mortar;
            float3 under = _UseUnderTex > 0.5 ? tex2D(_UnderTex, IN.uv_UnderTex).rgb : bricks(wall, mortar);
            if (_UseUnderTex > 0.5) mortar = 0;
            under *= 1.0 - shadeBelow * 0.5;

            float3 albedo = lerp(plaster, under, gone);
            albedo = lerp(albedo, plaster * 1.15, rim * 0.6);
            float smooth = lerp(0.25, 0.1, gone);

            float wet = rbiw_wet(_UseAtmos, _Wet);
            rbiw_wetten(albedo, smooth, wet, 0.8);
            o.Albedo = albedo;
            o.Smoothness = smooth;
            o.Metallic = 0;

            // Raised rims, sunken mortar.
            float bump = rim * 0.8 - mortar * gone * 0.4 - crack * 0.5;
            float dx = rbiw_fbm(p + float3(0.02, 0, 0)) - n, dy = nUp - n;
            o.Normal = normalize(float3(-dx, -dy, 0.15) * bump * 6.0 + float3(0, 0, 1));
        }
        ENDCG
    }
    FallBack "Standard"
}
