Shader "Last Ember/Night Stars"
{
    // Real catalogue stars as tiny camera-facing points far around the camera. Positions are J2000 directions,
    // turned to the sky of the moment by _LE_SkyRot (set by NightSky).
    Properties
    {
        _Brightness ("Brightness", Float) = 2.0
        _Contrast ("Magnitude contrast", Range(0.3, 1)) = 0.75
        _SizePx ("Size (pixels)", Float) = 1.3
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "LEAtmosphere.hlsl"
            float4x4 _LE_SkyRot;
            float _LE_SkyRadius, _LE_Night, _LE_MagLimit, _LE_Twinkle;
            CBUFFER_START(UnityPerMaterial)
                float _Brightness, _Contrast, _SizePx;
            CBUFFER_END
            struct Attributes { float3 dirOS : POSITION; float2 corner : TEXCOORD0; float3 data : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 corner : TEXCOORD0; half3 color : TEXCOORD1; };

            half3 StarColor(float bv)
            {
                float t = saturate((bv + 0.3) / 1.9); // blue-white (hot) .. orange (cool)
                half3 c = t < 0.35 ? lerp(half3(0.72, 0.8, 1.0), half3(1, 1, 1), t / 0.35)
                                   : lerp(half3(1, 1, 1), half3(1.0, 0.72, 0.48), (t - 0.35) / 0.65);
                return c;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 d = normalize(mul((float3x3)_LE_SkyRot, v.dirOS));
                float mag = v.data.x;
                float b = pow(10.0, -0.4 * (mag - 1.0) * _Contrast);
                b *= smoothstep(-0.01, 0.25, d.y);                                  // thicker air near the horizon
                b *= 1.0 + _LE_Twinkle * 0.3 * (1.0 - saturate(d.y * 2.0)) * sin(_Time.y * (4.0 + v.data.z * 6.0) + v.data.z * 60.0);
                float show = mag <= _LE_MagLimit ? 1.0 : 0.0;
                float pixelAngle = 2.0 / (UNITY_MATRIX_P._m11 * _ScreenParams.y);
                float halfPx = _SizePx * (0.8 + 0.6 * sqrt(min(b, 6.0))) * show;
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 p = _WorldSpaceCameraPos + (d + (v.corner.x * right + v.corner.y * up) * halfPx * pixelAngle) * _LE_SkyRadius;
                o.positionCS = TransformWorldToHClip(p);
                o.corner = v.corner;
                o.color = StarColor(v.data.y) * (min(b, 4.0) * _Brightness * _LE_Night * show * (1.0 - LE_Clouds(d, 0).a));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half g = exp(-dot(i.corner, i.corner) * 3.0);
                return half4(i.color * g, 0);
            }
            ENDHLSL
        }
    }
}
