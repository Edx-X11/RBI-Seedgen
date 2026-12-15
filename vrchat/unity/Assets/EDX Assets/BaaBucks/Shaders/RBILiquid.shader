// RBI BaaBucks, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Liquid in a bottle that stays level and sloshes. Put it on the bottle's liquid mesh (inside the glass). The surface is a
// plane cut through the mesh: it always faces up in the world, so tipping the bottle tips the drink inside it, and
// _WobbleX / _WobbleZ (set by RBI Baa Drink when the bottle moves) tilt it for a slosh that settles. Looking down
// into the cut you see the back faces, drawn as the flat top of the drink with a foam rim.
//   _Fill   how full, 0 to 1     _MinY/_MaxY   the liquid mesh's own height range (set by the builder)
// Quest friendly: one pass, no grab pass, no depth texture.
Shader "RBI/BaaBucks/Liquid"
{
    Properties
    {
        _Color ("Liquid colour", Color) = (0.55, 0.12, 0.08, 0.85)
        _TopColor ("Top colour", Color) = (0.75, 0.3, 0.2, 0.95)
        _FoamColor ("Foam colour", Color) = (1, 0.95, 0.85, 1)
        _Fill ("Fill", Range(0,1)) = 0.8
        _MinY ("Mesh bottom (object space)", Float) = 0
        _MaxY ("Mesh top (object space)", Float) = 0.2
        _Radius ("Mesh radius (object space)", Float) = 0.03
        _WobbleX ("Wobble X", Range(-1,1)) = 0
        _WobbleZ ("Wobble Z", Range(-1,1)) = 0
        _Foam ("Foam band", Range(0,0.05)) = 0.006
        _Rim ("Rim glow", Range(0,4)) = 1.5
        _Bubbles ("Fizz", Range(0,1)) = 0.4
    }
    SubShader
    {
        Tags { "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float, _Fill)
                UNITY_DEFINE_INSTANCED_PROP(float, _WobbleX)
                UNITY_DEFINE_INSTANCED_PROP(float, _WobbleZ)
            UNITY_INSTANCING_BUFFER_END(Props)
            float4 _Color, _TopColor, _FoamColor;
            float _MinY, _MaxY, _Radius, _Foam, _Rim, _Bubbles;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wpos : TEXCOORD0;
                float3 wnormal : TEXCOORD1;
                float3 plane : TEXCOORD2;   // x: surface height in world, yz: tilt
                float3 opos : TEXCOORD3;
                UNITY_FOG_COORDS(4)
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wnormal = UnityObjectToWorldNormal(v.normal);
                o.opos = v.vertex.xyz;

                // where the surface sits: the mesh's centre, plus the fill, measured along world up. A tipped bottle is
                // shorter top to bottom in the world, and its width counts instead (a lying-down bottle is radius tall).
                float fill = UNITY_ACCESS_INSTANCED_PROP(Props, _Fill);
                float3 axis = mul((float3x3)unity_ObjectToWorld, float3(0, 1, 0));
                float scale = length(axis);
                float up = abs(axis.y / max(scale, 1e-5));
                float side = sqrt(saturate(1.0 - up * up));
                float3 centre = mul(unity_ObjectToWorld, float4(0, (_MinY + _MaxY) * 0.5, 0, 1)).xyz;
                float halfSpan = ((_MaxY - _MinY) * 0.5 * up + _Radius * side) * scale;
                float level = centre.y + (fill * 2.0 - 1.0) * halfSpan;
                if (fill <= 0.0001) level = -1e6;   // empty: nothing left
                o.plane = float3(level, UNITY_ACCESS_INSTANCED_PROP(Props, _WobbleX), UNITY_ACCESS_INSTANCED_PROP(Props, _WobbleZ));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i, fixed facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 centre = mul(unity_ObjectToWorld, float4(0, (_MinY + _MaxY) * 0.5, 0, 1)).xyz;
                float3 rel = i.wpos - centre;
                // the surface: level height, tilted by the wobble around the bottle's centre
                float surface = i.plane.x + rel.x * i.plane.y * 0.6 + rel.z * i.plane.z * 0.6;
                float above = i.wpos.y - surface;
                clip(-above);

                if (facing < 0)   // looking at the inside: this is the top of the drink
                {
                    float3 view = normalize(_WorldSpaceCameraPos - i.wpos);
                    float edge = 1.0 - saturate(abs(view.y) * 1.5);
                    fixed4 top = lerp(_TopColor, _FoamColor, saturate(edge * 0.6));
                    UNITY_APPLY_FOG(i.fogCoord, top);
                    return top;
                }

                float3 n = normalize(i.wnormal);
                float3 v = normalize(_WorldSpaceCameraPos - i.wpos);
                float rim = pow(1.0 - saturate(dot(n, v)), 3.0) * _Rim;
                fixed4 c = _Color;
                c.rgb += _Color.rgb * rim;
                // foam line just under the surface
                float foam = smoothstep(_Foam, 0.0, -above);
                c = lerp(c, _FoamColor, foam);
                // fizz: little rising specks
                float2 g = float2(atan2(i.opos.z, i.opos.x) * 6.0, i.opos.y * 60.0 - _Time.y * 4.0);
                float2 cell = floor(g);
                float h = frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453);
                float speck = step(0.93, h) * smoothstep(0.35, 0.0, length(frac(g) - 0.5));
                c.rgb += speck * _Bubbles * 0.6;
                c.a = saturate(c.a + foam * 0.3);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
