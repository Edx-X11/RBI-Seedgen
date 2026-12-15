// RBI Weathered, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Old enamel and car paint: a deep glossy coat with a clear layer that keeps its shine at glancing angles,
// small chips that show dark steel with a ring of rust round them, and a chalky, sun-faded top as it ages.
// For fridges, cookers, signs, bikes, old cars, lockers and the like.
Shader "RBI/Weathered/Retro Enamel"
{
    Properties
    {
        _Age ("Age (new to derelict)", Range(0, 1)) = 0.35
        [Toggle] _FollowWorld ("Follow the world's RBI Age Controller", Float) = 1
        _Seed ("Seed", Float) = 0
        [Toggle] _VaryByPlace ("Vary copies by where they stand (off for things that move)", Float) = 1
        _Colour ("Enamel colour", Color) = (0.62, 0.86, 0.82, 1)
        _MainTex ("Pattern or two-tone (optional)", 2D) = "white" {}
        _Gloss ("Gloss when new", Range(0, 1)) = 0.92
        _Metallic ("Metal flake", Range(0, 1)) = 0.0
        _ChipSize ("Chip size", Float) = 9
        _Chips ("Chips", Range(0, 1)) = 0.5
        _Chalk ("Sun fade (chalky top)", Range(0, 1)) = 0.6
        _RustColour ("Rust", Color) = (0.42, 0.17, 0.07, 1)
        [Toggle] _UseVertexWear ("Use baked vertex colours (R edges)", Float) = 0
        [Toggle] _UseAtmos ("Wet with RBI Atmos rain", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.5   // the Standard lighting plus this Input needs more than 3.0's 10 interpolators
        #pragma multi_compile_instancing
        #include "RBIWeathered.cginc"

        sampler2D _MainTex;
        float4 _Colour, _RustColour;
        float _VaryByPlace, _Age, _FollowWorld, _Seed, _Gloss, _Metallic, _ChipSize, _Chips, _Chalk, _UseVertexWear, _UseAtmos;

        struct Input { float2 uv_MainTex; float3 objPos; float3 objNormal; float4 color : COLOR; float3 viewDir; };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.objPos = v.vertex.xyz;
            o.objNormal = v.normal;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float age = rbiw_age(_Age, _FollowWorld);
            float3 p = IN.objPos * _ChipSize + _Seed * 3.77 + rbiw_place(_VaryByPlace);
            float edge = lerp(0.5, IN.color.r, _UseVertexWear);

            // Enamel chips are small and round-ish: sharp-edged cells of noise, more on edges.
            float n = rbiw_noise(p) * 0.6 + rbiw_noise(p * 2.7) * 0.4 + (edge - 0.5) * 0.8;
            float cover = rbiw_coverage(age, 0.15, 1.0) * _Chips * 0.45;
            float chip = rbiw_reveal(n, cover, 0.008);
            float ring = rbiw_reveal(n, cover + 0.05 * age, 0.02) - chip;

            float3 enamel = _Colour.rgb * tex2D(_MainTex, IN.uv_MainTex).rgb;
            float up = saturate(normalize(IN.objNormal).y);
            float chalk = rbiw_coverage(age, 0.3, 1.0) * _Chalk * (0.3 + 0.7 * up) * (0.7 + 0.3 * rbiw_fbm(p * 0.2));
            enamel = lerp(enamel, lerp(enamel, 0.9.xxx, 0.45), chalk);

            float3 steel = lerp(float3(0.12, 0.12, 0.13), _RustColour.rgb, rbiw_coverage(age, 0.4, 1.0));
            float3 albedo = lerp(enamel, steel, chip);
            albedo = lerp(albedo, _RustColour.rgb * 0.9, ring * rbiw_coverage(age, 0.35, 0.9));

            float smooth = lerp(_Gloss, 0.35, chalk) * (1.0 - chip * 0.6);
            // The clear coat: shine holds at grazing angles even on faded paint.
            float fres = pow(1.0 - saturate(dot(normalize(IN.viewDir), float3(0, 0, 1))), 4.0);
            smooth = lerp(smooth, _Gloss, fres * (1.0 - chip));
            float wet = rbiw_wet(_UseAtmos, 0);
            rbiw_wetten(albedo, smooth, wet, chalk * 0.5 + chip);

            o.Albedo = albedo;
            o.Metallic = lerp(_Metallic, 0.6, chip * (1.0 - age));
            o.Smoothness = smooth;
            o.Normal = normalize(float3(0, 0, 1) + float3(ring, ring, 0) * 0.3);
        }
        ENDCG
    }
    FallBack "Standard"
}
