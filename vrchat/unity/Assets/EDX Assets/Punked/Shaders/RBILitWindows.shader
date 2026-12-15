// RBI Punked, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Windows with rooms behind them. Put it on a flat building face: it draws a grid of windows, and through each one you
// see a whole room with depth (interior mapping): back wall, side walls, floor and ceiling, all in perspective, moving
// correctly as you walk past. No extra geometry, one pass, Quest friendly.
//   • Every window gets its own room: wall colour, light colour (warm lamp, cold TV glow, neon), lit or dark, a
//     silhouette of furniture or a person, and blinds or curtains part-way down, all from a hash of its position.
//   • Lights go out through the night: _LitAmount says how many are on (RBI City Windows drives it by the clock).
//   • Frames, sills and a glass reflection (from the scene's reflection probe) sit on top. Rain streaks run down the
//     glass while RBI Atmos says it's raining.
// UV0 should cover the face 0..1 (a quad or a box face); _Grid sets windows across and up.
Shader "RBI/Punked/Lit Windows"
{
    Properties
    {
        [Header(Grid)]
        _Grid ("Windows across (x) and up (y)", Vector) = (8, 12, 0, 0)
        _WindowSize ("Window size in its cell (x, y)", Vector) = (0.62, 0.58, 0, 0)
        _RoomDepth ("Room depth (in window widths)", Range(0.2, 3)) = 1.1
        [Header(Rooms)]
        _LitAmount ("Share of rooms lit", Range(0, 1)) = 0.55
        _Seed ("Seed (a different building)", Float) = 1
        _WarmLight ("Lamp light", Color) = (1.0, 0.72, 0.42, 1)
        _ColdLight ("TV / screen light", Color) = (0.45, 0.65, 1.0, 1)
        _NeonLight ("Neon light", Color) = (1.0, 0.3, 0.8, 1)
        _LightPower ("Light brightness", Range(0, 8)) = 2.2
        _DarkRoom ("Dark room colour", Color) = (0.02, 0.025, 0.04, 1)
        _Blinds ("Blinds and curtains", Range(0, 1)) = 0.6
        _People ("Silhouettes", Range(0, 1)) = 0.35
        [Header(Facade)]
        _Wall ("Wall colour", Color) = (0.16, 0.15, 0.17, 1)
        _WallTex ("Wall texture (optional)", 2D) = "white" {}
        _Frame ("Frame colour", Color) = (0.08, 0.08, 0.09, 1)
        _Glass ("Glass reflection", Range(0, 1)) = 0.35
        _Grime ("Grime on the wall", Range(0, 1)) = 0.4
        [Toggle] _UseAtmos ("Rain on the glass from RBI Atmos", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            #include "RBIPunked.cginc"

            float4 _Grid, _WindowSize, _WarmLight, _ColdLight, _NeonLight, _DarkRoom, _Wall, _Frame, _WallTex_ST;
            float _RoomDepth, _LitAmount, _Seed, _LightPower, _Blinds, _People, _Glass, _Grime, _UseAtmos;
            sampler2D _WallTex;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 viewTS : TEXCOORD1;      // view direction in the face's tangent space
                float3 wpos : TEXCOORD2;
                float3 wnormal : TEXCOORD3;
                SHADOW_COORDS(4)
                UNITY_FOG_COORDS(5)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata_tan v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                float3 viewOS = ObjSpaceViewDir(v.vertex);
                float3 bitan = cross(v.normal, v.tangent.xyz) * v.tangent.w;
                o.viewTS = float3(dot(viewOS, v.tangent.xyz), dot(viewOS, bitan), dot(viewOS, v.normal));
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wnormal = UnityObjectToWorldNormal(v.normal);
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            // The room behind one window. p: position on the window 0..1, view: tangent-space view (into the room = -z).
            float3 room(float2 p, float3 view, float2 cell, out float lit)
            {
                float h = rbiHash21(cell + _Seed * 17.13);
                float h2 = rbiHash21(cell * 1.7 + _Seed * 3.1);
                float h3 = rbiHash21(cell * 2.3 + 11.0);
                // With an RBI City Clock in the world, every building follows its share of lit rooms; without one, the
                // material's own Share of rooms lit is used, so windows always show something.
                lit = step(h, _Udon_RBILitClock > 0.5 ? _Udon_RBILitShare : _LitAmount);

                // ray from the glass into a box: x,y in -1..1, depth 0..-d
                float d = _RoomDepth * (0.8 + 0.4 * h3);
                float3 ro = float3(p * 2.0 - 1.0, 0.0);
                float3 rd = normalize(-view);
                rd.z = min(rd.z, -1e-3);
                float3 t3 = (sign(rd) - ro) / rd;               // distance to the side walls in x and y
                float tz = (-d - ro.z) / rd.z;                  // distance to the back wall
                float tx = t3.x, ty = t3.y;
                float t = min(min(tx, ty), tz);
                float3 hit = ro + rd * t;

                // which surface: 0 back, 1 side, 2 floor, 3 ceiling
                float3 wallTint = lerp(float3(0.55, 0.5, 0.45), float3(0.35, 0.42, 0.5), h2);
                float depthShade = 1.0 - saturate(-hit.z / d) * 0.55;
                float3 col;
                if (t == tz)
                {
                    col = wallTint;
                    // a picture or a poster on the back wall
                    float2 poster = abs(hit.xy - float2(h2 * 0.8 - 0.4, 0.2));
                    col = lerp(col, lerp(_NeonLight.rgb, _WarmLight.rgb, h3) * 0.6, step(max(poster.x, poster.y * 1.4), 0.22) * step(0.5, h2));
                }
                else if (t == ty)
                    col = hit.y < 0.0 ? wallTint * float3(0.55, 0.45, 0.4) : wallTint * 1.1;   // floor or ceiling
                else
                    col = wallTint * 0.85;
                col *= depthShade;

                // a silhouette (furniture, or someone standing) a little way into the room
                float sDepth = d * (0.35 + 0.3 * h);
                float ts = (-sDepth - ro.z) / rd.z;
                float2 sp = (ro + rd * ts).xy;
                float body = step(abs(sp.x - (h3 - 0.5)), 0.18) * step(sp.y, 0.25) * step(-0.95, sp.y);
                float head = step(length(sp - float2(h3 - 0.5, 0.42)), 0.13);
                float sofa = step(abs(sp.x - (h2 - 0.5) * 0.6), 0.55) * step(sp.y, -0.55);
                float shape = step(1.0 - _People, h2) * saturate(body + head) + step(0.6, h3) * sofa;
                col = lerp(col, col * 0.08, saturate(shape));

                // the light: lamp, screen or neon, brighter near the top where the light hangs
                float3 light = h2 < 0.6 ? _WarmLight.rgb : (h3 < 0.6 ? _ColdLight.rgb : _NeonLight.rgb);
                float flick = h2 >= 0.6 && h3 < 0.6 ? 0.85 + 0.15 * sin(_Time.y * (7.0 + 9.0 * h) + h * 40.0) : 1.0;   // TVs flicker
                float glow = (0.6 + 0.4 * saturate(1.0 - length(hit.xy - float2(0, 0.6)) * 0.6)) * flick;
                float3 litCol = col * light * _LightPower * glow;
                float3 darkCol = _DarkRoom.rgb * (0.6 + 0.4 * depthShade);
                return lerp(darkCol, litCol, lit);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 g = i.uv * _Grid.xy;
                float2 cell = floor(g);
                float2 f = frac(g);
                float2 hw = _WindowSize.xy * 0.5;
                float2 local = (f - 0.5) / max(_WindowSize.xy, 1e-3) + 0.5;          // 0..1 inside the window
                float inside = step(abs(f.x - 0.5), hw.x) * step(abs(f.y - 0.5), hw.y);
                float frameBand = step(abs(f.x - 0.5), hw.x + 0.03) * step(abs(f.y - 0.5), hw.y + 0.03) - inside;

                // the facade: wall, grime streaking down from the sills
                float3 wall = _Wall.rgb * tex2D(_WallTex, i.uv * _WallTex_ST.xy + _WallTex_ST.zw).rgb;
                float streak = rbiNoise(float2(g.x * 6.0, g.y * 0.7)) * smoothstep(0.5 - hw.y, 0.0, f.y) * step(abs(f.x - 0.5), hw.x);
                wall *= 1.0 - _Grime * (0.35 * streak + 0.2 * rbiNoise(g * 3.1));
                float3 n = normalize(i.wnormal);
                float ndl = saturate(dot(n, _WorldSpaceLightPos0.xyz));
                float sh = SHADOW_ATTENUATION(i);
                float3 ambient = ShadeSH9(float4(n, 1));
                float3 facade = wall * (ambient + _LightColor0.rgb * ndl * sh);
                float3 frameCol = _Frame.rgb * (ambient + _LightColor0.rgb * ndl * sh);

                // the room, then blinds, then the glass
                float lit;
                float3 view = normalize(i.viewTS);
                float3 inner = room(local, view, cell, lit);
                float blindH = rbiHash21(cell + 7.7);
                float blindDown = step(1.0 - _Blinds, rbiHash21(cell + 2.2)) * (0.2 + 0.7 * blindH);
                float slats = step(0.5, frac(local.y * 18.0));
                float covered = step(1.0 - blindDown, local.y);
                float3 blindCol = lerp(float3(0.6, 0.58, 0.55) * 0.15, inner * 0.6 + lit * 0.05, 0.5) * (0.75 + 0.25 * slats);
                inner = lerp(inner, blindCol, covered);

                // glass: probe reflection, stronger at grazing angles; rain streaks while it rains
                float3 vdir = normalize(_WorldSpaceCameraPos - i.wpos);
                float fres = pow(1.0 - saturate(dot(n, vdir)), 4.0);
                float rain = _UseAtmos * _Udon_RBIRain;
                float2 drop = float2(local.x * 30.0, local.y * 6.0 + _Time.y * (1.5 + rbiHash11(floor(local.x * 30.0))));
                float streaks = rain * step(0.82, rbiHash21(floor(drop))) * smoothstep(0.0, 0.4, frac(drop.y));
                float3 rdir = reflect(-vdir, normalize(n + float3(0, streaks * 0.2, 0)));
                float3 refl = DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, rdir), unity_SpecCube0_HDR);
                float3 glass = lerp(inner, refl, saturate(_Glass * (0.25 + 0.75 * fres) + streaks * 0.3));

                float3 col = facade * (1.0 - inside - frameBand) + frameCol * frameBand + glass * inside;
                fixed4 o = fixed4(col, 1);
                UNITY_APPLY_FOG(i.fogCoord, o);
                return o;
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    Fallback "Diffuse"
}
