// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Grass, plants, bushes and trees that move: they sway and gust with RBI Atmos wind, bend aside as players walk
// through (RBI Foliage Push), catch snow on top, darken in rain, glow through their leaves against the sun, and sit
// under the moving cloud shadows. The trunk end (lowest point of the mesh, or vertex colour red = stiff) stays put.
Shader "RBI/Atmos/Foliage"
{
    Properties
    {
        _MainTex ("Albedo (alpha cutout)", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Cutoff ("Cutout", Range(0, 1)) = 0.4
        _Height ("Plant height (m)", Float) = 0.6
        [Toggle] _UseVertexStiffness ("Vertex colour red = stiff (painted)", Float) = 0
        _Sway ("Sway", Range(0, 1)) = 0.35
        _Gust ("Gusts", Range(0, 1)) = 0.5
        _Push ("Bend away from players", Range(0, 1)) = 0.8
        _Translucency ("Light through leaves", Range(0, 1)) = 0.5
        _SnowColour ("Snow", Color) = (0.93, 0.95, 0.98, 1)
        _CloudShadow ("Cloud shadows", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "VRCFallback"="StandardCutout" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert alphatest:_Cutoff
        #pragma target 3.0
        #pragma multi_compile_instancing
        #include "RBIAtmosSky.cginc"

        sampler2D _MainTex;
        float4 _Color, _SnowColour;
        float _Height, _UseVertexStiffness, _Sway, _Gust, _Push, _Translucency, _CloudShadow;
        float _Udon_RBISnow, _Udon_RBIWetness;
        float4 _Udon_RBIPush0, _Udon_RBIPush1, _Udon_RBIPush2, _Udon_RBIPush3;

        struct Input { float2 uv_MainTex; float3 worldPos; float3 worldNormal; float facing : VFACE; };

        float3 pushFrom(float4 p, float3 wp, float bend)
        {
            if (p.w <= 0) return 0;
            float3 d = wp - p.xyz;
            d.y = 0;
            float dist = length(d);
            float k = saturate(1.0 - dist / p.w) * step(abs(wp.y - p.y - 0.4), 1.2);
            return normalize(d + float3(0.0001, 0, 0)) * k * bend;
        }

        void vert(inout appdata_full v)
        {
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            float3 root = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
            float bend = _UseVertexStiffness > 0.5 ? 1.0 - v.color.r : saturate(v.vertex.y * length(unity_ObjectToWorld._m01_m11_m21) / max(_Height, 0.01));
            bend *= bend;
            float wind = 0.15 + _Udon_RBIWind;
            float phase = dot(root.xz, float2(0.7, 1.3));
            float gust = rbis_noise(root.xz * 0.08 + _Time.y * (0.4 + wind)) * _Gust;
            float3 offset = float3(1, 0, 0.35) * (sin(_Time.y * (1.5 + wind * 2.0) + phase) * _Sway * 0.08 + gust * 0.25) * wind * bend * _Height;
            float3 push = pushFrom(_Udon_RBIPush0, wp, bend) + pushFrom(_Udon_RBIPush1, wp, bend) + pushFrom(_Udon_RBIPush2, wp, bend) + pushFrom(_Udon_RBIPush3, wp, bend);
            offset += push * _Push * _Height * 0.6;
            offset.y -= length(offset) * 0.3;   // bent plants get shorter, not longer
            v.vertex.xyz += mul((float3x3)unity_WorldToObject, offset);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            float3 n = normalize(IN.worldNormal) * (IN.facing > 0 ? 1 : -1);
            float snow = saturate(_Udon_RBISnow * 1.4) * smoothstep(0.3, 0.8, n.y);
            float3 albedo = lerp(c.rgb, _SnowColour.rgb, snow);
            albedo *= 1.0 - saturate(_Udon_RBIWetness) * 0.25;
            float shade = rbis_cloudShadow(IN.worldPos, 600.0, 1080.0, rbis_cover(0), _CloudShadow);
            o.Albedo = albedo * shade;
            o.Smoothness = 0.15 + saturate(_Udon_RBIWetness) * 0.4;
            o.Metallic = 0;
            o.Alpha = c.a;
            // Light through the leaves when the sun is behind them.
            float3 v = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float back = pow(saturate(dot(-v, normalize(_Udon_RBISunDir.xyz + 1e-4))), 4.0);
            o.Emission = c.rgb * _Udon_RBISunColour.rgb * back * _Translucency * _Udon_RBISunlight * (1.0 - snow) * shade;
        }
        ENDCG
    }
    FallBack "Legacy Shaders/Transparent/Cutout/Diffuse"
}
