// RBI Punked, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// A holographic advert pillar: a tall column of light showing ads that cycle, with scanlines, a soft glow that fades
// at the top and bottom, colour fringing at the edges, flicker and the odd glitch. Put it on the pillar mesh the builder
// makes (an open cylinder, uv x round it, y up it), or on any quad for a flat hologram.
//   _Ads is an atlas of ad frames (_Frames across × 1 high, or _Frames.x × _Frames.y). The frame is picked from the
//   time, the same for every player with no syncing (RBI Holo Ad Player can also set _Frame directly).
// Additive, no depth write: it glows through fog and over anything behind it. Quest friendly.
Shader "RBI/Punked/Holo Pillar"
{
    Properties
    {
        _Ads ("Ad atlas", 2D) = "white" {}
        _Frames ("Frames across (x) and down (y)", Vector) = (4, 1, 0, 0)
        _Frame ("Frame (-1 = cycle by time)", Float) = -1
        _Repeat ("Copies of the ad round the pillar", Float) = 2
        _FrameSeconds ("Seconds per ad", Float) = 6
        _Tint ("Tint", Color) = (0.6, 0.9, 1, 1)
        _Intensity ("Brightness (HDR, for bloom)", Range(0, 10)) = 2.5
        _Scanlines ("Scanlines", Range(0, 1)) = 0.45
        _ScanDensity ("Scanlines per metre", Float) = 120
        _Flicker ("Flicker", Range(0, 1)) = 0.25
        _Glitch ("Glitches", Range(0, 1)) = 0.35
        _Fringe ("Colour fringing", Range(0, 0.02)) = 0.006
        _EdgeGlow ("Edge glow", Range(0, 4)) = 1.4
        _FadeEnds ("Fade at top and bottom", Range(0.01, 0.5)) = 0.12
        _Transition ("Ad change wipe (seconds)", Range(0, 2)) = 0.6
        _Back ("Far side seen through it", Range(0, 1)) = 0.12
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "RBIPunked.cginc"

            sampler2D _Ads;
            float4 _Frames, _Tint;
            float _Repeat, _Frame, _FrameSeconds, _Intensity, _Scanlines, _ScanDensity, _Flicker, _Glitch, _Fringe, _EdgeGlow, _FadeEnds, _Transition, _Back;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 wpos : TEXCOORD1; float3 wn : TEXCOORD2; UNITY_FOG_COORDS(3) UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wn = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float3 frameColour(float2 uv, float frame)
            {
                float2 count = max(_Frames.xy, 1);
                float n = count.x * count.y;
                float idx = fmod(fmod(frame, n) + n, n);   // also for the frame before the first
                float2 cell = float2(fmod(idx, count.x), count.y - 1 - floor(idx / count.x));
                return tex2D(_Ads, (frac(uv) + cell) / count).rgb;
            }

            fixed4 frag (v2f i, float face : VFACE) : SV_Target
            {
                float t = _Time.y;
                float slot = _Frame >= 0 ? _Frame : floor(t / max(0.5, _FrameSeconds));
                float into = _Frame >= 0 ? 99 : fmod(t, max(0.5, _FrameSeconds));
                float2 uv = float2(i.uv.x * max(1, _Repeat), i.uv.y);
                uv.x += rbiGlitch(uv.y, t, _Glitch);

                // the ad, with red and blue pulled apart a little at the edges
                float3 c;
                c.r = frameColour(uv + float2(_Fringe, 0), slot).r;
                c.g = frameColour(uv, slot).g;
                c.b = frameColour(uv - float2(_Fringe, 0), slot).b;
                // a wipe from the bottom when the ad changes
                float wipe = saturate(into / max(0.01, _Transition));
                float3 prev = frameColour(uv, slot - 1);
                float edge = step(uv.y, wipe);
                c = lerp(prev, c, edge) + smoothstep(0.03, 0.0, abs(uv.y - wipe)) * (1.0 - step(1.0, wipe)) * 2.0;

                float scan = 1.0 - _Scanlines * (0.5 + 0.5 * sin((i.wpos.y * _ScanDensity + t * 3.0) * 6.2832));
                float flick = 1.0 - _Flicker * step(0.92, rbiHash11(floor(t * 24.0))) * 0.6 - _Flicker * 0.1 * sin(t * 50.0);
                float ends = smoothstep(0.0, _FadeEnds, uv.y) * smoothstep(1.0, 1.0 - _FadeEnds, uv.y);
                float3 v = normalize(_WorldSpaceCameraPos - i.wpos);
                float rim = pow(1.0 - abs(dot(normalize(i.wn), v)), 2.0) * _EdgeGlow;

                float3 col = (c * _Tint.rgb + _Tint.rgb * rim * 0.4) * scan * flick * ends * _Intensity;
                // The far side of the pillar shows through it: keep it faint, or its (mirrored) ad doubles up the text.
                col *= face > 0 ? 1.0 : _Back;
                fixed4 o = fixed4(col, 1);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, o, fixed4(0, 0, 0, 0));   // additive: fog fades it to nothing
                return o;
            }
            ENDCG
        }
    }
}
