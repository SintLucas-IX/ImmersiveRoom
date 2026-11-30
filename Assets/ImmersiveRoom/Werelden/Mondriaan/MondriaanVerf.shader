// Mondriaan: schildert één vlak (met zwarte rand) over het schilderij heen. Wordt gebruikt met Graphics.Blit:
// _MainTex = het schilderij tot nu toe, de uitkomst = het schilderij met het nieuwe vlak erop.
// rgb = kleur, a = "verfdikte" (reliëf van de kwaststreken, voor de shader MondriaanDoek).
Shader "Hidden/ImmersiveRoom/MondriaanVerf"
{
    Properties
    {
        _MainTex ("Schilderij", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../Gedeeld/Ruis.cginc"

            sampler2D _MainTex;
            float4 _Rect;          // xmin, ymin, xmax, ymax (0-1)
            float4 _Kleur;
            float _Voortgang;      // 0 = nog niets, 1 = helemaal geschilderd
            float _Richting;       // 0 = kwast gaat horizontaal, 1 = verticaal
            float _Zaad;
            float2 _Rand;          // dikte van de zwarte rand in uv (x, y)
            float2 _Formaat;       // breedte en hoogte van de wand in meter

            fixed4 frag (v2f_img i) : SV_Target
            {
                fixed4 oud = tex2D(_MainTex, i.uv);
                float2 m = i.uv * _Formaat;                      // in meter
                float2 r0 = _Rect.xy, r1 = _Rect.zw;

                // Een beetje onregelmatige randen: met de hand geschilderd
                float rafel = (ruis2(m * 45.0 + _Zaad) - 0.5) * 0.0014;
                float2 u = i.uv;
                bool binnen = u.x > r0.x + rafel && u.x < r1.x - rafel && u.y > r0.y + rafel && u.y < r1.y - rafel;
                bool buitenRand = u.x > r0.x - _Rand.x + rafel && u.x < r1.x + _Rand.x - rafel &&
                                  u.y > r0.y - _Rand.y + rafel && u.y < r1.y + _Rand.y - rafel;
                if (!buitenRand) return oud;

                // De kwast gaat over het vlak: alleen het deel dat al "geschilderd" is, krijgt verf
                float2 lokaal = (u - (r0 - _Rand)) / max(1e-4, (r1 + _Rand) - (r0 - _Rand));
                float langs = lerp(lokaal.x, lokaal.y, _Richting);
                float dwars = lerp(lokaal.y, lokaal.x, _Richting);
                float kwastRand = (ruis2(float2(dwars * 30.0, _Zaad)) - 0.5) * 0.12;
                if (langs + kwastRand > _Voortgang * 1.15) return oud;

                // Kwaststreken: lange strepen in de richting van de kwast
                float2 sm = lerp(m.xy, m.yx, _Richting);
                float streep = fbm2(float2(sm.x * 2.0, sm.y * 70.0) + _Zaad);
                float korrel = ruis2(m * 220.0 + _Zaad);

                float3 c;
                if (binnen) c = _Kleur.rgb * (0.94 + 0.12 * streep) * (0.98 + 0.04 * korrel);
                else        c = float3(0.035, 0.035, 0.04) * (0.8 + 0.4 * streep);   // zwarte lijn

                float dikte = saturate(0.35 + 0.5 * streep + 0.15 * korrel);
                return fixed4(c, dikte);
            }
            ENDCG
        }
    }
}
