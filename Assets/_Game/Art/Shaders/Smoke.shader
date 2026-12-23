// Smoke and steam on particles, lit by the sun, the sky and the fire below. 2 x 2 puffs (Tools/make_fire_textures.py):
// rg = which way it faces, b = how deep, a = cover. The vertex colour is the colour of the smoke itself.
Shader "Last Ember/Smoke"
{
    Properties { [NoScaleOffset] _BaseMap ("Puffs", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_vertex _ _ADDITIONAL_LIGHTS
            #include "LELighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Unused;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 sun : TEXCOORD2;
                half3 around : TEXCOORD3;       // from the sky and from fires
                half4 air : TEXCOORD4;          // w = 1, less right in front of the eye
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(v.positionOS.xyz);
                o.positionWS = at;
                o.positionCS = TransformWorldToHClip(at);
                o.color = v.color;
                o.uv = v.uv;
                float3 to = _WorldSpaceCameraPos - at;
                float far = length(to);
                Light sun = GetMainLight();
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                sun.shadowAttenuation = lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(at)), 1.0, GetMainLightShadowFade(at));
            #endif
                half through = pow(saturate(dot(-to / max(far, 1e-3), sun.direction)), 6.0);     // brighter against the sun
                o.sun = sun.color * (sun.shadowAttenuation * LE_SunShade(at) * (1.0 + through * 1.5));
                o.around = SampleSH(half3(0, 1, 0)) * 0.7 + SampleSH(half3(0, -1, 0)) * 0.3;
            #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint n = 0u; n < count; n++)
                {
                    Light l = GetAdditionalLight(n, at);
                    o.around += l.color * (min(l.distanceAttenuation, 1.0) * 0.5);
                }
            #endif
                o.air = half4(LE_AirLeft(at), smoothstep(0.12, 0.5, far));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half a = t.a * i.color.a * i.air.w;
                half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 n = LE_CardNormal(t.rg * 2.0 - 1.0, i.positionWS, i.uv, view);
                half lit = saturate(dot(n, GetMainLight().direction) * 0.5 + 0.5);
                half3 c = i.color.rgb * (i.sun * lit * lit * 0.8 + i.around * (0.65 + 0.35 * t.b));
                return half4(LE_MixAir(c, i.positionWS, i.air.rgb) * a, a);
            }
            ENDHLSL
        }
    }
}
