Shader "Last Ember/Sky"
{
    // The sky behind everything: the air's colour, the sun's disc and the clouds, from the maps SkyRenderer draws.
    Properties
    {
        _SunSize ("Sun Radius (degrees)", Float) = 0.42
        _SunBrightness ("Sun Disc Brightness", Float) = 45
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "LEAtmosphere.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _SunSize, _SunBrightness;
            CBUFFER_END
            float4 _LE_SunTo;
            float4 _LE_SunDisc; // rgb = colour of the sun through the air

            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.dir = positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 c = LE_SkyColor(d);
                // the disc is darker towards its edge
                float off = length(cross(d, _LE_SunTo.xyz)) / radians(_SunSize);
                float disc = (1.0 - smoothstep(0.92, 1.0, off)) * step(0.0, dot(d, _LE_SunTo.xyz)) * smoothstep(-0.004, 0.002, d.y);
                c += _LE_SunDisc.rgb * (_SunBrightness * disc * (0.4 + 0.6 * sqrt(saturate(1.0 - off * off))));
                half4 clouds = LE_Clouds(d, 0);
                c = c * (1.0 - clouds.a) + clouds.rgb;
                c *= 1.0 + (LE_Noise(i.positionCS.xy) - 0.5) * 0.03; // hides the steps between dark shades
                return half4(max(c, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
