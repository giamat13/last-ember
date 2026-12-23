// Sunlight made visible by the air: walks from the eye into the picture and adds light wherever the sun reaches the air.
// Trees and rocks leave dark gaps, which is what makes shafts. Part of the advanced shaders (URP_Renderer_High).
Shader "Hidden/Last Ember/Sun Shafts"
{
    Properties
    {
        _Air ("Light caught per metre", Float) = 0.0026
        _Reach ("Farthest metre looked at", Float) = 70
        _Most ("Strongest glow", Float) = 0.16
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend One One
        Pass
        {
            Name "SunShafts"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "LEAtmosphere.hlsl"

            float _Air, _Reach, _Most, _LE_ShaftSteps;

            half4 Frag(Varyings i) : SV_Target
            {
                float depth = SampleSceneDepth(i.texcoord);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 end = ComputeWorldSpacePosition(i.texcoord, depth, UNITY_MATRIX_I_VP), eye = _WorldSpaceCameraPos;
                float3 ray = end - eye; float len = length(ray); ray /= max(len, 1e-4); len = min(len, _Reach);
                int steps = (int)_LE_ShaftSteps;
                if (steps < 1 || _LE_Mist.z > 0.5) return 0;
                float dt = len / steps, t = dt * LE_Noise(i.positionCS.xy), sum = 0;
                [loop] for (int s = 0; s < steps; s++, t += dt)
                {
                    float3 p = eye + ray * t;
                    float lit = MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
                    // low mist catches more light than clear air
                    sum += lit * (1.0 + 60.0 * min(_LE_AirDensity.a * exp(-max((p.y - _LE_Mist.x) * _LE_Mist.y, -2.0)), 0.1));
                }
                // air throws most of the light onwards: shafts are strong towards the sun, faint away from it
                float mu = dot(ray, _MainLightPosition.xyz), g = 0.6;
                float phase = 0.08 + (1.0 - g * g) / pow(max(1.0 + g * g - 2.0 * g * mu, 1e-3), 1.5);
                float glow = sum * dt * _Air * phase;
                glow *= _Most / (glow + _Most);   // levels off softly, so the sun never bleaches the picture
                return half4(_MainLightColor.rgb * (glow * _LE_CloudMix.y), 0);
            }
            ENDHLSL
        }
    }
}
