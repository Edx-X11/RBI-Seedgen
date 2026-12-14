// E_DX Studio: EDX Water, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Water for the built-in pipeline with no textures and no grab pass: gentle waves move the surface (give it a
// subdivided plane), noise makes the ripples, the reflection probe gives the sky, the sun gives a glint, and
// foam gathers on the wave tops. Deep water shows when you look down, the reflection when you look across.
// Ripples come from world position, so neighbouring water planes join up without seams.
Shader "E_DX/Studio/Water"
{
    Properties
    {
        _ShallowColor ("Shallow colour", Color) = (0.47, 0.76, 0.75, 0.55)
        _DeepColor ("Deep colour", Color) = (0.09, 0.05, 0.12, 0.9)
        _Reflectivity ("Reflections", Range(0, 1)) = 0.7
        _WaveHeight ("Wave height (m)", Range(0, 0.5)) = 0.05
        _WaveScale ("Wave size", Range(0.05, 4)) = 0.6
        _RippleScale ("Ripple size", Range(0.2, 10)) = 2.5
        _RippleStrength ("Ripple strength", Range(0, 2)) = 0.6
        _Speed ("Speed", Range(0, 3)) = 0.6
        _FoamColor ("Foam colour", Color) = (0.95, 0.9, 0.92, 1)
        _Foam ("Foam", Range(0, 1)) = 0.3
        _Gloss ("Glint sharpness", Range(16, 1024)) = 256
        [IntRange] _Octaves ("Detail (lower for Quest)", Range(1, 4)) = 3
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            #include "Lighting.cginc"
            #include "EDXNoise.cginc"

            fixed4 _ShallowColor, _DeepColor, _FoamColor;
            float _Reflectivity, _WaveHeight, _WaveScale, _RippleScale, _RippleStrength, _Speed, _Foam, _Gloss, _Octaves;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float wave : TEXCOORD1;
                UNITY_FOG_COORDS(2)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float waveHeight(float2 xz)
            {
                float t = _Time.y * _Speed;
                float w = sin(xz.x * _WaveScale + t) * 0.5 + sin(xz.y * _WaveScale * 0.8 + t * 1.3) * 0.5;
                return (w * 0.5 + edxGradientNoise(float3(xz * _WaveScale * 0.5, t * 0.3))) * _WaveHeight;
            }

            v2f vert (appdata_base v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float h = waveHeight(world.xz);
                world.y += h;
                o.wave = h / max(_WaveHeight, 0.0001);
                o.worldPos = world;
                o.pos = UnityWorldToClipPos(world);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float ripples(float2 xz)
            {
                float t = _Time.y * _Speed;
                return edxFbm(float3(xz * _RippleScale + float2(t * 0.4, t * 0.25), t * 0.5), _Octaves);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // the surface normal from the ripples' slope
                float e = 0.05;
                float h0 = ripples(i.worldPos.xz);
                float hx = ripples(i.worldPos.xz + float2(e, 0));
                float hz = ripples(i.worldPos.xz + float2(0, e));
                float3 n = normalize(float3((h0 - hx) * _RippleStrength, e * 4.0, (h0 - hz) * _RippleStrength));

                float3 v = normalize(UnityWorldSpaceViewDir(i.worldPos));
                float ndv = saturate(dot(n, v));
                float fresnel = pow(1.0 - ndv, 4.0);

                float4 sky = UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, reflect(-v, n));
                float3 reflection = DecodeHDR(sky, unity_SpecCube0_HDR) * _Reflectivity;
                fixed4 body = lerp(_DeepColor, _ShallowColor, saturate(fresnel * 1.5 + h0 * 0.2));
                float3 col = lerp(body.rgb * (ShadeSH9(float4(0, 1, 0, 1)) + _LightColor0.rgb * 0.5), reflection, fresnel);

                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                col += pow(saturate(dot(n, normalize(l + v))), _Gloss) * _LightColor0.rgb * 2.0;

                float foam = smoothstep(1.0 - _Foam, 1.0, i.wave * 0.5 + 0.5 + h0 * 0.5) * _Foam;
                col = lerp(col, _FoamColor.rgb, foam);

                fixed4 c = fixed4(col, saturate(body.a + fresnel * 0.5 + foam));
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    Fallback "Transparent/Diffuse"
}
