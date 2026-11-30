// Gloed: zacht, lichtgevend en doorzichtig (licht telt op bij wat erachter zit). Voor linten (Trail Renderer) en deeltjes.
// De kleur komt van de Trail Renderer of het Particle System (vertexkleur) maal 'Kleur'.
Shader "ImmersiveRoom/Gloed"
{
    Properties
    {
        _MainTex ("Textuur (optioneel)", 2D) = "white" {}
        _Kleur ("Kleur", Color) = (1, 1, 1, 1)
        _Sterkte ("Sterkte", Range(0, 5)) = 1
        _Zachtheid ("Zachte randen (linten)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Kleur;
            float _Sterkte, _Zachtheid;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                // Zachte randen dwars op het lint (uv.y = 0 en 1 aan de randen)
                float rand = lerp(1.0, pow(saturate(sin(i.uv.y * 3.14159)), 2.0), _Zachtheid);
                float3 c = tex.rgb * i.color.rgb * _Kleur.rgb * (tex.a * i.color.a * _Kleur.a * rand * _Sterkte);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
