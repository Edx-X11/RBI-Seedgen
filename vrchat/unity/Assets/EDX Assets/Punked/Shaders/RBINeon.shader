// RBI Punked, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Neon tube: a bright core and a softer glow round it (HDR, so it blooms), with a hum of flicker. A tube can be "broken":
// it stutters off and on. _Seed keeps two signs from flickering together; RBI Neon Sign can drive _On for switching.
// Use it on tube meshes, or on flat letters for a cheap sign. Quest friendly.
Shader "RBI/Punked/Neon"
{
    Properties
    {
        _Colour ("Colour", Color) = (1, 0.25, 0.75, 1)
        _Intensity ("Brightness (HDR)", Range(0, 20)) = 2.2
        _Core ("White-hot core", Range(0, 1)) = 0.2
        [Toggle] _KeepColour ("Keep the colour without bloom (turn off if your world has bloom)", Float) = 1
        _Hum ("Hum flicker", Range(0, 1)) = 0.08
        _Broken ("Broken (stutters)", Range(0, 1)) = 0
        _Seed ("Seed", Float) = 0
        _On ("On", Range(0, 1)) = 1
        _OffColour ("Glass colour when off", Color) = (0.12, 0.08, 0.1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "RBIPunked.cginc"

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float, _On)
                UNITY_DEFINE_INSTANCED_PROP(float, _Seed)
            UNITY_INSTANCING_BUFFER_END(Props)
            float4 _Colour, _OffColour;
            float _Intensity, _Core, _Hum, _Broken, _KeepColour;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 wn : TEXCOORD0; float3 wpos : TEXCOORD1; UNITY_FOG_COORDS(2) UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float seed = UNITY_ACCESS_INSTANCED_PROP(Props, _Seed);
                float on = UNITY_ACCESS_INSTANCED_PROP(Props, _On);
                float t = _Time.y;
                float hum = 1.0 - _Hum * (0.5 + 0.5 * sin(t * 120.0 + seed * 7.0));
                // broken tubes: in some half-second slots they drop out, sometimes in quick stutters
                float slot = floor(t * 2.0 + seed * 13.0);
                float dead = step(1.0 - _Broken * 0.6, rbiHash11(slot)) * step(0.4, rbiHash11(floor(t * 18.0) + seed));
                float power = on * hum * (1.0 - dead);
                float3 v = normalize(_WorldSpaceCameraPos - i.wpos);
                float facing = saturate(dot(normalize(i.wn), v));
                float3 lit = lerp(_Colour.rgb, float3(1, 1, 1), _Core * pow(facing, 3.0)) * _Intensity;
                // Without bloom, anything over 1 clips, and a bright pink (6, 1.5, 4.5) clips to white. Scaling the
                // brightest channel back to 1 keeps the hue; with bloom, turn this off and let the HDR glow.
                if (_KeepColour > 0.5) lit /= max(1.0, max(lit.r, max(lit.g, lit.b)));
                float3 col = lerp(_OffColour.rgb, lit, power);
                fixed4 o = fixed4(col, 1);
                UNITY_APPLY_FOG(i.fogCoord, o);
                return o;
            }
            ENDCG
        }
    }
    Fallback "Unlit/Color"
}
