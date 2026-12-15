// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Raindrops on "the camera" (RBI Lens Rain holds this quad in front of your view). Round drops that land, gather
// and slide down in streaks; each catches the sky and the lights round it. Wet comes from the script.
Shader "RBI/Atmos/Lens Rain"
{
    Properties
    {
        _Wet ("Wet (set by the script)", Range(0, 1)) = 0
        _Density ("Drops", Range(1, 20)) = 9
        _Tint ("Drop tint", Color) = (0.85, 0.9, 1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" "VRCFallback"="Hidden" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Wet, _Density;
            float4 _Tint;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; };
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.wp = mul(unity_ObjectToWorld, v.vertex).xyz; return o; }
            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv * float2(_Density * 1.6, _Density);
                float a = 0;
                float2 bend = 0;
                // Two layers: big drops that slide, small beads that stay.
                [unroll] for (int layer = 0; layer < 2; layer++)
                {
                    float2 g = uv * (layer == 0 ? 1.0 : 2.3) + layer * 7.1;
                    float2 cell = floor(g), f = frac(g) - 0.5;
                    float r = hash(cell);
                    if (r > _Wet * 1.1) continue;
                    float slide = layer == 0 ? frac(_Time.y * (0.05 + r * 0.15) + r * 5.0) : 0.0;
                    float2 p = f - float2((hash(cell + 3.0) - 0.5) * 0.6, 0.35 - slide * 0.8);
                    float size = layer == 0 ? 0.16 + r * 0.1 : 0.07;
                    float drop = smoothstep(size, size * 0.6, length(p * float2(1.0, 0.85)));
                    float trail = layer == 0 ? smoothstep(0.05, 0.0, abs(f.x - (hash(cell + 3.0) - 0.5) * 0.6)) * step(p.y, 0) * smoothstep(-0.6, 0, p.y) * 0.35 : 0;
                    a = max(a, max(drop, trail));
                    bend += p * drop;
                }
                float3 v = normalize(i.wp - _WorldSpaceCameraPos);
                float3 refl = DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, normalize(v + float3(bend * 3.0, 0))), unity_SpecCube0_HDR);
                float3 col = refl * _Tint.rgb * 1.1 + 0.05;
                return fixed4(col, a * 0.55 * saturate(_Wet * 3.0));
            }
            ENDCG
        }
    }
}
