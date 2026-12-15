// RBI Blocks & Cel, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Block water: pixel waves that move a pixel at a time, deeper water darker and less see-through (the mesher records
// how deep the water is under every surface), the sky reflected at low angles, and pixel rain rings while
// RBI Atmos says it's raining. The mesher drops the water's top an eighth of a block, like a real pond.
Shader "RBI/Blocks/Voxel Water"
{
    Properties
    {
        _Atlas ("Block atlas", 2D) = "white" {}
        _AtlasColumns ("Atlas columns", Float) = 8
        _AtlasRows ("Atlas rows", Float) = 4
        _TilePixels ("Pixels per tile", Float) = 16
        _Shallow ("Shallow colour", Color) = (0.25, 0.65, 0.63, 0.45)
        _Deep ("Deep colour", Color) = (0.05, 0.12, 0.2, 0.9)
        _FlowSpeed ("Wave speed (pixels per second)", Float) = 3
        _Reflect ("Reflection", Range(0, 1)) = 0.6
        [Toggle] _UseAtmos ("Rain rings with RBI Atmos", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" "VRCFallback"="Transparent" }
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
            float4 _Shallow, _Deep;
            float _FlowSpeed, _Reflect, _UseAtmos, _Udon_RBIRain;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 data : TEXCOORD2; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 data : TEXCOORD1; float3 wn : TEXCOORD2; float3 wp : TEXCOORD3; float depth : TEXCOORD4; UNITY_FOG_COORDS(5) UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv; o.data = v.data; o.depth = v.color.a;
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.wn);
                // Waves step a whole pixel at a time; tops scroll diagonally, sides fall.
                float steps = floor(_Time.y * _FlowSpeed) / _TilePixels;
                float2 scroll = n.y > 0.5 ? float2(steps, steps * 0.5) : float2(0, steps);
                // Work in world blocks on tops so waves run across the whole lake, not per block.
                float2 faceUV = n.y > 0.5 ? frac(i.wp.xz) : i.uv;
                float4 wave = rbiv_tile(i.data.x, faceUV, scroll);
                float4 c = lerp(_Shallow, _Deep, saturate(i.depth));
                c.rgb *= 0.8 + wave.r * 0.4;

                // Pixel rain rings: one ring per block cell at a random moment, growing a pixel at a time.
                if (_UseAtmos > 0.5 && n.y > 0.5 && _Udon_RBIRain > 0.01)
                {
                    float2 cell = floor(i.wp.xz);
                    float t = frac(_Time.y * 0.7 + hash(cell));
                    float2 p = (floor(frac(i.wp.xz) * _TilePixels) + 0.5) / _TilePixels - 0.5;
                    float r = floor(t * 6.0) / _TilePixels * 1.5;
                    float ring = step(abs(length(p) - r), 0.5 / _TilePixels) * (1.0 - t) * step(hash(cell + 7.0), _Udon_RBIRain);
                    c.rgb += ring * 0.35;
                }

                float3 v = normalize(_WorldSpaceCameraPos - i.wp);
                float fres = pow(1.0 - saturate(abs(dot(v, n))), 4.0);
                float3 refl = DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, reflect(-v, n)), unity_SpecCube0_HDR);
                c.rgb = lerp(c.rgb * (ShadeSH9(float4(0, 1, 0, 1)) * 0.7 + 0.4), refl, fres * _Reflect);
                c.a = saturate(c.a + fres * 0.4);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
