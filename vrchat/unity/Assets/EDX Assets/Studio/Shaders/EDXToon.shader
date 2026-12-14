// E_DX Studio: EDX Toon, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Cel shading for the built-in pipeline (VRChat worlds and avatars): 1 to 4 light bands with soft edges, a shade
// colour instead of black, a rim light, an optional matcap, and an outline. Takes the scene's main light, light
// probes and point lights, and casts and receives shadows. Rose defaults; works on Quest (turn the outline off
// there if you need every bit of speed).
Shader "E_DX/Studio/Toon"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade colour", Color) = (0.55, 0.38, 0.47, 1)
        [IntRange] _Bands ("Light bands", Range(1, 4)) = 2
        _BandSoftness ("Band softness", Range(0.001, 0.3)) = 0.03
        _ShadeOffset ("Where shade starts", Range(-1, 1)) = 0
        _RimColor ("Rim colour", Color) = (0.906, 0.639, 0.678, 1)
        _RimPower ("Rim width (smaller is wider)", Range(0.5, 10)) = 4
        _RimStrength ("Rim strength", Range(0, 2)) = 0.6
        [NoScaleOffset] _MatCap ("Matcap (optional)", 2D) = "black" {}
        _MatCapStrength ("Matcap strength", Range(0, 1)) = 0
        _AmbientStrength ("Ambient light", Range(0, 2)) = 1
        _OutlineColor ("Outline colour", Color) = (0.086, 0.047, 0.071, 1)
        _OutlineWidth ("Outline width", Range(0, 5)) = 1
    }

    CGINCLUDE
    #include "UnityCG.cginc"
    #include "Lighting.cginc"
    #include "AutoLight.cginc"

    sampler2D _MainTex; float4 _MainTex_ST;
    sampler2D _MatCap;
    fixed4 _Color, _ShadeColor, _RimColor, _OutlineColor;
    float _Bands, _BandSoftness, _ShadeOffset, _RimPower, _RimStrength, _MatCapStrength, _AmbientStrength, _OutlineWidth;

    // Light (0..1) as steps: _Bands soft thresholds, evenly spaced. 1 band: shade or lit; 2: shade, half, lit; ...
    float edxBands(float light)
    {
        float bands = clamp(round(_Bands), 1.0, 4.0);
        float sum = 0.0;
        [unroll] for (int k = 1; k <= 4; k++)
        {
            if (k <= bands)
            {
                float t = k / (bands + 1.0);
                sum += smoothstep(t - _BandSoftness, t + _BandSoftness, light);
            }
        }
        return sum / bands;
    }
    ENDCG

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                SHADOW_COORDS(3)
                UNITY_FOG_COORDS(4)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 v = normalize(UnityWorldSpaceViewDir(i.worldPos));
                float3 l = normalize(UnityWorldSpaceLightDir(i.worldPos));
                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
                fixed4 albedo = tex2D(_MainTex, i.uv) * _Color;

                float ndl = dot(n, l) * 0.5 + 0.5 + _ShadeOffset * 0.5;   // half-Lambert, moved by the offset
                float lit = edxBands(ndl * atten);
                float3 lightCol = _LightColor0.rgb;
                float3 ambient = ShadeSH9(float4(n, 1)) * _AmbientStrength;
                float3 shaded = lerp(_ShadeColor.rgb, float3(1, 1, 1), lit);
                float3 col = albedo.rgb * (shaded * lightCol + ambient);

                float rim = pow(1.0 - saturate(dot(n, v)), _RimPower) * _RimStrength;
                col += _RimColor.rgb * rim * (0.35 + 0.65 * lit);

                float3 viewNormal = normalize(mul((float3x3)UNITY_MATRIX_V, n));
                col += tex2D(_MatCap, viewNormal.xy * 0.5 + 0.5).rgb * _MatCapStrength;

                fixed4 c = fixed4(col, albedo.a);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }

        Pass
        {
            Name "FORWARD_ADD"
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_fog

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                SHADOW_COORDS(3)
                UNITY_FOG_COORDS(4)
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 l = normalize(UnityWorldSpaceLightDir(i.worldPos));
                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
                fixed4 albedo = tex2D(_MainTex, i.uv) * _Color;
                float lit = edxBands(saturate(dot(n, l)) * atten);
                fixed4 c = fixed4(albedo.rgb * _LightColor0.rgb * lit, 0);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0, 0, 0, 0));
                return c;
            }
            ENDCG
        }

        Pass
        {
            Name "OUTLINE"
            Tags { "LightMode"="Always" }
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct v2f
            {
                float4 pos : SV_POSITION;
                UNITY_FOG_COORDS(0)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // push the back faces out along the normal, by about _OutlineWidth millimetres in world space
                float3 worldNormal = UnityObjectToWorldNormal(v.normal);
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz + worldNormal * _OutlineWidth * 0.002;
                o.pos = _OutlineWidth > 0.0 ? UnityWorldToClipPos(worldPos) : float4(0, 0, 0, 0);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = _OutlineColor;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }

        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    Fallback "Diffuse"
}
