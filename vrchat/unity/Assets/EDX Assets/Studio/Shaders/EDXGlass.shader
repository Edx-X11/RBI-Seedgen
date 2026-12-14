// E_DX Studio: EDX Glass, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Glass for the built-in pipeline without a grab pass (cheap, Quest friendly): what's "behind" and the reflection
// both come from the scene's reflection probe, the refracted one bent by the glass. Fresnel makes edges more
// mirror-like, Frost blurs both, and a coloured edge glow gives the E_DX look. Bake a reflection probe near it.
Shader "E_DX/Studio/Glass"
{
    Properties
    {
        _Tint ("Tint (alpha: how see-through)", Color) = (0.95, 0.85, 0.9, 0.25)
        _IOR ("Bend (index of refraction)", Range(1, 2)) = 1.45
        _Frost ("Frost", Range(0, 1)) = 0
        _FresnelPower ("Edge sharpness", Range(0.5, 8)) = 4
        _Reflectivity ("Reflections", Range(0, 1)) = 0.8
        _EdgeColor ("Edge glow", Color) = (0.906, 0.639, 0.678, 1)
        _EdgeStrength ("Edge glow strength", Range(0, 2)) = 0.4
        _Gloss ("Highlight sharpness", Range(8, 512)) = 128
        [NoScaleOffset] _NormalMap ("Normal map (optional, for patterned glass)", 2D) = "bump" {}
        _NormalScale ("Pattern strength", Range(0, 2)) = 0
        _NormalTiling ("Pattern tiling", Float) = 1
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
            #include "UnityStandardUtils.cginc"
            #include "Lighting.cginc"

            fixed4 _Tint, _EdgeColor;
            float _IOR, _Frost, _FresnelPower, _Reflectivity, _EdgeStrength, _Gloss, _NormalScale, _NormalTiling;
            sampler2D _NormalMap;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float4 worldTangent : TEXCOORD2;
                float2 uv : TEXCOORD3;
                UNITY_FOG_COORDS(4)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata_tan v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldTangent = float4(UnityObjectToWorldDir(v.tangent.xyz), v.tangent.w * unity_WorldTransformParams.w);
                o.uv = v.texcoord.xy * _NormalTiling;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float3 probe(float3 dir, float mip)
            {
                float4 c = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, dir, mip);
                return DecodeHDR(c, unity_SpecCube0_HDR);
            }

            fixed4 frag (v2f i, fixed facing : VFACE) : SV_Target
            {
                float3 n = normalize(i.worldNormal) * (facing > 0 ? 1 : -1);
                if (_NormalScale > 0.001)
                {
                    float3 t = normalize(i.worldTangent.xyz);
                    float3 b = cross(n, t) * i.worldTangent.w;
                    float3 tn = UnpackScaleNormal(tex2D(_NormalMap, i.uv), _NormalScale);
                    n = normalize(tn.x * t + tn.y * b + tn.z * n);
                }
                float3 v = normalize(UnityWorldSpaceViewDir(i.worldPos));
                float ndv = saturate(dot(n, v));
                float fresnel = pow(1.0 - ndv, _FresnelPower);
                float mip = _Frost * 6.0;

                float3 reflected = probe(reflect(-v, n), mip) * _Reflectivity;
                float3 bent = refract(-v, n, 1.0 / _IOR);
                float3 behind = probe(dot(bent, bent) > 0.0001 ? bent : -v, mip + 1.0) * _Tint.rgb;

                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float spec = pow(saturate(dot(n, normalize(l + v))), _Gloss) * _LightColor0.rgb;

                float3 col = lerp(behind, reflected, saturate(fresnel + 0.04)) + spec + _EdgeColor.rgb * fresnel * _EdgeStrength;
                float alpha = saturate(lerp(_Tint.a + _Frost * 0.4, 1.0, fresnel) + dot(spec, float3(0.3, 0.6, 0.1)));
                fixed4 c = fixed4(col, alpha);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    Fallback "Transparent/Diffuse"
}
