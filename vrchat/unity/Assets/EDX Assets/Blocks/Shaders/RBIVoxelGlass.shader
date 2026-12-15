// RBI Blocks & Cel, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Glass blocks that join up: the frame is drawn only round the outside of a pane, so a wall of glass reads as one
// window, not a grid of boxes. Faint streaks from the atlas, a tint, and reflections at glancing angles.
Shader "RBI/Blocks/Voxel Glass"
{
    Properties
    {
        _Atlas ("Block atlas", 2D) = "white" {}
        _AtlasColumns ("Atlas columns", Float) = 8
        _AtlasRows ("Atlas rows", Float) = 4
        _TilePixels ("Pixels per tile", Float) = 16
        _Tint ("Glass tint", Color) = (0.75, 0.92, 0.95, 0.12)
        _FrameColour ("Frame", Color) = (0.9, 0.95, 0.96, 0.85)
        _FramePixels ("Frame width (pixels)", Range(0, 4)) = 1
        _Reflect ("Reflection", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "VRCFallback"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "RBIVoxel.cginc"
            float4 _Tint, _FrameColour;
            float _FramePixels, _Reflect;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 data : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 data : TEXCOORD1; float3 wn : TEXCOORD2; float3 wp : TEXCOORD3; UNITY_FOG_COORDS(4) UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv; o.data = v.data;
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float4 streak = rbiv_tile(i.data.x, i.uv, 0);
                float frame = rbiv_frame(i.data.y, i.uv, _FramePixels / _TilePixels);
                float3 v = normalize(_WorldSpaceCameraPos - i.wp);
                float3 n = normalize(i.wn);
                float fres = pow(1.0 - saturate(abs(dot(v, n))), 3.0);
                float3 refl = DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, reflect(-v, n)), unity_SpecCube0_HDR);
                float4 c = _Tint;
                c.rgb = lerp(c.rgb, refl, fres * _Reflect);
                c.a = saturate(c.a + fres * _Reflect * 0.6 + streak.a * 0.25);
                c.rgb += streak.rgb * streak.a * 0.25;
                c = lerp(c, _FrameColour, frame);
                c.rgb *= ShadeSH9(float4(n, 1)) * 0.6 + 0.6;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
