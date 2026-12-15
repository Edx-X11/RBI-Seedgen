// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Baked lighting that changes with the time of day. Bake your world twice, with Unity's lightmapper or Bakery,
// once lit for day and once for night (and a dusk bake if you like), and save each with
// EDX Assets > Atmos > Day & Night Bakes. This shader blends the bakes as RBI Daylight moves the sun, and lays the
// clouds' moving shadows over the daylight part. Otherwise it's Unity's Standard shader (PBR, normal maps, glow).
// The bake currently in the scene is the "day" slot; the tool fills _NightLightmap / _DuskLightmap per lightmap.
Shader "RBI/Atmos/Day-Night Lit"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal map", 2D) = "bump" {}
        _Glossiness ("Smoothness", Range(0, 1)) = 0.3
        _Metallic ("Metallic", Range(0, 1)) = 0
        _EmissionMap ("Glow map", 2D) = "white" {}
        [HDR] _EmissionColor ("Glow", Color) = (0, 0, 0, 1)
        [Toggle] _GlowAtNight ("Glow only at night (windows, lamps)", Float) = 0
        [Header(Bakes)]
        [NoScaleOffset] _NightLightmap ("Night bake (set by the tool)", 2D) = "black" {}
        [NoScaleOffset] _DuskLightmap ("Dusk bake (optional)", 2D) = "black" {}
        [Toggle] _HasDusk ("Has a dusk bake", Float) = 0
        _Blend ("Day share without RBI Daylight (1 day, 0 night)", Range(0, 1)) = 1
        [Header(Cloud shadows)]
        _CloudShadow ("Cloud shadows", Range(0, 1)) = 0.5
        _CloudHeight ("Cloud height (m)", Float) = 600
        _CloudScale ("Cloud size", Float) = 1.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "VRCFallback"="Standard" }
        CGPROGRAM
        #pragma surface surf StandardDN fullforwardshadows
        #pragma target 3.0
        #pragma multi_compile_instancing
        #include "UnityPBSLighting.cginc"
        #include "RBIAtmosSky.cginc"

        sampler2D _MainTex, _BumpMap, _EmissionMap, _NightLightmap, _DuskLightmap;
        float4 _Color, _EmissionColor;
        float _Glossiness, _Metallic, _GlowAtNight, _HasDusk, _Blend, _CloudShadow, _CloudHeight, _CloudScale;

        struct Input { float2 uv_MainTex; float2 uv_BumpMap; };

        float rbidn_day()
        {
            bool driven = dot(_Udon_RBISunDir.xyz, _Udon_RBISunDir.xyz) > 0.01;
            return driven ? _Udon_RBIDaylight : _Blend;
        }

        inline half4 LightingStandardDN(SurfaceOutputStandard s, half3 viewDir, UnityGI gi)
        {
            return LightingStandard(s, viewDir, gi);
        }

        inline void LightingStandardDN_GI(SurfaceOutputStandard s, UnityGIInput data, inout UnityGI gi)
        {
            LightingStandard_GI(s, data, gi);
        #if defined(LIGHTMAP_ON)
            float2 uv = data.lightmapUV.xy;
            half3 dayL = gi.indirect.diffuse;
            half3 nightL = DecodeLightmap(tex2D(_NightLightmap, uv)) * s.Occlusion;
            half3 duskL = DecodeLightmap(tex2D(_DuskLightmap, uv)) * s.Occlusion;
            float day = rbidn_day();
            float gold = _HasDusk > 0.5 ? _Udon_RBIGolden : 0;
            // Clouds shade only the light the sun brings: the difference between the day and night bakes.
            float shadow = rbis_cloudShadow(data.worldPos, _CloudHeight, 900.0 * _CloudScale, rbis_cover(0), _CloudShadow);
            half3 sunPart = max(dayL - nightL, 0) * (1.0 - shadow);
            half3 l = lerp(nightL, dayL - sunPart, day);
            l = lerp(l, duskL, gold * 0.85);
            gi.indirect.diffuse = l;
        #endif
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_BumpMap));
            o.Smoothness = _Glossiness;
            o.Metallic = _Metallic;
            float night = lerp(1.0, 1.0 - rbidn_day(), _GlowAtNight);
            o.Emission = tex2D(_EmissionMap, IN.uv_MainTex).rgb * _EmissionColor.rgb * night;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
