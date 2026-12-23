// Leaves, needles, grass: pictures of twigs on a few triangles. They move in the wind, glow when the sun is behind them,
// turn and fall with the seasons and carry snow.
Shader "Last Ember/Plant"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Colour, a = plant", 2D) = "white" {}
        [HideInInspector] _BaseMap_ST ("", Vector) = (1, 1, 0, 0)
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _Shape ("Relief xy, z = number of the leaf (0 = wood or needles)", 2D) = "bump" {}
        _Cutoff ("Cutoff", Range(0, 1)) = 0.4
        _Round ("Lit like one round crown", Range(0, 1)) = 0.6
        _Through ("Colour of light that shines through", Color) = (0.5, 0.6, 0.2, 1)
        _Shine ("Smoothness", Range(0, 1)) = 0.2
        _SnowHold ("How well snow lies on it", Range(0, 1)) = 0.8
        _Give ("How far the wind moves its top (m)", Range(0, 2)) = 0.5
        _Loose ("How far single twigs flutter (m)", Range(0, 0.1)) = 0.02
        [Toggle(_GRASS)] _Grass ("Coloured like the grass on the ground here", Float) = 0
        [Toggle(_LOW)] _Low ("Small plant: ends with the grass, sinks in snow, gives way to the player", Float) = 0
    }
    HLSLINCLUDE
    #pragma target 4.5
    #pragma multi_compile_instancing
    #pragma shader_feature_local _GRASS
    #pragma shader_feature_local_vertex _LOW
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "LEAtmosphere.hlsl"
    #include "LEGround.hlsl"
    #include "LEPlant.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_Shape);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor, _Through;
        float _Cutoff, _Round, _Shine, _SnowHold, _Give, _Loose, _Grass, _Low;
    CBUFFER_END

    #define LE_SHADOW_NORMAL 0.0
    float4 _LE_FarTrees;    // z = where the grass ends (m)

    float3 LE_Move(float3 pos, float3 foot, half4 color)
    {
    #ifdef _LOW
        float3 up = normalize(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
        float high = dot(pos - foot, up);
        // it rises out of the ground where the grass begins, so nothing pops up, and stands deep in snow
        float far = length(foot.xz - _WorldSpaceCameraPos.xz) / max(_LE_FarTrees.z, 1.0);
        float left = _LE_Ground.w * (1.0 - smoothstep(0.7, 1.0, far + (LE_Luck(foot) - 0.5) * 0.2));
        // you push it aside where you stand
        float2 away = pos.xz - _WorldSpaceCameraPos.xz;
        float near = length(away), above = _WorldSpaceCameraPos.y - foot.y;
        float press = saturate(1.0 - near / 0.75) * step(0.0, above) * step(above, 2.4);
        pos -= up * (high * (1.0 - left * (1.0 - 0.6 * press)));
        pos.xz += away * (press * 0.5 * color.g / max(near, 0.05));
    #endif
        return LE_Sway(pos, foot, color.g, _Give, _Loose);
    }

    // leaves fall one by one: each has its own number (0.25..1), wood and needles have 0
    half LE_LeafStays(half number, float luck)
    {
        half left = LE_LeavesLeft(luck);
        return number < 0.12 || left > 0.995 ? 1.0 : saturate((left * 1.15 - (number - 0.25) / 0.75) * 6.0 + 0.5);
    }

    void LE_Cut(float3 uv)
    {
        half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv.xy).a;
    #ifndef _GRASS
        a *= LE_LeafStays(SAMPLE_TEXTURE2D(_Shape, sampler_BaseMap, uv.xy).b, uv.z);
    #endif
        clip(a - _Cutoff);
    }
    ENDHLSL

    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off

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
            #define LE_THROUGH
            #include "LELighting.hlsl"
            #include "LEObject.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 airLeft : TEXCOORD3;              // light left after the air, a = sunlight under the clouds
                half4 airAdd : TEXCOORD4;               // colour of the air, a = sky light that gets in
                half4 tint : TEXCOORD5;                 // colour of the plant here, a = its luck
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float3 foot = LE_Foot();
                o.positionWS = LE_Move(TransformObjectToWorld(v.positionOS.xyz), foot, v.color);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                float3 left = LE_AirLeft(o.positionWS);
                o.airLeft = half4(left, LE_SunShade(o.positionWS));
                o.airAdd = half4(LE_MixAir(0, o.positionWS, left), v.color.r);
                float luck = LE_Luck(foot);
                half3 tint = lerp(0.82, 1.18, luck);
            #ifdef _GRASS
                half4 land = LE_Land(foot.xz);
                tint = LE_GrassTint(saturate(land.b * 0.8 + (frac(luck * 7.3 + v.color.b) - 0.5) * 0.4)) * lerp(0.82, 1.18, v.color.b) * (1.0 - 0.3 * land.r);
            #endif
                o.tint = half4(tint * _BaseColor.rgb, luck);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 crown = normalize(i.normalWS);
                half inside = i.airAdd.a;
            #ifdef _GRASS   // there is a lot of it on the screen, so it does only what one can see
                clip(t.a - _Cutoff);
                half leafy = 0.0;
                half3 albedo = t.rgb * i.tint.rgb, card = crown;
            #else
                half3 shape = SAMPLE_TEXTURE2D(_Shape, sampler_BaseMap, i.uv).rgb;
                clip(t.a * LE_LeafStays(shape.b, i.tint.a) - _Cutoff);
                half leafy = saturate(shape.b * 6.0);
                half3 albedo = LE_LeafColor(t.rgb, frac(i.tint.a + shape.b * 0.35), leafy) * i.tint.rgb;
                half3 card = LE_CardNormal(shape.rg * 2.0 - 1.0, i.positionWS, i.uv, GetWorldSpaceNormalizeViewDir(i.positionWS));
            #endif
                half snow = LE_SnowOn(normalize(crown + half3(0.0, 0.35, 0.0) + card * 0.5), _SnowHold) * saturate(inside * 1.4) * (1.0 - leafy);

                LESurface s;
                s.albedo = lerp(albedo, LE_SNOW_COLOR, snow);
                s.normal = normalize(lerp(card, crown, _Round));
                s.smoothness = min(_Shine + _LE_Ground.y * 0.2, 0.34);
                s.occlusion = inside;
                s.through = albedo * _Through.rgb * (inside * (1.0 - snow) * 2.0);
                s.sun = i.airLeft.a;
                s.open = lerp(0.35, 1.0, inside);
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
