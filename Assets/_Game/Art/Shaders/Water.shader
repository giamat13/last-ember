Shader "Last Ember/Water"
{
    // Open water of rivers and lakes (#18, #154).
    // The water mesh carries, per vertex, the river current (UV1.xy, m/s) and the depth below the water level
    // (UV1.z = 1 - depth / 4, so a mesh without it reads as deep water). Ripples drift with the current, or with the
    // wind on still water; the shallows are clear, deep water dark; foam gathers at the banks and in fast water.
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.17, 0.25, 0.2, 1)
        _DeepColor ("Deep Color", Color) = (0.015, 0.06, 0.07, 1)
        _Absorb ("Absorption (per m of water seen through)", Float) = 1.1
        _MinAlpha ("Least Opacity", Range(0, 1)) = 0.12
        [Normal] _NormalMap ("Ripples (normal map)", 2D) = "bump" {}
        _NormalTile ("Ripple Size (m per repeat)", Float) = 7
        _DetailTile ("Small Ripple Size (m per repeat)", Float) = 1.9
        _NormalStrength ("Ripple Strength", Range(0, 2)) = 0.6
        _CalmStrength ("Ripple Strength On Calm Still Water", Range(0, 1)) = 0.3
        _FlowCycle ("Ripple Flow Cycle (s)", Float) = 2.2
        _FoamMap ("Foam", 2D) = "white" {}
        _FoamTile ("Foam Size (m per repeat)", Float) = 2.5
        _FoamColor ("Foam Color", Color) = (0.86, 0.89, 0.88, 1)
        _ShoreFoamDepth ("Foam At The Bank Up To Depth (m)", Float) = 0.22
        _RapidSpeed ("Foam In Current Faster Than (m/s)", Float) = 1.6
        _ContactFoam ("Foam Around Rocks Up To (m)", Float) = 0.25
        _Gloss ("Sun Glint Sharpness", Float) = 900
        _SpecStrength ("Sun Glint Strength", Float) = 6
        _ReflectStrength ("Sky Reflection", Range(0, 1.5)) = 1
        _RainRippleTile ("Rain Ripple Spacing (m)", Float) = 0.6
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            // set by the quality settings when the camera keeps a depth texture (Medium and up)
            #pragma multi_compile _ LE_WATER_DEPTH
            // advanced shaders: the water mirrors and bends the picture behind it
            #pragma multi_compile_fragment _ LE_ADVANCED
            #if defined(LE_ADVANCED) && !defined(LE_WATER_DEPTH)
            #define LE_WATER_DEPTH
            #endif
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LEAtmosphere.hlsl"
            #include "LEWater.hlsl"
            #if defined(LE_WATER_DEPTH)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif
            #if defined(LE_ADVANCED)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #endif

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _FoamColor;
                float4 _NormalMap_ST, _FoamMap_ST;
                float _Absorb, _MinAlpha, _NormalTile, _DetailTile, _NormalStrength, _CalmStrength, _FlowCycle;
                float _FoamTile, _ShoreFoamDepth, _RapidSpeed, _ContactFoam, _Gloss, _SpecStrength, _ReflectStrength, _RainRippleTile;
            CBUFFER_END
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            TEXTURE2D(_FoamMap); SAMPLER(sampler_FoamMap);
            float _LE_Rain;    // 0..1 (WeatherSystem)

            struct Attributes { float4 positionOS : POSITION; float3 flowDepth : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 flowDepth : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.flowDepth = input.flowDepth;
                o.eyeDepth = -p.positionVS.z;
                return o;
            }

            float Hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }

            // two samples of a texture sliding with the current, crossfaded so it never stretches (flow map)
            half4 FlowSample(TEXTURE2D_PARAM(tex, samp), float2 uv, float2 flowUv, float phase0, float phase1, float blend)
            {
                half4 a = SAMPLE_TEXTURE2D(tex, samp, uv - flowUv * phase0);
                half4 b = SAMPLE_TEXTURE2D(tex, samp, uv - flowUv * phase1 + 0.5);
                return lerp(a, b, blend);
            }

            // rings spreading from raindrops: one drop per cell, each at its own moment
            float2 RainRipples(float2 xz, float rain)
            {
                float2 n = 0;
                [unroll] for (int layer = 0; layer < 2; layer++)
                {
                    float2 cuv = xz / _RainRippleTile + layer * float2(0.37, 0.61);
                    float2 cell = floor(cuv), f = frac(cuv);
                    float h = Hash12(cell + layer * 17.0);
                    float age = frac(_Time.y * 0.9 + h);
                    float2 centre = 0.25 + 0.5 * float2(h, Hash12(cell.yx + 3.1));
                    float2 d = f - centre;
                    float r = length(d) + 1e-4;
                    float radius = age * 0.45;
                    float ring = sin((r - radius) * 55.0) * saturate(1.0 - abs(r - radius) * 14.0) * (1.0 - age) * step(h, rain);
                    n += d / r * ring;
                }
                return n * 0.35;
            }

            #if defined(LE_ADVANCED)
            // what the mirrored ray meets on screen: rgb = its colour, a = how sure
            half4 ScreenMirror(float3 pos, float3 dir, float jitter)
            {
                float step = 0.35, t = step * (0.5 + jitter);
                [loop] for (int s = 0; s < 30; s++)
                {
                    float4 clip = TransformWorldToHClip(pos + dir * t);
                    if (clip.w < 0.1) return 0;
                    float2 uv = clip.xy / clip.w * 0.5 + 0.5;
                    #if UNITY_UV_STARTS_AT_TOP
                        uv.y = 1.0 - uv.y;
                    #endif
                    if (any(uv < 0.0) || any(uv > 1.0)) return 0;
                    float scene = LinearEyeDepth(LoadSceneDepth(uint2(uv * (_ScaledScreenParams.xy - 1.0))), _ZBufferParams), over = clip.w - scene;
                    if (over > 0.0 && scene > 1.5)
                    {
                        if (over < step * 1.5)
                        {
                            float lo = t - step, hi = t;
                            [unroll] for (int k = 0; k < 5; k++)
                            {
                                float mid = (lo + hi) * 0.5;
                                float4 c = TransformWorldToHClip(pos + dir * mid);
                                float2 u = c.xy / c.w * 0.5 + 0.5;
                                #if UNITY_UV_STARTS_AT_TOP
                                    u.y = 1.0 - u.y;
                                #endif
                                if (c.w > LinearEyeDepth(LoadSceneDepth(uint2(saturate(u) * (_ScaledScreenParams.xy - 1.0))), _ZBufferParams)) { hi = mid; uv = u; } else lo = mid;
                            }
                            float2 edge = saturate(min(uv, 1.0 - uv) * float2(12.0, 8.0));
                            return half4(SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv, 0).rgb, edge.x * edge.y);
                        }
                    }
                    step *= 1.22; t += step;
                }
                return 0;
            }
            #endif

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 pos = i.positionWS;
                float2 flow = i.flowDepth.xy;
                float depth = (1.0 - i.flowDepth.z) * 4.0;            // m below the water level (negative over land)
                float speed = length(flow);
                float windStrength = _LE_Wind.z;

                // --- ripples ---
                float t = _Time.y / _FlowCycle;
                float phase0 = frac(t), phase1 = frac(t + 0.5);
                float blend = abs(1.0 - 2.0 * phase0);                  // all on layer B while layer A jumps back
                float2 drift = _LE_Wind.xy * windStrength * 0.25 * _Time.y;   // still water creeps with the wind
                float2 uv = (pos.xz + drift) / _NormalTile;
                float2 flowUv = flow * _FlowCycle / _NormalTile;
                half3 n1 = UnpackNormal(FlowSample(TEXTURE2D_ARGS(_NormalMap, sampler_NormalMap), uv, flowUv, phase0, phase1, blend));
                float2 uvD = float2(pos.x * 0.8 - pos.z * 0.6, pos.x * 0.6 + pos.z * 0.8) / _DetailTile - drift.yx / _DetailTile;
                half3 n2 = UnpackNormal(FlowSample(TEXTURE2D_ARGS(_NormalMap, sampler_NormalMap), uvD, flow * _FlowCycle / _DetailTile, phase0, phase1, blend));
                float rough = lerp(_CalmStrength, 1.0, saturate(windStrength * 1.4 + speed * 0.9));
                float far = lerp(1.0, 0.35, saturate(i.eyeDepth / 70.0));   // far water reads smoother (and does not shimmer)
                float2 slope = (n1.xy + n2.xy * 0.6) * _NormalStrength * rough * far + RainRipples(pos.xz, _LE_Rain);
                float3 N = normalize(float3(slope.x, 1.0, slope.y));
                if (!front) N.y = -N.y;

                // --- light ---
                float3 V = normalize(GetCameraPositionWS() - pos);
                Light sun = GetMainLight(TransformWorldToShadowCoord(pos));
                sun.color *= LE_SunShade(pos);
                half shadow = sun.shadowAttenuation;
                half3 ambient = SampleSH(float3(0, 1, 0));
                half3 lit = ambient + sun.color * saturate(sun.direction.y) * lerp(0.4, 1.0, shadow);

                // --- how much water the eye looks through ---
                float thick = depth / max(abs(V.y), 0.18);
                float contact = 1.0;
                #if defined(LE_WATER_DEPTH)
                    float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                    float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    float behind = max(0.0, scene - i.eyeDepth);
                    thick = min(thick, behind);
                    contact = behind;
                #endif
                float bodyAlpha = max(_MinAlpha, 1.0 - exp(-_Absorb * max(thick, 0.0)));
                half3 body = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(depth / 3.0)) * lit;

                // --- sky in the surface and the sun's glints ---
                half3 sky = LE_WaterSky(reflect(-V, N), rough * far * 0.5) * _ReflectStrength;
                float fresnel = LE_WaterMirror(abs(dot(N, V)));
                #if defined(LE_ADVANCED)
                if (front)
                {
                    float3 calm = normalize(float3(slope.x * 0.35, 1.0, slope.y * 0.35));   // small waves smear, they do not tear the picture
                    float3 r = reflect(-V, calm); r.y = abs(r.y);
                    half4 hit = ScreenMirror(pos, r, LE_Noise(i.positionCS.xy));
                    sky = lerp(sky, hit.rgb * _ReflectStrength, hit.a);
                }
                #endif
                float3 H = normalize(sun.direction + V);
                half3 glint = sun.color * pow(saturate(dot(N, H)), _Gloss) * _SpecStrength * shadow * step(0.0, sun.direction.y);
                if (!front) { sky = body * 0.6; glint = 0; fresnel = 0.5; }

                half3 rgb = body * bodyAlpha * (1.0 - fresnel) + sky * fresnel + glint;
                float alpha = saturate(bodyAlpha * (1.0 - fresnel) + fresnel);
                rgb /= max(alpha, 1e-3);

                // --- foam: at the bank, in fast water, around rocks ---
                float shore = (1.0 - saturate(depth / _ShoreFoamDepth)) * step(-0.3, depth);
                float rapids = saturate((speed - _RapidSpeed) / 0.8) * 0.6 + saturate(speed * 1.4 - depth * 2.0) * 0.4;
                float rocks = 1.0 - saturate(contact / _ContactFoam);
                float foamMask = saturate(max(max(shore, rapids), rocks));
                half4 foamTex = FlowSample(TEXTURE2D_ARGS(_FoamMap, sampler_FoamMap), pos.xz / _FoamTile, flow * _FlowCycle / _FoamTile, phase0, phase1, blend);
                float foam = saturate((foamTex.r - (1.0 - foamMask)) * 3.0) * front;
                rgb = lerp(rgb, _FoamColor.rgb * lit, foam);
                alpha = lerp(alpha, 1.0, foam * 0.9);

                #if defined(LE_ADVANCED)
                if (front)
                {
                    // the bed seen through the waves, with the moving net of light the waves throw on it
                    float2 bent = suv + N.xz * 0.05 * saturate(behind) / max(1.0, i.eyeDepth * 0.15);
                    float bed = LinearEyeDepth(SampleSceneDepth(bent), _ZBufferParams);
                    if (bed < i.eyeDepth) { bent = suv; bed = scene; }
                    float3 floorPos = GetCameraPositionWS() - V * length(pos - GetCameraPositionWS()) * bed / i.eyeDepth;
                    float2 cu = floorPos.xz / 1.7;
                    half2 ca = UnpackNormal(SAMPLE_TEXTURE2D_LOD(_NormalMap, sampler_NormalMap, cu + _Time.y * 0.035, 1)).xy;
                    half2 cb = UnpackNormal(SAMPLE_TEXTURE2D_LOD(_NormalMap, sampler_NormalMap, -cu * 0.83 + _Time.y * 0.028, 1)).xy;
                    float net = pow(saturate(1.0 - length(ca + cb) * 2.2), 4.0) * 1.4;
                    float sunIn = shadow * saturate(sun.direction.y * 2.0) * saturate(behind * 4.0) * exp(-behind * 0.6);
                    half3 through = SampleSceneColor(bent) * (1.0 + net * sunIn);
                    return half4(lerp(through, LE_ApplyAir(rgb, pos), alpha), 1.0);
                }
                #endif
                return half4(LE_ApplyAir(rgb, pos), alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
