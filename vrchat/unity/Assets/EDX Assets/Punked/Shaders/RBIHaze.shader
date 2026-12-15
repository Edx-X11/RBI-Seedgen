// RBI Punked, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Light in the air: a soft glowing cone or sheet (under a street lamp, through a window, from a sign) with slow drifting
// dust or drizzle in it. Brightest near the source and along the middle, fading where it meets the floor and at the edges,
// and fading out when you're close so it never fills the screen. Put it on the cone mesh the builder makes (uv y from the
// source down) or on crossed quads. Rain inside the beam shows while RBI Atmos says it's raining.
Shader "RBI/Punked/Haze"
{
    Properties
    {
        _Colour ("Colour", Color) = (1, 0.75, 0.45, 1)
        _Intensity ("Brightness", Range(0, 4)) = 0.6
        _Falloff ("Fade with distance from the source", Range(0.1, 6)) = 1.6
        _Edge ("Soft edges", Range(0.01, 1)) = 0.5
        _Dust ("Drifting dust", Range(0, 1)) = 0.4
        _NearFade ("Fade when close (m)", Float) = 1.2
        [Toggle] _UseAtmos ("Rain in the beam from RBI Atmos", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "RBIPunked.cginc"

            float4 _Colour;
            float _Intensity, _Falloff, _Edge, _Dust, _NearFade, _UseAtmos;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 wpos : TEXCOORD1; float3 wn : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wn = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 v = normalize(_WorldSpaceCameraPos - i.wpos);
                float side = pow(abs(dot(normalize(i.wn), v)), _Edge * 4.0);     // soft where the surface turns away
                // The cone the builder makes has uv.y 1 at its narrow end (the lamp) and 0 at the wide end (the ground).
                float along = pow(saturate(i.uv.y), _Falloff);
                float t = _Time.y;
                float dust = 1.0 + _Dust * (rbiNoise(i.wpos.xz * 4.0 + float2(t * 0.1, i.wpos.y * 3.0 - t * 0.2)) - 0.5);
                float rain = _UseAtmos * _Udon_RBIRain * step(0.86, rbiHash21(floor(float2(i.uv.x * 60.0, i.wpos.y * 4.0 + t * 9.0))));
                float near = saturate(distance(_WorldSpaceCameraPos, i.wpos) / max(0.01, _NearFade));
                float a = side * along * near * (dust + rain);
                return fixed4(_Colour.rgb * _Intensity * a, 1);
            }
            ENDCG
        }
    }
}
