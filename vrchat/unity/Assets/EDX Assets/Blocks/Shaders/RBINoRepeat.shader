// RBI Blocks & Cel, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Big surfaces with no visible repeat: grass, rock, sand, concrete, carpet. The surface is split into hexagons; each
// pixel blends three copies of the texture, each shifted and turned at random, with a slow colour wash on top.
// The same texture covers a field without the tell-tale grid. Three samples per map: fine on Quest for floors, but
// don't use it on everything.
Shader "RBI/Blocks/No-Repeat Surface"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal map", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _Glossiness ("Smoothness", Range(0, 1)) = 0.2
        _Metallic ("Metallic", Range(0, 1)) = 0
        [Header(No repeat)]
        _HexSize ("Patch size (texture repeats per patch)", Range(0.5, 4)) = 1.2
        _Rotate ("Random turning", Range(0, 1)) = 1
        _Contrast ("Patch edge sharpness", Range(1, 16)) = 6
        [Toggle] _WorldSpace ("Use world space (top-down), not UVs", Float) = 0
        _WorldScale ("World texture size (metres)", Float) = 2
        [Header(Colour wash)]
        _WashColour ("Wash colour", Color) = (0.82, 0.86, 0.7, 1)
        _Wash ("Wash amount", Range(0, 1)) = 0.25
        _WashSize ("Wash size (metres)", Float) = 18
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "VRCFallback"="Standard" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        #pragma multi_compile_instancing

        sampler2D _MainTex, _BumpMap;
        float4 _Color, _WashColour;   // _MainTex_ST comes with uv_MainTex: the surface shader declares it
        float _BumpScale, _Glossiness, _Metallic, _HexSize, _Rotate, _Contrast, _WorldSpace, _WorldScale, _Wash, _WashSize;

        struct Input { float2 uv_MainTex; float3 worldPos; };

        float2 hash2(float2 p)
        {
            float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
            q += dot(q, q.yzx + 33.33);
            return frac((q.xx + q.yz) * q.zy);
        }

        float vnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = hash2(i).x, b = hash2(i + float2(1, 0)).x, c = hash2(i + float2(0, 1)).x, d = hash2(i + float2(1, 1)).x;
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        // Matches HexTiling.Cells in C# (tested).
        void cells(float2 st, out float2 c0, out float2 c1, out float2 c2, out float3 w)
        {
            const float root3 = 1.7320508;
            float2 s = float2(st.x - st.y / root3, st.y * 2.0 / root3);
            float2 b = floor(s), f = frac(s);
            float fz = 1.0 - f.x - f.y;
            if (fz > 0) { c0 = b; c1 = b + float2(0, 1); c2 = b + float2(1, 0); w = float3(fz, f.y, f.x); }
            else { c0 = b + 1; c1 = b + float2(1, 0); c2 = b + float2(0, 1); w = float3(-fz, 1.0 - f.y, 1.0 - f.x); }
        }

        float2 place(float2 uv, float2 cell, out float2x2 rot)
        {
            float2 r = hash2(cell);
            float a = (r.x - 0.5) * 6.2831853 * _Rotate;
            float s, c; sincos(a, s, c);
            rot = float2x2(c, -s, s, c);
            return mul(rot, uv) + r * 7.31;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 uv = _WorldSpace > 0.5 ? IN.worldPos.xz / max(_WorldScale, 0.001) : IN.uv_MainTex;
            float2 dx = ddx(uv), dy = ddy(uv);
            float2 c0, c1, c2; float3 w;
            cells(uv / _HexSize, c0, c1, c2, w);
            w = pow(max(w, 0), _Contrast); w /= max(w.x + w.y + w.z, 1e-5);

            float2x2 r0, r1, r2;
            float2 u0 = place(uv, c0, r0), u1 = place(uv, c1, r1), u2 = place(uv, c2, r2);
            // Same derivatives (turned) so mipmaps don't seam along the patch edges.
            float4 a = tex2Dgrad(_MainTex, u0, mul(r0, dx), mul(r0, dy)) * w.x
                     + tex2Dgrad(_MainTex, u1, mul(r1, dx), mul(r1, dy)) * w.y
                     + tex2Dgrad(_MainTex, u2, mul(r2, dx), mul(r2, dy)) * w.z;
            float3 n0 = UnpackScaleNormal(tex2Dgrad(_BumpMap, u0, mul(r0, dx), mul(r0, dy)), _BumpScale);
            float3 n1 = UnpackScaleNormal(tex2Dgrad(_BumpMap, u1, mul(r1, dx), mul(r1, dy)), _BumpScale);
            float3 n2 = UnpackScaleNormal(tex2Dgrad(_BumpMap, u2, mul(r2, dx), mul(r2, dy)), _BumpScale);
            // Turn each normal back with its copy so bumps still face the right way.
            n0.xy = mul(transpose(r0), n0.xy); n1.xy = mul(transpose(r1), n1.xy); n2.xy = mul(transpose(r2), n2.xy);

            float wash = vnoise(IN.worldPos.xz / max(_WashSize, 0.01)) * 0.7 + vnoise(IN.worldPos.xz / max(_WashSize, 0.01) * 3.1) * 0.3;
            float3 albedo = a.rgb * _Color.rgb;
            albedo = lerp(albedo, albedo * _WashColour.rgb * 1.2, saturate(wash * 1.4 - 0.2) * _Wash);
            o.Albedo = albedo;
            o.Normal = normalize(n0 * w.x + n1 * w.y + n2 * w.z);
            o.Smoothness = _Glossiness;
            o.Metallic = _Metallic;
        }
        ENDCG
    }
    FallBack "Standard"
}
