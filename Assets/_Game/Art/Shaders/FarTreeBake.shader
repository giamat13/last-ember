// Editor only: draws a tree model without light, once for its colour and once for the way it faces (see FarTreeBaker).
Shader "Hidden/Last Ember/Far Tree Bake"
{
    Properties
    {
        _BaseMap ("Colour", 2D) = "white" {}
        _Shape ("z = number of the leaf", 2D) = "black" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Upper ("Tint high up, a = where it starts", Color) = (1, 1, 1, 1)
        _Cutoff ("Cutoff", Float) = 0
        _MostLeaf ("Leaves with a higher number are left out", Float) = 2
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_Shape);
    half4 _BaseColor, _Upper;
    float _Cutoff, _MostLeaf;

    struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
    struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; half2 color : TEXCOORD2; };
    Varyings Vert(Attributes v)
    {
        Varyings o;
        o.positionCS = TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz));
        o.normal = TransformObjectToWorldNormal(v.normalOS);
        o.uv = v.uv;
        o.color = v.color.rg;
        return o;
    }
    half3 Paint(Varyings i)
    {
        half4 c = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, i.uv, 0) * _BaseColor;
        clip(min(c.a - _Cutoff, _MostLeaf - SAMPLE_TEXTURE2D_LOD(_Shape, sampler_BaseMap, i.uv, 0).b * (_Cutoff > 0.0)));
        return c.rgb * lerp(half3(1, 1, 1), _Upper.rgb, smoothstep(-0.1, 0.1, i.color.y - _Upper.a));
    }
    ENDHLSL
    SubShader
    {
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return half4(Paint(i), 1.0); }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { Paint(i); return half4(normalize(i.normal) * 0.5 + 0.5, i.color.x); }
            ENDHLSL
        }
    }
    Fallback Off
}
