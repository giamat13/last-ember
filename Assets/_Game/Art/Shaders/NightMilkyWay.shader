Shader "Last Ember/Night Milky Way"
{
    // The Milky Way glow along the real galactic plane (galactic pole and centre in J2000), with the dark dust rift.
    Properties
    {
        _Brightness ("Brightness", Float) = 0.028
        _NoiseScale ("Cloud scale", Float) = 9
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-30" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
            float _LE_SkyRadius, _LE_Night, _LE_MoonGlow;
            CBUFFER_START(UnityPerMaterial)
                float _Brightness, _NoiseScale;
            CBUFFER_END
            static const float3 GalPole = float3(-0.867666, -0.198076, 0.455984);
            static const float3 GalCentre = float3(-0.054876, -0.873437, -0.483835);
            static const float3 GalY = float3(0.494106, -0.444830, 0.746983);
            struct Attributes { float3 dirOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dirOS : TEXCOORD0; float3 dir : TEXCOORD1; };

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 d = normalize(mul((float3x3)_LE_SkyRot, v.dirOS));
                o.positionCS = TransformWorldToHClip(_WorldSpaceCameraPos + d * _LE_SkyRadius * 0.98);
                o.dirOS = v.dirOS;
                o.dir = d;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.dirOS);
                float b = asin(clamp(dot(n, GalPole), -1.0, 1.0));
                float l = atan2(dot(n, GalY), dot(n, GalCentre));
                float band = exp(-b * b / 0.018) * (0.3 + 0.7 * exp(-l * l / 1.2));
                float bulge = exp(-(l * l + 4.0 * b * b) / 0.09);
                float clouds = Noise(n * _NoiseScale) * 0.6 + Noise(n * _NoiseScale * 2.3) * 0.4;
                float rift = saturate(1.0 - 0.6 * exp(-(b - 0.02) * (b - 0.02) / 0.003) * (0.5 + clouds) * smoothstep(1.8, 0.3, abs(l)));
                float glow = (band + 0.7 * bulge) * rift * (0.15 + 1.3 * clouds * clouds);
                half3 col = lerp(half3(0.6, 0.65, 0.8), half3(0.95, 0.85, 0.7), saturate(bulge * 1.5));
                return half4(col * glow * _Brightness * _LE_Night * (1.0 - 0.8 * _LE_MoonGlow) * smoothstep(0.0, 0.3, i.dir.y) * (1.0 - LE_Clouds(normalize(i.dir), 0).a), 0);
            }
            ENDHLSL
        }
    }
}
