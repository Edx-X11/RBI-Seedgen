// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// A whole sky as a skybox: day blue to golden hour to a plum night (E_DX Rose's Night) with stars and a moon,
// the sun where RBI Daylight puts it, and a drifting cloud layer that thickens with RBI Weather's clouds, lights up
// with lightning, and glows at sunset. Cloud shadows on the ground (Day-Night Lit, Foliage) use the same clouds.
// Without RBI Daylight it still works from the material's own sliders.
Shader "RBI/Atmos/Sky"
{
    Properties
    {
        _DayTop ("Day sky", Color) = (0.32, 0.55, 0.85, 1)
        _DayHorizon ("Day horizon", Color) = (0.75, 0.84, 0.92, 1)
        _GoldHorizon ("Sunset horizon", Color) = (0.98, 0.56, 0.42, 1)
        _NightTop ("Night sky", Color) = (0.035, 0.02, 0.05, 1)
        _NightHorizon ("Night horizon", Color) = (0.086, 0.047, 0.07, 1)
        _CityGlow ("City glow on the clouds at night", Color) = (0.35, 0.16, 0.22, 1)
        _SunSize ("Sun size", Range(0.001, 0.05)) = 0.012
        _Stars ("Stars", Range(0, 1)) = 0.7
        _Cover ("Cloud cover (without RBI Weather)", Range(0, 1)) = 0.35
        _CloudScale ("Cloud size", Float) = 1.2
        _CloudColour ("Cloud colour", Color) = (1, 1, 1, 1)
        [Header(Without RBI Daylight)]
        _ManualDay ("Daylight", Range(0, 1)) = 0
        _ManualSun ("Sun direction", Vector) = (0.3, 0.2, 0.9, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "VRCFallback"="Hidden" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "RBIAtmosSky.cginc"
            float4 _DayTop, _DayHorizon, _GoldHorizon, _NightTop, _NightHorizon, _CityGlow, _CloudColour, _ManualSun;
            float _SunSize, _Stars, _Cover, _CloudScale, _ManualDay;
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                bool driven = dot(_Udon_RBISunDir.xyz, _Udon_RBISunDir.xyz) > 0.01;
                float3 sun = driven ? normalize(_Udon_RBISunDir.xyz) : normalize(_ManualSun.xyz);
                float day = driven ? _Udon_RBIDaylight : _ManualDay;
                float gold = driven ? _Udon_RBIGolden : 0;
                float cover = rbis_cover(_Cover);

                float h = saturate(d.y);
                float toSun = saturate(dot(d, sun) * 0.5 + 0.5);
                float3 top = lerp(_NightTop.rgb, _DayTop.rgb, day);
                float3 hor = lerp(_NightHorizon.rgb, _DayHorizon.rgb, day);
                hor = lerp(hor, _GoldHorizon.rgb, gold * pow(toSun, 3.0));
                float3 col = lerp(hor, top, pow(h, 0.45));
                // Overcast skies go grey.
                col = lerp(col, lerp(_NightHorizon.rgb * 1.4, float3(0.6, 0.62, 0.66), day), cover * 0.6);
                // Below the horizon: a dark ground colour so the edge isn't a hard line.
                col = lerp(col, hor * 0.5, saturate(-d.y * 6.0));

                // Stars, steady with a slow twinkle, only on clear nights.
                float2 sp = float2(atan2(d.z, d.x) * 120.0, d.y * 240.0);
                float star = step(0.995, rbis_hash(floor(sp))) * (0.6 + 0.4 * sin(_Time.y * 2.0 + rbis_hash(floor(sp) + 3.0) * 40.0));
                col += star * _Stars * (1.0 - day) * (1.0 - cover) * h;

                // Sun disc and glow; moon opposite.
                float sd = dot(d, sun);
                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.6, sd);
                float3 sunCol = driven ? _Udon_RBISunColour.rgb : float3(1, 0.95, 0.9);
                col += sunCol * (disc * 8.0 + pow(saturate(sd), 64.0) * 0.6) * (1.0 - cover * 0.85) * step(-0.05, sun.y + 0.05);
                float md = dot(d, -sun);
                col += float3(0.8, 0.85, 1.0) * smoothstep(0.9993, 0.9996, md) * (1.0 - day) * (1.0 - cover);

                // Clouds on a flat layer above, seen in perspective.
                if (d.y > 0.01)
                {
                    float2 xz = d.xz / d.y * 2000.0;
                    float c = rbis_cloud(xz, 900.0 * _CloudScale, cover);
                    float edge = rbis_cloud(xz + sun.xz * 40.0, 900.0 * _CloudScale, cover);
                    float3 lit = lerp(_CityGlow.rgb, sunCol * 1.1, day) * _CloudColour.rgb;
                    float3 shade = lerp(_NightHorizon.rgb * 1.5, float3(0.5, 0.52, 0.58), day);
                    float3 cloudCol = lerp(lit, shade, saturate(edge - c * 0.5 + cover * 0.4));
                    cloudCol += _GoldHorizon.rgb * gold * pow(toSun, 4.0) * 0.6;
                    cloudCol += _Udon_RBIFlash * float3(0.8, 0.85, 1.0);
                    col = lerp(col, cloudCol, c * smoothstep(0.01, 0.15, d.y));
                }
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
