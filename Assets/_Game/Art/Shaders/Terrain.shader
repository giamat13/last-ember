// The ground around the player: photographed grass, forest floor, earth, rock, gravel, mud and snow, mixed by height so
// stones stick out of the grass and snow fills the hollows. Close by with relief, far away in wider patches.
Shader "Last Ember/Terrain"
{
    Properties
    {
        _GroundColor ("Colour of each kind", 2DArray) = "" {}
        _GroundShape ("Relief of each kind", 2DArray) = "" {}
        _Patches ("Patches", 2D) = "grey" {}
        _Near0 ("Repeats per chunk, close (grass, earth, rock, gravel)", Vector) = (48, 48, 60, 64)
        _Near1 ("(snow, moss, needles, mud)", Vector) = (32, 44, 44, 40)
        _Near2 ("(tundra)", Vector) = (44, 0, 0, 0)
        _Far0 ("Repeats per chunk, wide", Vector) = (9, 9, 10, 13)
        _Far1 ("", Vector) = (7, 9, 9, 9)
        _Far2 ("", Vector) = (8, 0, 0, 0)
        _Shine0 ("Smoothness", Vector) = (0.12, 0.10, 0.28, 0.30)
        _Shine1 ("", Vector) = (0.32, 0.12, 0.12, 0.34)
        _Shine2 ("", Vector) = (0.14, 0, 0, 0)
        _Relief ("Relief strength", Range(0, 2)) = 1.1
        _Depth ("Relief depth (m)", Range(0, 0.2)) = 0.07
        _NearEnd ("Close look fades out between (m)", Vector) = (22, 55, 0, 0)

        [HideInInspector] _SnowSlot ("Last layer is snow", Float) = 0
        [HideInInspector] _Control ("Control", 2D) = "red" {}
        [HideInInspector] _TerrainHolesTexture ("Holes", 2D) = "white" {}
        [HideInInspector] _MainTex ("Base", 2D) = "grey" {}
        [HideInInspector] _Splat0 ("0", 2D) = "grey" {}
        [HideInInspector] _Splat1 ("1", 2D) = "grey" {}
        [HideInInspector] _Splat2 ("2", 2D) = "grey" {}
        [HideInInspector] _Splat3 ("3", 2D) = "grey" {}
    }

    HLSLINCLUDE
    #pragma target 4.5
    #pragma multi_compile_fragment __ _ALPHATEST_ON
    #pragma multi_compile_instancing
    #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _Near0, _Near1, _Near2, _Far0, _Far1, _Far2;
        float4 _Shine0, _Shine1, _Shine2, _NearEnd;
        float _Relief, _Depth;
    CBUFFER_END
    CBUFFER_START(_Terrain)
        float4 _Control_TexelSize;
        float _SnowSlot;
    #ifdef UNITY_INSTANCING_ENABLED
        float4 _TerrainHeightmapRecipSize;   // 1/w, 1/h, 1/(w-1), 1/(h-1)
        float4 _TerrainHeightmapScale;
    #endif
    CBUFFER_END

    TEXTURE2D(_Control); SAMPLER(sampler_Control);
    TEXTURE2D(_TerrainHolesTexture); SAMPLER(sampler_TerrainHolesTexture);
    #ifdef UNITY_INSTANCING_ENABLED
    TEXTURE2D(_TerrainHeightmapTexture);
    TEXTURE2D(_TerrainNormalmapTexture); SAMPLER(sampler_TerrainNormalmapTexture);
    #endif
    UNITY_INSTANCING_BUFFER_START(Terrain)
        UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData)
    UNITY_INSTANCING_BUFFER_END(Terrain)

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float2 uv : TEXCOORD0;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    void Place(inout Attributes v)
    {
    #ifdef UNITY_INSTANCING_ENABLED
        float4 patch = UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData);
        float2 at = (v.positionOS.xy + patch.xy) * patch.z;
        v.positionOS.xz = at * _TerrainHeightmapScale.xz;
        v.positionOS.y = UnpackHeightmap(_TerrainHeightmapTexture.Load(int3(at, 0))) * _TerrainHeightmapScale.y;
        v.normalOS = _TerrainNormalmapTexture.Load(int3(at, 0)).rgb * 2.0 - 1.0;
        v.uv = at * _TerrainHeightmapRecipSize.zw;
    #endif
    }

    void CutHoles(float2 uv)
    {
    #ifdef _ALPHATEST_ON
        clip(SAMPLE_TEXTURE2D(_TerrainHolesTexture, sampler_TerrainHolesTexture, uv).r < 0.0005 ? -1 : 1);
    #endif
    }
    ENDHLSL

    SubShader
    {
        Tags { "Queue" = "Geometry-100" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "False" "TerrainCompatible" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "LELighting.hlsl"
            #include "LEGround.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Place(v);
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            struct Kind { half3 color; half2 slope; half height; half shine; };

            // one kind of ground: at = place on the plane it lies on, in chunks
            Kind Look(uint k, float2 at, float2 dx, float2 dy, float2 lean, half close, half mid, bool deep)
            {
                float near = LE_Of(_Near0, _Near1, _Near2, k), far = LE_Of(_Far0, _Far1, _Far2, k);
                // the wide sample is turned a little (whole numbers keep it seamless), so the two never line up
                float2x2 turn = float2x2(far, 4.0, -4.0, far);
                Kind o;
                half3 wide = SAMPLE_TEXTURE2D_ARRAY_GRAD(_GroundColor, sampler_GroundColor, mul(turn, at), k, mul(turn, dx), mul(turn, dy)).rgb;
                o.color = wide; o.slope = 0; o.height = 0.5;
                [branch] if (close > 0.0)
                {
                    float2 uv = at * near; float2 gx = dx * near, gy = dy * near;
                    if (deep) uv += lean * ((SAMPLE_TEXTURE2D_ARRAY_GRAD(_GroundShape, sampler_GroundShape, uv, k, gx, gy).b - 0.6) * _Depth * near / LE_CHUNK);
                    half3 shape = SAMPLE_TEXTURE2D_ARRAY_GRAD(_GroundShape, sampler_GroundShape, uv, k, gx, gy).rgb;
                    half3 c = SAMPLE_TEXTURE2D_ARRAY_GRAD(_GroundColor, sampler_GroundColor, uv, k, gx, gy).rgb;
                    half3 mean = SAMPLE_TEXTURE2D_ARRAY_LOD(_GroundColor, sampler_GroundColor, float2(0.5, 0.5), k, 10).rgb;
                    o.color = lerp(wide, c * lerp(1.0, min(wide / max(mean, 0.02), 1.8), 0.55), close);
                    o.slope = (shape.rg * 2.0 - 1.0) * close;
                    o.height = lerp(0.5, shape.b, close);
                }
                else if (mid > 0.0)
                    o.slope = mul(SAMPLE_TEXTURE2D_ARRAY_GRAD(_GroundShape, sampler_GroundShape, mul(turn, at), k, mul(turn, dx), mul(turn, dy)).rg * 2.0 - 1.0, turn)
                        * (mid / length(float2(far, 4.0)));
                o.shine = LE_Of(_Shine0, _Shine1, _Shine2, k);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                CutHoles(i.uv);
                float3 pos = i.positionWS;
                float3 toEye = _WorldSpaceCameraPos - pos;
                float dist = length(toEye);
                half3 v = toEye / dist;
            #ifdef UNITY_INSTANCING_ENABLED
                float2 nuv = i.uv / _TerrainHeightmapRecipSize.zw * _TerrainHeightmapRecipSize.xy + 0.5 * _TerrainHeightmapRecipSize.xy;
                half3 n = normalize(SAMPLE_TEXTURE2D(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, nuv).rgb * 2.0 - 1.0);
            #else
                half3 n = normalize(i.normalWS);
            #endif

                half4 wide = SAMPLE_TEXTURE2D(_Patches, sampler_Patches, pos.xz * 0.0131);
                half4 near = SAMPLE_TEXTURE2D(_Patches, sampler_Patches, i.uv * 14.0);
                half4 fine = SAMPLE_TEXTURE2D(_Patches, sampler_Patches, i.uv * 61.0);
                half4 land = LE_Land(pos.xz);
                // the map of the ground is coarse: ragged edges hide its squares
                float2 cuv = (i.uv * (_Control_TexelSize.zw - 1.0) + 0.5 + (fine.rg - 0.5) * 1.3 + (near.rg - 0.5) * 1.2) * _Control_TexelSize.xy;
                half4 ground = SAMPLE_TEXTURE2D(_Control, sampler_Control, cuv);
                LEGroundMix m = LE_MixGround(ground, land, wide, near, _SnowSlot > 0.5);

                half close = 1.0 - smoothstep(_NearEnd.x, _NearEnd.y, dist);
                half mid = smoothstep(_NearEnd.y, _NearEnd.y * 1.4, dist) * (1.0 - smoothstep(150.0, 260.0, dist));
                float2 at = i.uv, dx = ddx(i.uv), dy = ddy(i.uv);
                float dyx = ddx(pos.y) / LE_CHUNK, dyy = ddy(pos.y) / LE_CHUNK;
                bool steep = n.y < 0.72;
                bool sideX = abs(n.x) > abs(n.z);

                Kind kinds[3]; half3 blend = 0;
                half3 tangent = half3(1, 0, 0), up = half3(0, 0, 1);
                half3 bump = 0;
                half top = 0;
                [unroll] for (int q = 0; q < 3; q++)
                {
                    kinds[q] = (Kind)0;
                    [branch] if (m.weight[q] > 0.04)
                    {
                        uint k = m.slice[q];
                        if (steep && k == LE_ROCK)
                        {
                            // rock faces: laid on from the side, or it would be drawn out into stripes
                            float2 sat = float2(sideX ? at.y : at.x, pos.y / LE_CHUNK);
                            kinds[q] = Look(k, sat, float2(sideX ? dx.y : dx.x, dyx), float2(sideX ? dy.y : dy.x, dyy), 0, close, mid, false);
                            bump += (sideX ? half3(0, kinds[q].slope.y, kinds[q].slope.x) : half3(kinds[q].slope.x, kinds[q].slope.y, 0)) * m.weight[q];
                        }
                        else
                        {
                            kinds[q] = Look(k, at, dx, dy, v.xz / max(v.y, 0.35), close, mid, q == 0 && dist < 12.0);
                            bump += half3(kinds[q].slope.x, 0, kinds[q].slope.y) * m.weight[q];
                        }
                        blend[q] = m.weight[q] + kinds[q].height * 0.45 * saturate(m.weight[q] * 4.0);
                        top = max(top, blend[q]);
                    }
                }
                blend = max(blend - top + 0.18, 0.0);
                blend /= blend.x + blend.y + blend.z;

                half3 albedo = 0; half shine = 0, height = 0, snow = 0;
                half3 tint = LE_GrassTint(saturate(land.b * 0.8 + (wide.r - 0.5) * 0.5 + (near.g - 0.5) * 0.25));
                [unroll] for (int p = 0; p < 3; p++)
                {
                    uint k = m.slice[p];
                    half3 c = kinds[p].color;
                    if (k == LE_GRASS || k == LE_TUNDRA) c *= tint;
                    if (k == LE_SNOW) snow += blend[p];
                    albedo += c * blend[p];
                    shine += kinds[p].shine * blend[p];
                    height += kinds[p].height * blend[p];
                }
                albedo *= lerp(0.80, 1.18, wide.g * 0.6 + near.r * 0.4);

                // wet ground is darker and shines; water stands in the hollows
                half wet = saturate(max(land.g * 1.1, _LE_Ground.y)) * (1.0 - snow);
                half pool = smoothstep(0.62, 0.95, wet + (0.45 - height) * 0.5 + (near.g - 0.5) * 0.5) * smoothstep(0.95, 0.995, n.y) * wet;
                albedo *= lerp(1.0, 0.52, wet);
                shine = lerp(shine, 0.62, wet * 0.8);
                shine = lerp(shine, 0.94, pool);

                LESurface s;
                s.albedo = albedo;
                s.normal = normalize(n + bump * (_Relief * (1.0 - pool)));
                s.smoothness = shine;
                s.occlusion = lerp(1.0, saturate(0.45 + height * 0.9), close * 0.8);
                s.through = 0;
                s.sun = LE_SunShade(pos);
                s.open = 1.0;
                half3 c = LE_Light(s, pos, GetNormalizedScreenSpaceUV(i.positionCS));
                return half4(LE_ApplyAir(c, pos), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Place(v);
                Varyings o;
                float3 pos = TransformObjectToWorld(v.positionOS.xyz), n = TransformObjectToWorldNormal(v.normalOS);
            #ifdef _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - pos);
            #else
                float3 l = _LightDirection;
            #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(pos, n, l)));
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { CutHoles(i.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Place(v);
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { CutHoles(i.uv); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half3 normalWS : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Place(v);
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { CutHoles(i.uv); return half4(NormalizeNormalPerPixel(i.normalWS), 0.0); }
            ENDHLSL
        }
    }
    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
