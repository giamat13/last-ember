// A cave painting that paints itself (loading screen). The texture is made by Tools/make_loading_art.py:
// rgb = the paint, a = when it is painted (1 first, near 0 last; 0 = bare rock).
Shader "Last Ember/Loading Paint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Painting", 2D) = "black" {}
        _Painted ("Painted so far", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        ZTest Always
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Painted;

            struct Attributes { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 Frag(Varyings i) : SV_Target
            {
                fixed4 paint = tex2D(_MainTex, i.uv);
                float edge = 1.0 - _Painted;
                float done = smoothstep(edge, edge + 0.05, paint.a);
                float wet = 1.0 + 0.8 * (1.0 - smoothstep(edge + 0.05, edge + 0.15, paint.a)); // the newest paint is brighter
                return fixed4(paint.rgb * i.color.rgb * i.color.a * done * wet, 0);
            }
            ENDCG
        }
    }
}
