// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// A UI Text material that turns letters into glowing dot-matrix LEDs, for RBI Ticker or any world-space sign.
// The dots are fixed to the sign, so scrolling text moves across them like a real LED board.
Shader "RBI/Atmos/LED Text"
{
    Properties
    {
        [PerRendererData] _MainTex ("Font", 2D) = "white" {}
        _Color ("LED colour", Color) = (0.95, 0.4, 0.56, 1)
        _Off ("Unlit LEDs", Color) = (0.12, 0.05, 0.08, 1)
        _DotPx ("Dot spacing (canvas pixels)", Float) = 4
        _Glow ("Glow", Range(1, 6)) = 2.2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" "VRCFallback"="Unlit" }
        Cull Off ZWrite Off Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Color, _Off;
            float _DotPx, _Glow;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float3 lp : TEXCOORD1; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color; o.uv = v.uv;
                // UI vertices are in the canvas's own space: a grid there stays still while the text scrolls.
                o.lp = v.vertex.xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 g = frac(i.lp.xy / max(_DotPx, 0.5)) - 0.5;
                // Read the letter at the middle of this dot, so each LED is fully on or off.
                float2 dx = ddx(i.lp.xy), dy = ddy(i.lp.xy);
                float det = dx.x * dy.y - dx.y * dy.x;
                float2 move = -g * _DotPx;
                float2 st = abs(det) > 1e-8 ? float2(move.x * dy.y - move.y * dy.x, dx.x * move.y - dx.y * move.x) / det : 0;
                float2 uvC = i.uv + ddx(i.uv) * st.x + ddy(i.uv) * st.y;
                float ink = tex2Dlod(_MainTex, float4(uvC, 0, 0)).a * i.color.a;
                float dot_ = smoothstep(0.42, 0.28, length(g));
                float on = step(0.35, ink);
                float3 c = lerp(_Off.rgb, _Color.rgb * _Glow, on);
                return fixed4(c, dot_ * lerp(0.6, 1.0, on));
            }
            ENDCG
        }
    }
}
