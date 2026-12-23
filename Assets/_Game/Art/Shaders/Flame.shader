// A film of real fire (Tools/make_fire_textures.py) on particles: 8 x 8 pictures, r = brightness, g = flame here, b = heat.
// The vertex colour tints it, its alpha fades it. It gives off light and hides a little of what is behind.
Shader "Last Ember/Flame"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Film", 2D) = "black" {}
        _Glow ("Brightness", Float) = 1.6
        _Hide ("How much it hides", Range(0, 1)) = 0.35
        _Lean ("How far the wind bends it", Float) = 0.35
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LEAtmosphere.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Glow, _Hide, _Lean;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; half4 air : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(at);
                o.color = v.color;
                o.uv = v.uv;
                o.air = half4(LE_AirLeft(at), dot(_LE_Wind.xy, UNITY_MATRIX_V[0].xz) * _LE_Wind.z * _Lean);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // bend inside its own picture, never into the next one
                float2 cell = i.uv * 8.0, home = floor(cell), at = cell - home;
                at.x -= i.air.w * at.y * at.y;
                half3 f = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, (home + clamp(at, 0.01, 0.99)) / 8.0, ddx(i.uv), ddy(i.uv)).rgb;
                half h = max(f.r, 1e-4);
                half3 glow = half3(pow(h, 0.8) * 3.4, pow(h, 2.0) * 1.7, pow(h, 4.5) * 0.9);  // deep red where it cools, nearly white inside
                half a = i.color.a * f.g;
                return half4(glow * i.color.rgb * i.air.rgb * (_Glow * a), a * _Hide);
            }
            ENDHLSL
        }
    }
}
