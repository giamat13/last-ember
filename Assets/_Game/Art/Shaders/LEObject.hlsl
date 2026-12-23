#ifndef LE_OBJECT_INCLUDED
#define LE_OBJECT_INCLUDED
// Vertex work and the passes without colour, shared by "Last Ember/Plant" and "Last Ember/Lit". Before including it, a
// shader declares its material values (with _BaseMap_ST and _Cutoff) and the functions LE_Move and LE_Cut.

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    half4 color : COLOR;            // r = sky light that gets in, g = how far up the plant
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

float3 LE_Foot() { return float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23); }

#ifdef LE_PASS_SHADOW
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection, _LightPosition;
#endif

#if defined(LE_PASS_SHADOW) || defined(LE_PASS_DEPTH) || defined(LE_PASS_NORMALS)
struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 uv : TEXCOORD0;          // z = luck of the plant
    half3 normalWS : TEXCOORD1;
};

Varyings Vert(Attributes v)
{
    UNITY_SETUP_INSTANCE_ID(v);
    Varyings o;
    float3 foot = LE_Foot();
    float3 pos = LE_Move(TransformObjectToWorld(v.positionOS.xyz), foot, v.color);
    half3 n = TransformObjectToWorldNormal(v.normalOS);
#ifdef LE_PASS_SHADOW
    #ifdef _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 l = normalize(_LightPosition - pos);
    #else
    float3 l = _LightDirection;
    #endif
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(pos, n * LE_SHADOW_NORMAL, l)));
#else
    o.positionCS = TransformWorldToHClip(pos);
#endif
    o.uv = float3(TRANSFORM_TEX(v.uv, _BaseMap), LE_Luck(foot));
    o.normalWS = n;
    return o;
}

half4 Frag(Varyings i) : SV_Target
{
    LE_Cut(i.uv);
#ifdef LE_PASS_NORMALS
    return half4(NormalizeNormalPerPixel(i.normalWS), 0.0);
#elif defined(LE_PASS_DEPTH)
    return i.positionCS.z;
#else
    return 0;
#endif
}
#endif

#endif
