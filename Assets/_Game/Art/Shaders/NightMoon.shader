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
            #include "LEAtmosphere.hlsl"
            float3 _LE_MoonDir, _LE_MoonUp, _LE_MoonRight, _LE_MoonSun;
            float4 _LE_MoonAlpha; // x = lit brightness (day/night, fog), y = how much the disc hides the stars
            float _LE_MoonSize, _LE_SkyRadius;
            float _LE_MoonRed; // 0..1 lunar eclipse: the whole disc glows dull copper
            float4 _LE_MoonHalo; // x = halo strength (double full moon), y = ring radius in moon radii
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Brightness, _Earthshine;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 corner : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 corner : TEXCOORD0; float3 dir : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                // with a halo the quad grows past the ring; corner stays in moon radii
                float extent = _LE_MoonHalo.x > 0.0 ? _LE_MoonHalo.y * 1.3 : 1.0;
                float2 c = v.corner * extent;
                float3 p = _LE_MoonDir + (c.x * _LE_MoonRight + c.y * _LE_MoonUp) * _LE_MoonSize;
                o.positionCS = TransformWorldToHClip(_WorldSpaceCameraPos + p * _LE_SkyRadius * 0.96);
                o.corner = c;
                o.dir = p;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float r2 = dot(i.corner, i.corner);
                float clear = Sq(1.0 - LE_Clouds(normalize(i.dir), 0).a);
                float edge = fwidth(r2);
                float disc = 1.0 - smoothstep(1.0 - edge, 1.0, r2);
                // the ice halo: a soft glow round the disc and a thin ring, its inner edge faintly red (added light)
                float r = sqrt(r2), R = _LE_MoonHalo.y;
                float d = (r - R) / (0.05 * R);
                half3 halo = half3(0.85, 0.9, 1.0) * (exp(-d * d) + 0.25 * exp(-max(d, 0.0) * 0.6) * step(1.0, r) * smoothstep(0.55, 1.0, r / R))
                           + half3(0.35, 0.08, 0.0) * exp(-(d + 1.2) * (d + 1.2))
                           + half3(0.9, 0.92, 1.0) * 1.4 * exp(-(r - 1.0) * 1.1) * step(1.0, r);
                halo *= _LE_MoonHalo.x * _LE_MoonAlpha.x * smoothstep(-0.03, 0.01, _LE_MoonDir.y) * (1.0 - smoothstep(1.1 * R, 1.28 * R, r)); // gone before the quad's edge
                if (disc <= 0.0)
                {
                    if (_LE_MoonHalo.x <= 0.0) discard;
                    return half4(halo * clear, 0.0);
                }
                float z = sqrt(saturate(1.0 - r2));
                float3 normal = i.corner.x * _LE_MoonRight + i.corner.y * _LE_MoonUp - z * _LE_MoonDir;
                float lon = atan2(i.corner.x, z), lat = asin(clamp(i.corner.y, -1.0, 1.0));
                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(0.5 + lon / (2.0 * PI), 0.5 + lat / PI)).rgb;
                float lit = smoothstep(-0.03, 0.12, dot(normal, _LE_MoonSun));
                float horizon = smoothstep(-0.03, 0.01, _LE_MoonDir.y);
                half3 col = albedo * (lit * _Brightness * _LE_MoonAlpha.x + _Earthshine * _LE_MoonAlpha.y);
                col = lerp(col, albedo * half3(0.85, 0.3, 0.12) * (_Brightness * _LE_MoonAlpha.x * 0.45), _LE_MoonRed);
                return (half4(col, _LE_MoonAlpha.y) * disc * horizon + half4(halo * (1.0 - disc), 0.0)) * clear;
            }
            ENDHLSL
        }
    }
}
