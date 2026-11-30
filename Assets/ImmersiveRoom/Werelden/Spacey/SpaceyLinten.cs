using UnityEngine;

/// <summary>
/// Spacey: lichtende linten die langzaam rond de bezoeker zweven. Elk lint is een Trail Renderer (een spoor achter een
/// bewegend punt). Het punt volgt een lus (Lissajous-figuur), zodat de linten nooit precies hetzelfde pad volgen.
/// </summary>
public class SpaceyLinten : MonoBehaviour
{
    [Tooltip("Hoeveel linten.")]
    [Range(1, 30)] public int aantal = 9;

    [Tooltip("Materiaal met de shader ImmersiveRoom/Gloed.")]
    public Material materiaal;

    [Tooltip("Afstand tot de bezoeker in meter (kleinste en grootste).")]
    public Vector2 afstand = new Vector2(4f, 11f);

    [Tooltip("Hoe snel de linten bewegen. 1 = rustig.")]
    [Range(0f, 3f)] public float snelheid = 1f;

    [Tooltip("Hoe lang het spoor blijft staan, in seconden.")]
    public float spoorTijd = 9f;

    [Tooltip("Breedte van een lint in meter.")]
    public float breedte = 0.9f;

    struct Lint
    {
        public Transform punt;
        public TrailRenderer spoor;
        public Vector3 freq, fase;
        public float straal, hoogte, kleurFase;
    }

    Lint[] linten;
    float tijd;

    void OnEnable()
    {
        if (linten == null) Maak();
        // Eerst de punten op hun plek zetten, dan het spoor leegmaken: anders loopt er een streep van de oude plek naar de nieuwe
        Beweeg(0f);
        foreach (var l in linten) l.spoor.Clear();
    }

    void Maak()
    {
        var rnd = new System.Random(7);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        linten = new Lint[aantal];
        for (int i = 0; i < aantal; i++)
        {
            var go = new GameObject("Lint " + (i + 1));
            go.transform.SetParent(transform, false);
            var spoor = go.AddComponent<TrailRenderer>();
            spoor.sharedMaterial = materiaal;
            spoor.time = spoorTijd * R(0.7f, 1.3f);
            spoor.minVertexDistance = 0.08f;
            spoor.widthCurve = new AnimationCurve(new Keyframe(0, 0.15f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f));
            spoor.widthMultiplier = breedte * R(0.5f, 1.4f);
            spoor.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spoor.receiveShadows = false;
            // Het lint kijkt naar het midden van de kamer (niet naar 'de' camera): dan ziet het er op alle vier de
            // wanden hetzelfde uit en loopt het naadloos over van de ene wand naar de andere
            spoor.alignment = LineAlignment.TransformZ;
            linten[i] = new Lint
            {
                punt = go.transform,
                spoor = spoor,
                freq = new Vector3(R(0.03f, 0.08f), R(0.02f, 0.06f), R(0.03f, 0.08f)) * (rnd.NextDouble() < 0.5 ? -1 : 1),
                fase = new Vector3(R(0, 6.28f), R(0, 6.28f), R(0, 6.28f)),
                straal = R(afstand.x, afstand.y),
                hoogte = R(-0.5f, 3.5f),
                kleurFase = i / (float)aantal,
            };
        }
    }

    void Update()
    {
        Beweeg(Time.deltaTime);
    }

    void Beweeg(float dt)
    {
        tijd += dt * snelheid;
        foreach (var l in linten)
        {
            // Rondgaande beweging om de bezoeker, met golvende hoogte en afstand
            float hoek = tijd * l.freq.x * 2f + l.fase.x;
            float r = l.straal * (0.8f + 0.2f * Mathf.Sin(tijd * l.freq.z * 3f + l.fase.z));
            float y = 1.65f + l.hoogte + 1.6f * Mathf.Sin(tijd * l.freq.y * 4f + l.fase.y);
            l.punt.localPosition = new Vector3(Mathf.Sin(hoek) * r, y, Mathf.Cos(hoek) * r);
            l.punt.rotation = Quaternion.LookRotation(l.punt.position - (transform.position + Vector3.up * 1.65f));

            // Kleur verschuift langzaam langs de regenboog; het spoor loopt van fel naar doorzichtig
            float h = Mathf.Repeat(l.kleurFase + tijd * 0.01f, 1f);
            Color kop = Color.HSVToRGB(h, 0.75f, 1f);
            Color staart = Color.HSVToRGB(Mathf.Repeat(h + 0.15f, 1f), 0.9f, 0.8f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(kop, 0f), new GradientColorKey(staart, 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
            l.spoor.colorGradient = g;
        }
    }
}
