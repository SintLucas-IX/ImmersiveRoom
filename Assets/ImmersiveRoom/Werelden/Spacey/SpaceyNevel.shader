// Spacey: een nevel van langzaam stromende kleuren en zachte lichtbanden (een soort noorderlicht), rondom de bezoeker.
// Staat op een grote bol (binnenkant) rond het midden van de kamer. Geen herkenbare vormen: alleen kleur, licht en beweging.
Shader "ImmersiveRoom/SpaceyNevel"
{
    Properties
    {
        _Snelheid ("Snelheid", Range(0, 3)) = 1
        _Schaal ("Grootte van de vormen (klein = grote wolken)", Range(0.3, 4)) = 1
        _Helderheid ("Helderheid", Range(0, 3)) = 1.1
        _Banden ("Lichtbanden (sterkte)", Range(0, 2)) = 1
        _KleurTempo ("Hoe snel de kleuren verschuiven", Range(0, 0.1)) = 0.012
    }
    SubShader
    {
        Tags { "Queue" = "Background+10" "RenderType" = "Opaque" }
        Cull Front
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "../Gedeeld/Ruis.cginc"

            float _Snelheid, _Schaal, _Helderheid, _Banden, _KleurTempo;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 richting : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.richting = v.vertex.xyz;   // de bol staat om het midden: de vertexpositie is de kijkrichting
                return o;
            }

            // Kleuren van de nevel, van donker naar licht; 'h' schuift langzaam door de reeks
            float3 Nevelkleur(float x, float h)
            {
                float3 diepblauw = float3(0.04, 0.05, 0.22);
                float3 violet    = float3(0.33, 0.06, 0.52);
                float3 magenta   = float3(0.85, 0.12, 0.55);
                float3 cyaan     = float3(0.08, 0.62, 0.85);
                float3 goud      = float3(1.00, 0.72, 0.32);
                float y = frac(x + h) * 4.0;
                if (y < 1.0) return lerp(diepblauw, violet, y);
                if (y < 2.0) return lerp(violet, magenta, y - 1.0);
                if (y < 3.0) return lerp(magenta, cyaan, y - 2.0);
                return lerp(cyaan, diepblauw, y - 3.0);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 r = normalize(i.richting);
                float t = _Time.y * _Snelheid;
                float3 p = r * 1.3 * _Schaal;

                // Domain warping: ruis die ruis vervormt, geeft stromende, vloeibare wolken
                float3 q = float3(fbm3n(p + float3(0, 0, t * 0.012), 3),
                                  fbm3n(p + float3(5.2, 1.3, -t * 0.010), 3),
                                  fbm3n(p + float3(1.7, 9.2, t * 0.008), 3));
                float n = fbm3n(p * 1.4 + 2.6 * q + float3(0, t * 0.006, 0), 4);

                // Wolken met donkere ruimte ertussen
                float wolk = smoothstep(0.38, 0.78, n);
                float h = _Time.y * _KleurTempo;
                float3 kleur = Nevelkleur(n * 0.9 + q.x * 0.6, h) * (0.15 + 1.25 * wolk);
                // Heldere kernen in de dikste wolken
                kleur += Nevelkleur(n + 0.5, h) * pow(wolk, 4.0) * 0.6;
                kleur += float3(1.0, 0.85, 0.7) * pow(smoothstep(0.7, 0.95, n), 3.0) * 0.25;

                // Zachte lichtbanden (noorderlicht) die langzaam golven en op- en afzwellen
                float golf = r.y * 2.2 + (q.y - 0.5) * 2.5 + sin(atan2(r.x, r.z) * 2.0 + t * 0.05) * 0.25;
                float band = exp(-abs(sin(golf * 3.14159 - t * 0.08)) * 6.0);
                float aan = smoothstep(0.35, 0.75, fbm3n(r * 0.8 + float3(t * 0.02, 0, 0), 2));
                kleur += Nevelkleur(0.55 + r.y * 0.2, h + 0.3) * band * aan * 0.8 * _Banden;

                return fixed4(kleur * _Helderheid, 1);
            }
            ENDCG
        }
    }
}
