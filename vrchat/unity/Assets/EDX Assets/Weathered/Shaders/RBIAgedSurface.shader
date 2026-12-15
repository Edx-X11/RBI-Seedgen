// RBI Weathered, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Painted things getting old: paint chips off the edges first, then the flat faces; the bare surface underneath
// shows through; bare metal rusts, and rust runs down the paint below it in streaks; grime settles in the creases
// and along the bottom. One Age slider moves all of it from new to derelict.
// Edges and creases come from vertex colours (R edges, G creases) baked by
// EDX Assets > Weathered > Bake Edge Wear, or from a wear mask texture; with neither, wear is spread by noise alone.
// Noise is in the object's own space, so the wear stays put when the object moves.
Shader "RBI/Weathered/Aged Surface"
{
    Properties
    {
        [Header(Age)]
        _Age ("Age (new to derelict)", Range(0, 1)) = 0.45
        [Toggle] _FollowWorld ("Follow the world's RBI Age Controller", Float) = 1
        _Seed ("Seed (vary copies)", Float) = 0
        _NoiseScale ("Wear size", Float) = 3
        [Toggle] _VaryByPlace ("Vary copies by where they stand (off for things that move)", Float) = 1

        [Header(Paint)]
        _PaintColour ("Paint colour", Color) = (0.25, 0.45, 0.38, 1)
        _PaintTex ("Paint texture (optional)", 2D) = "white" {}
        _PaintGloss ("Paint gloss", Range(0, 1)) = 0.55
        _Chips ("Chipping", Range(0, 1)) = 0.6
        _Fade ("Sun fade", Range(0, 1)) = 0.4

        [Header(Underneath)]
        _BaseTex ("What's under the paint", 2D) = "white" {}
        _BaseColour ("Under colour", Color) = (0.42, 0.42, 0.44, 1)
        _BaseMetal ("Under is metal", Range(0, 1)) = 1
        _BaseGloss ("Under gloss", Range(0, 1)) = 0.45
        [Normal] _BumpMap ("Normal map", 2D) = "bump" {}

        [Header(Rust)]
        _Rust ("Rust", Range(0, 1)) = 0.6
        _RustColour ("Rust colour", Color) = (0.45, 0.18, 0.07, 1)
        _Streaks ("Rust streaks down the paint", Range(0, 1)) = 0.5

        [Header(Grime)]
        _Grime ("Grime", Range(0, 1)) = 0.5
        _GrimeColour ("Grime colour", Color) = (0.17, 0.14, 0.1, 1)
        _GrimeHeight ("Grime up from the bottom (object metres)", Float) = 0.4
        _GrimeBottom ("Object bottom (object space)", Float) = 0

        [Header(Wear mask)]
        [Toggle] _UseVertexWear ("Use baked vertex colours (R edges, G creases)", Float) = 0
        _WearMask ("Wear mask texture (R edges, G creases)", 2D) = "gray" {}

        [Header(Weather)]
        [Toggle] _UseAtmos ("Wet with RBI Atmos rain", Float) = 1
        _Wet ("Wetness (own)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0
        #pragma multi_compile_instancing
        #include "RBIWeathered.cginc"

        sampler2D _PaintTex, _BaseTex, _BumpMap, _WearMask;
        float4 _PaintTex_ST, _BaseTex_ST, _BumpMap_ST, _WearMask_ST;
        float4 _PaintColour, _BaseColour, _RustColour, _GrimeColour;
        float _VaryByPlace, _Age, _FollowWorld, _Seed, _NoiseScale, _PaintGloss, _Chips, _Fade, _BaseMetal, _BaseGloss;
        float _Rust, _Streaks, _Grime, _GrimeHeight, _GrimeBottom, _UseVertexWear, _UseAtmos, _Wet;

        // Kept small so it fits Quest-level shaders: one UV (each texture applies its own tiling), the object-space
        // position and normal, and the vertex colour.
        struct Input
        {
            float2 meshUV; float3 objPos; float3 objNormal; float4 color : COLOR;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.meshUV = v.texcoord.xy;
            o.objPos = v.vertex.xyz;
            o.objNormal = v.normal;
        }

        float2 tiled(float2 uv, float4 st) { return uv * st.xy + st.zw; }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float age = rbiw_age(_Age, _FollowWorld);
            float3 p = IN.objPos * _NoiseScale + _Seed * 7.31 + rbiw_place(_VaryByPlace);
            float2 wear = lerp(tex2D(_WearMask, tiled(IN.meshUV, _WearMask_ST)).rg, IN.color.rg, _UseVertexWear);
            float edge = wear.r, crease = wear.g;

            // Chips: edges go first (they get knocked), flat faces later. Two noise sizes: big flakes and small nicks.
            float chipN = rbiw_fbm(p) * 0.75 + rbiw_noise(p * 4.0) * 0.25 + (edge - 0.5) * 0.9;
            float chipCover = rbiw_coverage(age, 0.1, 1.0) * _Chips;
            float bare = rbiw_reveal(chipN, chipCover, 0.02);
            // A thin dark lip where paint breaks, so chips read as layers.
            float lip = rbiw_reveal(chipN, chipCover + 0.05, 0.02) - bare;

            float3 paint = _PaintColour.rgb * tex2D(_PaintTex, tiled(IN.meshUV, _PaintTex_ST)).rgb;
            // Sun fade: up-facing paint loses colour and gloss (chalky).
            float sunny = saturate(normalize(IN.objNormal).y * 0.5 + 0.5);
            float fade = rbiw_coverage(age, 0.2, 0.9) * _Fade * (0.4 + 0.6 * sunny);
            float lum = dot(paint, float3(0.3, 0.59, 0.11));
            paint = lerp(paint, lerp(lum.xxx, 0.85.xxx, 0.35), fade * 0.7);

            float3 under = _BaseColour.rgb * tex2D(_BaseTex, tiled(IN.meshUV, _BaseTex_ST)).rgb;

            // Rust: bare metal rusts from the middle of each chip outwards.
            float rustN = rbiw_fbm(p * 1.7 + 3.1);
            float rustCover = rbiw_coverage(age, 0.3, 1.0) * _Rust * _BaseMetal;
            float rust = bare * rbiw_reveal(rustN + bare * 0.3, rustCover, 0.08);
            under = lerp(under, _RustColour.rgb * (0.7 + 0.6 * rustN), rust);

            // Streaks: rust carried down the paint below, stretched along the object's up axis.
            float3 sp = float3(p.x * 2.5, p.y * 0.18, p.z * 2.5);
            float streak = rbiw_reveal(rbiw_fbm(sp), rbiw_coverage(age, 0.45, 1.0) * _Streaks * _BaseMetal * 0.6, 0.15);
            paint = lerp(paint, _RustColour.rgb * 0.8, streak * 0.55);

            float3 albedo = lerp(paint, under, bare);
            albedo *= 1.0 - lip * 0.45;

            // Grime: creases, the bottom of the object, and drips.
            float low = 1.0 - saturate((IN.objPos.y - _GrimeBottom) / max(_GrimeHeight, 0.001));
            float grimeN = rbiw_fbm(p * 0.8 + 9.0);
            float grimeAmt = saturate(crease * 0.9 + low * 0.7 + grimeN * 0.5 - 0.35);
            float grime = rbiw_reveal(grimeAmt, rbiw_coverage(age, 0.05, 0.85) * _Grime, 0.25);
            albedo = lerp(albedo, _GrimeColour.rgb, grime * 0.85);

            float metal = bare * _BaseMetal * (1.0 - rust);
            float smooth = lerp(_PaintGloss * (1.0 - fade * 0.8), _BaseGloss, bare);
            smooth *= (1.0 - rust * 0.85) * (1.0 - grime * 0.7);

            float wet = rbiw_wet(_UseAtmos, _Wet);
            rbiw_wetten(albedo, smooth, wet, saturate(rust + grime + (1.0 - bare) * 0.2));

            o.Albedo = albedo;
            o.Metallic = metal;
            o.Smoothness = smooth;
            // Rust and grime are rough and lumpy: bend the normal a little where they are.
            float3 n = UnpackNormal(tex2D(_BumpMap, tiled(IN.meshUV, _BumpMap_ST)));
            float bump = (rust + grime * 0.5 + lip) * 0.6;
            float dx = rbiw_noise(p * 6.0) - rbiw_noise(p * 6.0 + float3(0.05, 0, 0));
            float dy = rbiw_noise(p * 6.0) - rbiw_noise(p * 6.0 + float3(0, 0.05, 0));
            o.Normal = normalize(n + float3(dx, dy, 0) * bump * 4.0);
        }
        ENDCG
    }
    FallBack "Standard"
}
