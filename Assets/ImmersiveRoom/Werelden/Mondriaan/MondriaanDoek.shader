// Mondriaan: toont het geschilderde doek op de wand, met canvasweefsel, reliëf van de kwaststreken en craquelé (fijne barstjes).
// Onverlicht: de "belichting" van de verf zit in de shader zelf, zodat het op elke wand hetzelfde oogt.
Shader "ImmersiveRoom/MondriaanDoek"
{
    Properties
    {
        _MainTex ("Schilderij (rgb = kleur, a = verfdikte)", 2D) = "white" {}
        _Formaat ("Formaat van de wand (meter)", Vector) = (3.14, 2.7, 0, 0)
        _Relief ("Reliëf van de verf", Range(0, 3)) = 1
        _Craquele ("Craquelé (barstjes)", Range(0, 1)) = 0.5
        _Weefsel ("Canvasweefsel", Range(0, 1)) = 0.5
        _Helderheid ("Helderheid", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "../Gedeeld/Ruis.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Formaat;
            float _Relief, _Craquele, _Weefsel, _Helderheid;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float Hoogte(float2 uv)
            {
                return tex2D(_MainTex, uv).a;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float4 verf = tex2D(_MainTex, i.uv);
                float2 m = i.uv * _Formaat.xy;

                // Reliëf: helling van de verfdikte, belicht van linksboven
                float2 d = _MainTex_TexelSize.xy * 1.5;
                float hx = Hoogte(i.uv + float2(d.x, 0)) - Hoogte(i.uv - float2(d.x, 0));
                float hy = Hoogte(i.uv + float2(0, d.y)) - Hoogte(i.uv - float2(0, d.y));
                float licht = 1.0 + (-hx + hy) * 1.6 * _Relief;

                // Canvasweefsel: fijn raster van draden
                float draad = sin(m.x * 2.0 * 3.14159 * 90.0) * sin(m.y * 2.0 * 3.14159 * 90.0);
                licht *= 1.0 + draad * 0.025 * _Weefsel;

                // Craquelé: netwerk van fijne barstjes, beter zichtbaar in lichte verf
                float rand = voronoiRand(m * 26.0 + fbm2(m * 3.0) * 1.5);
                float barst = 1.0 - smoothstep(0.0, 0.035, rand);
                float fijn = 1.0 - smoothstep(0.0, 0.03, voronoiRand(m * 70.0));
                float lichtheid = dot(verf.rgb, float3(0.3, 0.59, 0.11));
                licht *= 1.0 - (barst * 0.22 + fijn * 0.08) * _Craquele * saturate(lichtheid * 1.4);

                // Oude vernis: heel lichte vergeling en onregelmatigheid
                float vlek = fbm2(m * 1.3);
                float3 c = verf.rgb * licht * (0.95 + 0.08 * vlek);
                c *= float3(1.0, 0.99, 0.95);
                return fixed4(c * _Helderheid, 1);
            }
            ENDCG
        }
    }
}
