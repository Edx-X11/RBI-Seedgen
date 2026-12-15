// RBI Blocks & Cel, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Cel World with an ink outline (a slightly larger back-faced copy of the mesh). The line keeps roughly the same
// width on screen up close and far away, within limits. Hard-edged meshes (cubes) need smooth normals for a clean
// line: EDX Assets > Blocks & Cel > Smooth Normals for Outlines stores them in the mesh's colours (used when ticked).
Shader "RBI/Blocks/Cel Outlined"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal map (optional)", 2D) = "bump" {}
        _EmissionMap ("Glow map", 2D) = "black" {}
        [HDR] _EmissionColor ("Glow colour", Color) = (0, 0, 0, 1)
        [IntRange] _Bands ("Light bands", Range(1, 6)) = 2
        _Softness ("Band edge softness", Range(0, 1)) = 0.15
        _ShadowTint ("Shadow tint", Color) = (0.36, 0.22, 0.34, 1)
        _ShadowStrength ("Shadow tint strength", Range(0, 1)) = 0.7
        [Toggle] _CelBaked ("Snap baked light and probes too", Float) = 1
        _HighlightSize ("Highlight size", Range(0, 1)) = 0.3
        _HighlightStrength ("Highlight strength", Range(0, 2)) = 0.6
        _Shine ("Shine", Range(0, 1)) = 0.5
        _RimColour ("Rim light", Color) = (0.95, 0.75, 0.8, 1)
        _Rim ("Rim strength", Range(0, 1)) = 0.25
        _Cutoff ("Cutout (alpha)", Range(0, 1)) = 0
        [Header(Outline)]
        _OutlineColour ("Outline colour", Color) = (0.086, 0.047, 0.07, 1)
        _OutlineWidth ("Outline width", Range(0, 10)) = 2
        [Toggle] _SmoothedNormals ("Use smoothed normals from vertex colours", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "VRCFallback"="ToonOutline" }
        UsePass "RBI/Blocks/Cel World/FORWARD"
        UsePass "RBI/Blocks/Cel World/FORWARD_DELTA"
        UsePass "RBI/Blocks/Cel World/SHADOWCASTER"
        UsePass "RBI/Blocks/Cel World/META"
        Pass
        {
            Name "OUTLINE"
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            float4 _OutlineColour;
            float _OutlineWidth, _SmoothedNormals;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; UNITY_FOG_COORDS(0) UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 n = _SmoothedNormals > 0.5 ? v.color.rgb * 2.0 - 1.0 : v.normal;
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wn = normalize(UnityObjectToWorldNormal(n));
                // About _OutlineWidth thousandths of the distance: steady on screen, clamped so far lines don't bloat.
                float dist = clamp(distance(wp, _WorldSpaceCameraPos), 0.5, 30.0);
                wp += wn * _OutlineWidth * 0.001 * dist;
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1.0));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = _OutlineColour;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
