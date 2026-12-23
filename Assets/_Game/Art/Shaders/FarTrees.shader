// Trees too far away to be real ones: a flat picture of the tree, taken from eight sides, that always faces the eye.
// Every tree is four points at its foot; TEXCOORD0 = (kind * 4 + corner, turn 0..1, width, height).
Shader "Last Ember/Far Trees"
{
    Properties
    {
        [NoScaleOffset] _Color ("Colour, a = tree", 2D) = "white" {}
        [NoScaleOffset] _Shape ("Which way it faces, a = light that gets in", 2D) = "bump" {}
        _Bare ("Row shown in winter for each kind, 8 at most (-1 = stays green)", Vector) = (-1, -1, 6, -1)
        _Bare2 ("", Vector) = (-1, 7, 0, 0)
        _Rows ("Rows in the pictures", Float) = 8
        _Through ("Light through the leaves", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LEAtmosphere.hlsl"
            #include "LEPlant.hlsl"

            TEXTURE2D(_Color); SAMPLER(sampler_Color);
            TEXTURE2D(_Shape); SAMPLER(sampler_Shape);
            CBUFFER_START(UnityPerMaterial)
                float4 _Bare, _Bare2;
                float _Rows, _Through;
            CBUFFER_END
            float4 _LE_FarTrees; // x = where the real trees end, y = where single far trees end (m)

            struct Attributes { float4 positionOS : POSITION; float4 data : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                nointerpolation half4 turn : TEXCOORD2;   // xy = sine, cosine of the tree's turn, z = its luck 0..1, w = leaf tree
                half3 light : TEXCOORD3;                  // sunlight here
            };

            #define VIEWS 8.0

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                uint id = (uint)(v.data.x + 0.5), kind = id >> 2, corner = id & 3u;
                float3 foot = TransformObjectToWorld(v.positionOS.xyz);
                float2 to = _WorldSpaceCameraPos.xz - foot.xz;
                float dist = length(to);
                if (dist < _LE_FarTrees.x - 2.0 || dist > _LE_FarTrees.y) { o.positionCS = float4(0, 0, -10, 1); return o; }
                to /= max(dist, 0.01);
                float side = corner >= 2u ? 0.5 : -0.5, top = corner & 1u;
                float luck = LE_Luck(foot);
                float3 pos = foot + float3(-to.y, 0, to.x) * (side * v.data.z) + float3(0, top * v.data.w, 0);
                float bare = kind < 4u ? _Bare[kind] : _Bare2[kind - 4u];
                bool leafTree = bare >= 0.0;
                float row = leafTree && LE_LeavesLeft(luck) < 0.35 ? bare : kind;
                float turn = v.data.y * 6.2831853;
                float seen = floor(frac((atan2(to.x, to.y) - turn) / 6.2831853) * VIEWS + 0.5);
                seen = seen >= VIEWS ? 0.0 : seen;
                o.uv = float2((seen + 0.5 + side * 0.985) / VIEWS, 1.0 - (row + 1.0 - lerp(0.004, 0.996, top)) / _Rows);
                o.positionWS = pos;
                o.positionCS = TransformWorldToHClip(pos);
                sincos(turn, o.turn.x, o.turn.y);
                o.turn.z = luck; o.turn.w = leafTree && row == kind;
                o.light = _MainLightColor.rgb * LE_SunShade(foot);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_Color, sampler_Color, i.uv);
                clip(t.a - 0.4);
                half4 s = SAMPLE_TEXTURE2D(_Shape, sampler_Shape, i.uv);
                half3 n = s.xyz * 2.0 - 1.0;
                n = normalize(half3(n.x * i.turn.y + n.z * i.turn.x, n.y, -n.x * i.turn.x + n.z * i.turn.y));
                half3 albedo = LE_LeafColor(t.rgb, i.turn.z, i.turn.w) * lerp(0.82, 1.18, i.turn.z);
                half snow = LE_SnowOn(n, 0.75) * s.a;
                albedo = lerp(albedo, LE_SNOW_COLOR, snow);
                half3 l = _MainLightPosition.xyz;
                float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                half facing = dot(n, l);
                half3 sun = i.light * (saturate(facing * 0.75 + 0.25) * lerp(0.35, 1.0, s.a)
                    + _Through * (1.0 - snow) * pow(saturate(dot(-v, l)), 4.0) * saturate(0.8 - facing) * s.a);
                half3 c = albedo * (sun + SampleSH(n) * s.a);
                return half4(LE_ApplyAir(c, i.positionWS), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
