// Bark, rocks, dead wood: solid things outdoors. Moss grows near the ground, rain makes them dark, snow lies on top.
Shader "Last Ember/Lit"
{
    Properties
    {
        _BaseMap ("Colour", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _Shape ("Relief xy, z = light that gets in", 2D) = "bump" {}
        _Relief ("Relief strength", Range(0, 2)) = 1
        _Shine ("Smoothness", Range(0, 1)) = 0.15
        _Upper ("Tint high up on the trunk, a = where it starts (0..1)", Color) = (1, 1, 1, 1)
        _Moss ("Moss near the ground", Range(0, 1)) = 0
        _MossHeight ("Height of the moss (m)", Range(0.1, 5)) = 0.8
        _SnowHold ("How well snow lies on it", Range(0, 1)) = 1
        _Give ("How far the wind moves its top (m, 0 = stands still)", Range(0, 2)) = 0
        [HideInInspector] _Cutoff ("", Float) = 0
    }
    HLSLINCLUDE
    #pragma target 4.5
    #pragma multi_compile_instancing
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "LEAtmosphere.hlsl"
    #include "LEGround.hlsl"
    #include "LEPlant.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_Shape);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor, _Upper;
        float _Relief, _Shine, _Moss, _MossHeight, _SnowHold, _Give, _Cutoff;
    CBUFFER_END

    #define LE_SHADOW_NORMAL 1.0
    float3 LE_Move(float3 pos, float3 foot, half4 color) { return _Give > 0.0 ? LE_Sway(pos, foot, color.g, _Give, 0.0) : pos; }
    void LE_Cut(float3 uv) { }
    ENDHLSL

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "LELighting.hlsl"
            #include "LEObject.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 uv : TEXCOORD1;                  // z = height above the foot (m), w = how far up (0..1)
                half4 normalWS : TEXCOORD2;             // w = sky light that gets in
                half4 tangentWS : TEXCOORD3;
                half4 airLeft : TEXCOORD4;              // light left after the air, a = sunlight under the clouds
                half4 airAdd : TEXCOORD5;               // a = how mossy this place is
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float3 foot = LE_Foot();
                float3 pos = TransformObjectToWorld(v.positionOS.xyz);
                o.uv = float4(TRANSFORM_TEX(v.uv, _BaseMap), pos.y - foot.y, v.color.g);
                o.positionWS = LE_Move(pos, foot, v.color);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = half4(TransformObjectToWorldNormal(v.normalOS), v.color.r);
                o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                float3 left = LE_AirLeft(o.positionWS);
                o.airLeft = half4(left, LE_SunShade(o.positionWS));
                o.airAdd = half4(LE_MixAir(0, o.positionWS, left), lerp(0.4, 1.0, LE_Land(foot.xz).r));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).rgb;
                half3 shape = SAMPLE_TEXTURE2D(_Shape, sampler_BaseMap, i.uv.xy).rgb;
                half grain = dot(albedo, half3(0.3, 0.6, 0.1));
                albedo *= _BaseColor.rgb * lerp(half3(1, 1, 1), _Upper.rgb, smoothstep(-0.1, 0.1, i.uv.w - _Upper.a + (shape.b - 0.5) * 0.15));

                half3 flat3 = normalize(i.normalWS.xyz);
                half2 slope = (shape.rg * 2.0 - 1.0) * _Relief;
                half3 side = normalize(i.tangentWS.xyz), up = cross(flat3, side) * i.tangentWS.w;
                half3 n = normalize(flat3 + side * slope.x + up * slope.y);

                // moss: near the ground, on top of things, more on the north side
                half moss = _Moss * i.airAdd.a * smoothstep(0.35, 0.75, 1.0 - i.uv.z / _MossHeight + n.y * 0.35 + flat3.z * 0.22 + (shape.b - 0.6) * 0.8);
                albedo = lerp(albedo, half3(0.105, 0.125, 0.030) * (0.55 + 0.9 * shape.b), moss * 0.85);

                half wet = _LE_Ground.y;
                albedo *= 1.0 - 0.42 * wet;
                half snow = LE_SnowOn(normalize(flat3 + n * 0.6), _SnowHold);

                LESurface s;
                s.albedo = lerp(albedo, LE_SNOW_COLOR, snow);
                s.normal = lerp(n, flat3, snow * 0.6);
                s.smoothness = lerp(_Shine * (1.0 - moss), 0.55, wet * 0.8 * (1.0 - snow));
                s.occlusion = i.normalWS.w * lerp(1.0, shape.b, 0.8 * (1.0 - snow));
                s.through = 0;
                s.sun = i.airLeft.a;
                s.open = i.normalWS.w;
                half3 c = LE_Light(s, i.positionWS, GetNormalizedScreenSpaceUV(i.positionCS));
                return half4(c * i.airLeft.rgb + i.airAdd.rgb, 1.0);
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
            #define LE_PASS_NORMALS
            #include "LEObject.hlsl"
            ENDHLSL
        }
    }
    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
