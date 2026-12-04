Shader "Last Ember/Night Moon"
{
    // The moon disc: a lit sphere drawn on a camera-facing quad. Its texture is the real near side, the lit part
    // faces the sun (so the phase is right), lunar north points at the celestial pole.
    Properties
    {
        _MainTex ("Moon map (equirectangular)", 2D) = "white" {}
        _Brightness ("Brightness", Float) = 2.2
        _Earthshine ("Earthshine", Float) = 0.025
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float3 _LE_MoonDir, _LE_MoonUp, _LE_MoonRight, _LE_MoonSun;
            float4 _LE_MoonAlpha; // x = lit brightness (day/night, fog), y = how much the disc hides the stars
            float _LE_MoonSize, _LE_SkyRadius;
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Brightness, _Earthshine;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 corner : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 corner : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = _LE_MoonDir + (v.corner.x * _LE_MoonRight + v.corner.y * _LE_MoonUp) * _LE_MoonSize;
                o.positionCS = TransformWorldToHClip(_WorldSpaceCameraPos + p * _LE_SkyRadius * 0.96);
                o.corner = v.corner;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float r2 = dot(i.corner, i.corner);
                float edge = fwidth(r2);
                float disc = 1.0 - smoothstep(1.0 - edge, 1.0, r2);
                if (disc <= 0.0) discard;
                float z = sqrt(saturate(1.0 - r2));
                float3 normal = i.corner.x * _LE_MoonRight + i.corner.y * _LE_MoonUp - z * _LE_MoonDir;
                float lon = atan2(i.corner.x, z), lat = asin(clamp(i.corner.y, -1.0, 1.0));
                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(0.5 + lon / (2.0 * PI), 0.5 + lat / PI)).rgb;
                float lit = smoothstep(-0.03, 0.12, dot(normal, _LE_MoonSun));
                float horizon = smoothstep(-0.03, 0.01, _LE_MoonDir.y);
                half3 col = albedo * (lit * _Brightness * _LE_MoonAlpha.x + _Earthshine * _LE_MoonAlpha.y);
                return half4(col, _LE_MoonAlpha.y) * disc * horizon;
            }
            ENDHLSL
        }
    }
}
