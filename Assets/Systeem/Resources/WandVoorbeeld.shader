// Toont een wandbeeld op het bedienscherm (zie Bedienscherm). Het wandbeeld heeft soms doorzichtige delen (bv. de lucht):
// deze shader tekent het altijd ondoorzichtig, zoals de beamer het ook laat zien.
Shader "Systeem/WandVoorbeeld"
{
    Properties
    {
        [PerRendererData] _MainTex ("Wandbeeld", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                return fixed4(c.rgb * i.color.rgb, 1);
            }
            ENDCG
        }
    }
}
