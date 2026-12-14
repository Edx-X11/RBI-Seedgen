// E_DX Studio: EDX Vape, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Soft vapour and smoke for particle systems and flat planes. Perlin-style gradient noise in fractal octaves,
// pushed around by more noise (domain warp) so it curls rather than slides, rising over time. It's lit by the
// scene's light probes and main light, fades where it meets walls and floors (soft particles, when the camera has
// a depth texture), and takes each particle's colour and alpha, so the particle system's colour over lifetime works.
// On a quad without particles it makes one soft puff; set Shape to 0 to fill the whole plane (a fog sheet).
// Quest: Detail 2 and turn Soft edges off if you need the speed.
Shader "E_DX/Studio/Vape"
{
    Properties
    {
        _Color ("Colour", Color) = (0.95, 0.88, 0.92, 0.8)
        _Density ("Thickness", Range(0, 3)) = 1.2
        _Scale ("Puff size (noise scale)", Range(0.5, 12)) = 3
        _Speed ("Drift speed", Range(0, 3)) = 0.5
        _Rise ("Rise", Range(-2, 2)) = 0.6
        _Curl ("Curl (domain warp)", Range(0, 3)) = 1.2
        _Threshold ("Wispiness", Range(-0.5, 0.6)) = 0.05
        _Softness ("Edge softness", Range(0.01, 1)) = 0.35
        _Shape ("Shape (0 = fill the quad, 1 = round puff)", Range(0, 1)) = 1
        _LightInfluence ("Main light", Range(0, 2)) = 0.6
        _AmbientInfluence ("Ambient light", Range(0, 2)) = 1
        _Glow ("Glow (lights itself)", Range(0, 1)) = 0
        [IntRange] _Octaves ("Detail (lower for Quest)", Range(1, 4)) = 3
        _InvFade ("Soft edges (fades near walls)", Range(0.01, 3)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_particles
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "EDXNoise.cginc"

            fixed4 _Color;
            float _Density, _Scale, _Speed, _Rise, _Curl, _Threshold, _Softness, _Shape, _LightInfluence, _AmbientInfluence, _Glow, _Octaves, _InvFade;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;   // xy: UV; zw: free for custom particle data (z: a per-particle random, if set)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float4 projPos : TEXCOORD2;
                UNITY_FOG_COORDS(3)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.projPos = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.projPos.z);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y * _Speed;
                // each particle gets its own patch of noise: from its random value if the system sends one, else its position
                float offset = i.uv.z * 37.0 + dot(floor(i.worldPos * 0.5), float3(1.7, 3.1, 5.3));
                float3 p = float3(i.uv.xy * _Scale, t) + float3(offset, offset * 0.37 - t * _Rise, 0);
                p = edxWarp(p, _Curl, max(_Octaves - 1.0, 1.0));
                float n = edxFbm(p, _Octaves) * 0.5 + 0.5;

                // round puff: fade towards the quad's edges, wobbling with the noise so it isn't a perfect circle
                float2 c = i.uv.xy - 0.5;
                float puff = saturate(1.0 - dot(c, c) * 4.0 * (1.0 + (n - 0.5) * 0.6));
                float mask = lerp(1.0, puff * puff, _Shape);
                float density = saturate((n - _Threshold) * _Density) * mask;
                float alpha = smoothstep(0.0, _Softness, density) * i.color.a;

                #if defined(SOFTPARTICLES_ON)
                float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.projPos)));
                alpha *= saturate(_InvFade * (sceneZ - i.projPos.z));
                #endif

                float3 light = ShadeSH9(float4(0, 1, 0, 1)) * _AmbientInfluence + _LightColor0.rgb * _LightInfluence * (0.6 + 0.4 * n);
                float3 col = i.color.rgb * lerp(light, float3(1, 1, 1), _Glow);
                fixed4 o = fixed4(col, alpha);
                UNITY_APPLY_FOG(i.fogCoord, o);
                return o;
            }
            ENDCG
        }
    }
    Fallback "Legacy Shaders/Particles/Alpha Blended"
}
