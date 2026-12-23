// The land from the end of the real chunks out to the horizon: the same kinds of ground as close by, water where it lies
// low, and woods as a rough roof of treetops where single trees are too small to draw. Fades into the sky at the end.
Shader "Last Ember/Far Land"
{
    Properties
    {
        _GroundColor ("Colour of each kind", 2DArray) = "" {}
        _Patches ("Patches", 2D) = "grey" {}
        _Far0 ("Repeats per chunk, wide (same as the terrain)", Vector) = (9, 9, 10, 13)
        _Far1 ("", Vector) = (7, 9, 9, 9)
        _Far2 ("", Vector) = (8, 0, 0, 0)
        _Crowns ("Treetops", Color) = (0.23, 0.27, 0.17, 1)
        _CrownHeight ("Height of the woods (m)", Float) = 11
        _WoodsShade ("Sunlight lost under the trees", Range(0, 1)) = 0.6
        _Water ("Deep water", Color) = (0.13, 0.18, 0.18, 1)
        _Ice ("Ice", Color) = (0.68, 0.74, 0.78, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+60" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LEAtmosphere.hlsl"
            #include "LEGround.hlsl"
            #include "LEWater.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Far0, _Far1, _Far2;
                half4 _Crowns, _Water, _Ice;
                float _CrownHeight, _WoodsShade;
            CBUFFER_END
            float4 _LE_FarTrees; // x = where the real trees end, y = where single far trees end (m)
            float _LE_Horizon;   // m

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 ground : COLOR; float4 land : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 at : TEXCOORD1;      // xy = place in chunks, z = height of the land itself, w = woods roof 0..1
                half3 normalWS : TEXCOORD2;
                half4 ground : TEXCOORD3;
                half4 land : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 pos = TransformObjectToWorld(v.positionOS.xyz);
                float far = distance(pos.xz, _WorldSpaceCameraPos.xz);
                o.at = float4(v.positionOS.xz / LE_CHUNK, pos.y, 0.0);
                float dry = smoothstep(_LE_Water.x, _LE_Water.x + 1.5, pos.y);
                o.at.w = smoothstep(0.2, 0.55, v.land.r) * smoothstep(_LE_FarTrees.y * 0.85, _LE_FarTrees.y * 1.15, far) * dry;
                pos.y = max(pos.y, _LE_Water.x) + o.at.w * _CrownHeight;
                o.positionWS = pos;
                o.positionCS = TransformWorldToHClip(pos);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.ground = v.ground;
                o.land = v.land;
                return o;
            }

            half3 Look(uint k, float2 at)
            {
                float far = LE_Of(_Far0, _Far1, _Far2, k);
                return SAMPLE_TEXTURE2D_ARRAY(_GroundColor, sampler_GroundColor, mul(float2x2(far, 4.0, -4.0, far), at), k).rgb;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 pos = i.positionWS, ray = pos - _WorldSpaceCameraPos;
                float dist = length(ray);
                float3 v = -ray / dist;
                Light sun = GetMainLight();
                sun.color *= LE_SunShade(pos);
                half3 c;
                float deep = _LE_Water.x - i.at.z;
                [branch] if (deep > 0.0 && _LE_Water.y < 0.5) c = LE_FarWater(pos, v, sun, _Water.rgb);
                else
                {
                    half4 wide = SAMPLE_TEXTURE2D(_Patches, sampler_Patches, pos.xz * 0.0131);
                    half4 near = SAMPLE_TEXTURE2D(_Patches, sampler_Patches, i.at.xy * 14.0);
                    half4 land = i.land;
                    half cover = _LE_Ground.x, from = (1.0 - land.a) * 0.8;
                    half snow = smoothstep(from, from + 0.2, cover) * lerp(0.35, 1.0, land.a);
                    LEGroundMix m = LE_MixGround(i.ground / max(dot(i.ground, 1.0), 0.01), land, wide, near, false);
                    half3 tint = LE_GrassTint(saturate(land.b * 0.8 + (wide.r - 0.5) * 0.5 + (near.g - 0.5) * 0.25));
                    half3 albedo = 0; half sum = 0;
                    [unroll] for (int q = 0; q < 3; q++)
                        [branch] if (m.weight[q] > 0.05)
                        {
                            uint k = m.slice[q];
                            half3 l = Look(k, i.at.xy);
                            if (k == LE_GRASS || k == LE_TUNDRA) l *= tint;
                            albedo += l * m.weight[q]; sum += m.weight[q];
                        }
                    albedo *= lerp(0.80, 1.18, wide.g * 0.6 + near.r * 0.4) / max(sum, 0.01);
                    albedo *= lerp(1.0, 0.52, saturate(max(land.g * 1.1, _LE_Ground.y)));
                    half3 white = Look(LE_SNOW, i.at.xy);
                    [branch] if (snow > 0.01) albedo = lerp(albedo, white, snow);
                    half shade = 1.0 - _WoodsShade * smoothstep(0.2, 0.55, land.r);
                    half3 n = normalize(i.normalWS);
                    half up = 1.0;

                    // the roof of the woods: tops in the light, dark gaps between them
                    [branch] if (i.at.w > 0.01)
                    {
                        half4 tops = SAMPLE_TEXTURE2D(_Patches, sampler_Patches, i.at.xy * 5.0 + 0.37);
                        half4 fine = SAMPLE_TEXTURE2D(_Patches, sampler_Patches, i.at.xy * 23.0);
                        half high = saturate(tops.b * 0.5 + fine.b * 0.8 - 0.15);
                        half3 crowns = _Crowns.rgb * lerp(half3(0.85, 0.95, 1.0), half3(1.15, 1.05, 0.8), wide.r) * lerp(0.35, 1.35, high);
                        crowns = lerp(crowns, white, cover * 0.55 * high);
                        albedo = lerp(albedo, crowns, i.at.w);
                        shade = lerp(shade, 1.0, i.at.w);
                        up = lerp(1.0, lerp(0.45, 1.0, high), i.at.w);
                        n = normalize(n + half3(fine.r - 0.5, 0.0, fine.g - 0.5) * (2.4 * i.at.w));
                    }
                    [branch] if (deep > 0.0) { albedo = lerp(_Ice.rgb * lerp(0.85, 1.1, near.r), white, saturate(cover * 1.2)); n = half3(0, 1, 0); shade = 1.0; }
                    c = albedo * (sun.color * (saturate(dot(n, sun.direction)) * shade) + SampleSH(n) * up);
                }
                c = LE_ApplyAir(c, pos);
                return half4(lerp(c, LE_SkyColor(-v), smoothstep(0.78, 1.0, dist / _LE_Horizon)), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
