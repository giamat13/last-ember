// Everything made by hand or alive: tools, structures, food, animals, people. The names of its values are those of URP
// Lit, so code that tints a thing works the same; the light, the air, rain and snow are those of the world around it.
Shader "Last Ember/Thing"
{
    Properties
    {
        [MainTexture] _BaseMap ("Colour, a = smoothness (solid) or coverage (cut out)", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] [Normal] _BumpMap ("Relief", 2D) = "bump" {}
        _BumpScale ("Relief strength", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
        _Metallic ("Metal", Range(0, 1)) = 0
        [NoScaleOffset] _EmissionMap ("Glow", 2D) = "white" {}
        [HDR] _EmissionColor ("Glow tint", Color) = (0, 0, 0, 1)
        _Soft ("Light round the edge of the shade (skin, fur)", Color) = (0, 0, 0, 0)
        _Fuzz ("Light caught by fine hair at the rim", Range(0, 2)) = 0
        _SnowHold ("How well snow lies on it (0 = carried or alive)", Range(0, 1)) = 0
        _PointTint ("Coloured by the points of the mesh (loose fur)", Range(0, 1)) = 0
        _Cutoff ("Cut out below", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Hidden side", Float) = 2
    }
    HLSLINCLUDE
    #pragma target 3.5
    #pragma multi_compile_instancing
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
    #include "LEAtmosphere.hlsl"
    #include "LEGround.hlsl"
    #include "LEPlant.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap);
    TEXTURE2D(_EmissionMap);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor, _EmissionColor, _Soft;
        float _BumpScale, _Smoothness, _Metallic, _Fuzz, _SnowHold, _PointTint, _Cutoff, _Cull;
    CBUFFER_END

    #define LE_SHADOW_NORMAL 1.0
    float3 LE_Move(float3 pos, float3 foot, half4 color) { return pos; }
    void LE_Cut(float3 uv)
    {
    #ifdef _ALPHATEST_ON
        clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv.xy).a * _BaseColor.a - _Cutoff);
    #endif
    }
    ENDHLSL

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull [_Cull]

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #define LE_THING
            #include "LELighting.hlsl"
            #include "LEObject.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                half4 airLeft : TEXCOORD4;              // light left after the air, a = sunlight under the clouds
                half3 airAdd : TEXCOORD5;
                half3 tint : TEXCOORD6;
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                float3 left = LE_AirLeft(o.positionWS);
                o.airLeft = half4(left, LE_SunShade(o.positionWS));
                o.airAdd = LE_MixAir(0, o.positionWS, left);
                o.tint = lerp(1.0, v.color.rgb * 2.0, _PointTint); // the grey locks are half bright
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
            #ifdef _ALPHATEST_ON
                clip(base.a * _BaseColor.a - _Cutoff);
            #endif
                half3 albedo = base.rgb * _BaseColor.rgb * i.tint;
            #ifdef _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
                half smooth = base.a * _Smoothness;
            #else
                half smooth = _Smoothness;
            #endif

                half3 flat3 = normalize(i.normalWS) * (front || _Fuzz > 0.0 ? 1.0 : -1.0); // a lock of fur is lit as the coat it lies on
                half3 slope = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, i.uv), _BumpScale);
                half3 side = i.tangentWS.xyz, up = cross(flat3, side) * i.tangentWS.w; // zero when the mesh has no tangents
                half3 n = normalize(flat3 * max(slope.z, 0.05) + side * slope.x + up * slope.y);

                half wet = _LE_Ground.y;
                albedo *= 1.0 - 0.3 * wet;
                half snow = _SnowHold > 0.0 ? LE_SnowOn(normalize(flat3 + n * 0.6), _SnowHold) : 0.0;
                half rim = 1.0 - saturate(dot(n, GetWorldSpaceNormalizeViewDir(i.positionWS)));

                LESurface s;
                s.albedo = lerp(albedo * (1.0 + _Fuzz * rim * rim), LE_SNOW_COLOR, snow);
                s.normal = lerp(n, flat3, snow * 0.6);
                s.smoothness = lerp(smooth, 0.55, wet * 0.5 * (1.0 - snow));
                s.occlusion = 1.0;
                s.through = 0;
                s.sun = i.airLeft.a;
                s.open = 1.0;
                s.soft = _Soft.rgb;
                s.metal = _Metallic * (1.0 - snow);
                half3 c = LE_Light(s, i.positionWS, GetNormalizedScreenSpaceUV(i.positionCS));
            #ifdef _EMISSION
                c += SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, i.uv).rgb * _EmissionColor.rgb;
            #endif
                return half4(c * i.airLeft.rgb + i.airAdd, 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define LE_PASS_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LEObject.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #define LE_PASS_DEPTH
            #include "LEObject.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #define LE_PASS_NORMALS
            #include "LEObject.hlsl"
            ENDHLSL
        }
    }
    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
