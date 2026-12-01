using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mondriaan: één wand is een doek waarop steeds nieuwe vlakken worden geschilderd, over de oude heen.
/// De vlakken schuiven niet: er komt telkens een nieuw vlak (rood, geel, blauw, wit of grijs, met een zwarte rand)
/// dat met een kwast over het oude heen wordt gezet, in een stevig tempo en vaak met grote vlakken tegelijk.
///
/// Zet dit script op een vlak (Quad) dat precies op de wand staat. Het script maakt zelf het doek (een Render Texture).
/// </summary>
[RequireComponent(typeof(MeshRenderer))]
public class MondriaanWand : MonoBehaviour
{
    [Tooltip("Breedte en hoogte van de wand in meter.")]
    public Vector2 formaat = new Vector2(3.14f, 2.7f);

    [Tooltip("Seconden pauze tussen twee nieuwe vlakken (kleinste en grootste).")]
    public Vector2 pauze = new Vector2(0.6f, 1.6f);

    [Tooltip("Hoe lang het schilderen van één vlak duurt, in seconden.")]
    public float kwastTijd = 0.6f;

    [Tooltip("Kans (0-1) op een heel groot vlak, over een groot deel van de wand.")]
    [Range(0f, 1f)] public float kansGrootVlak = 0.2f;

    [Tooltip("Dikte van de zwarte lijnen in meter.")]
    public float lijnDikte = 0.045f;

    [Tooltip("Geluid van de kwast (optioneel).")]
    public AudioSource kwastGeluid;

    [Tooltip("Getal voor het toeval: elke wand een ander getal, dan schildert elke wand iets anders.")]
    public int zaad = 1;

    [Tooltip("De shader die de vlakken schildert (Werelden/Mondriaan/MondriaanVerf). Nodig, anders zit hij niet in de build.")]
    public Shader verfShader;

    // De kleuren van Mondriaan, met hoe vaak ze voorkomen (wit en grijs het vaakst)
    static readonly Color Wit = new Color(0.93f, 0.92f, 0.87f);
    static readonly Color Grijs = new Color(0.80f, 0.81f, 0.80f);
    static readonly Color Rood = new Color(0.80f, 0.13f, 0.09f);
    static readonly Color Geel = new Color(0.98f, 0.83f, 0.10f);
    static readonly Color Blauw = new Color(0.09f, 0.21f, 0.58f);
    static readonly Color Zwart = new Color(0.06f, 0.06f, 0.07f);
    static readonly (Color kleur, float kans)[] Palet =
    {
        (Wit, 0.30f), (Grijs, 0.10f), (Rood, 0.20f), (Geel, 0.17f), (Blauw, 0.17f), (Zwart, 0.06f),
    };

    const float PixelsPerMeter = 400f;

    RenderTexture doekA, doekB;
    Material verf;
    Material doek;
    System.Random toeval;
    readonly List<float> lijnenX = new List<float>(), lijnenY = new List<float>();

    void Awake()
    {
        toeval = new System.Random(zaad * 7919);
        int b = Mathf.RoundToInt(formaat.x * PixelsPerMeter), h = Mathf.RoundToInt(formaat.y * PixelsPerMeter);
        doekA = new RenderTexture(b, h, 0, RenderTextureFormat.ARGB32) { name = name + " doek A", wrapMode = TextureWrapMode.Clamp };
        doekB = new RenderTexture(b, h, 0, RenderTextureFormat.ARGB32) { name = name + " doek B", wrapMode = TextureWrapMode.Clamp };
        verf = new Material(verfShader != null ? verfShader : Shader.Find("Hidden/ImmersiveRoom/MondriaanVerf"));
        verf.SetVector("_Formaat", formaat);
        doek = GetComponent<MeshRenderer>().material;   // eigen kopie van het materiaal
        doek.SetVector("_Formaat", formaat);

        // Begin: een leeg wit doek met een eerste compositie
        var oud = RenderTexture.active;
        RenderTexture.active = doekA; GL.Clear(false, true, new Color(Wit.r, Wit.g, Wit.b, 0.4f));
        RenderTexture.active = oud;
        NieuweLijnen(true);
        for (int i = 0; i < 9; i++) { Kies(out var r, out var k, out var richting); Schilder(r, k, richting, 1f); Wissel(); }
        doek.mainTexture = doekA;
    }

    void OnEnable()
    {
        StartCoroutine(Schilderen());
    }

    void OnDestroy()
    {
        if (doekA != null) doekA.Release();
        if (doekB != null) doekB.Release();
    }

    IEnumerator Schilderen()
    {
        // Niet alle wanden tegelijk
        yield return new WaitForSeconds(Bereik(0.1f, pauze.y));
        while (true)
        {
            // Af en toe verschuift het raster: nieuwe vlakken volgen dan andere lijnen dan de oude.
            // Soms gaat het hele raster in één keer om: dan volgt een nieuwe compositie.
            double r = toeval.NextDouble();
            if (r < 0.06) NieuweLijnen(true);
            else if (r < 0.35) NieuweLijnen(false);
            Kies(out var rect, out var kleur, out var richting);
            if (kwastGeluid != null) { kwastGeluid.pitch = Bereik(0.85f, 1.15f); kwastGeluid.Play(); }

            float t = 0f;
            while (t < kwastTijd)
            {
                t += Time.deltaTime;
                Schilder(rect, kleur, richting, Mathf.SmoothStep(0f, 1f, t / kwastTijd));
                doek.mainTexture = doekB;
                yield return null;
            }
            Schilder(rect, kleur, richting, 1f);
            Wissel();
            doek.mainTexture = doekA;
            yield return new WaitForSeconds(Bereik(pauze.x, pauze.y));
        }
    }

    // doekB = doekA + het nieuwe vlak (tot 'voortgang')
    void Schilder(Vector4 rect, Color kleur, float richting, float voortgang)
    {
        verf.SetVector("_Rect", rect);
        verf.SetColor("_Kleur", kleur);
        verf.SetFloat("_Voortgang", voortgang);
        verf.SetFloat("_Richting", richting);
        verf.SetFloat("_Zaad", zaad * 13.7f + rect.x * 91f + rect.y * 57f);
        verf.SetVector("_Rand", new Vector4(lijnDikte / 2f / formaat.x, lijnDikte / 2f / formaat.y, 0, 0));
        Graphics.Blit(doekA, doekB, verf);
    }

    void Wissel() { (doekA, doekB) = (doekB, doekA); }

    // Nieuwe lijnen voor het raster (in meter vanaf linksonder)
    void NieuweLijnen(bool alles)
    {
        if (alles) { lijnenX.Clear(); lijnenY.Clear(); }
        VulLijnen(lijnenX, formaat.x, alles ? 3 : 1);
        VulLijnen(lijnenY, formaat.y, alles ? 2 : 1);
    }

    void VulLijnen(List<float> lijnen, float lengte, int aantal)
    {
        for (int i = 0; i < aantal; i++)
        {
            // Lijnen op een raster van 5 cm, niet te dicht bij elkaar
            for (int poging = 0; poging < 20; poging++)
            {
                float p = Mathf.Round(Bereik(0.25f, lengte - 0.25f) / 0.05f) * 0.05f;
                bool vrij = true;
                foreach (var q in lijnen) if (Mathf.Abs(q - p) < 0.45f) { vrij = false; break; }
                if (vrij) { lijnen.Add(p); break; }
            }
        }
        // Weinig lijnen = grote vakken. De oudste lijnen worden losgelaten (hun verf blijft wel staan)
        while (lijnen.Count > 4) lijnen.RemoveAt(0);
    }

    // Kies een nieuw vlak tussen twee lijnen (of de rand van de wand) en een kleur
    void Kies(out Vector4 rect, out Color kleur, out float richting)
    {
        var xs = Grenzen(lijnenX, formaat.x);
        var ys = Grenzen(lijnenY, formaat.y);
        // Een vlak beslaat vaak twee of drie vakken tegelijk
        int x0 = toeval.Next(0, xs.Count - 1), x1 = Mathf.Min(xs.Count - 1, x0 + 1 + toeval.Next(0, 3));
        int y0 = toeval.Next(0, ys.Count - 1), y1 = Mathf.Min(ys.Count - 1, y0 + 1 + toeval.Next(0, 2));
        double soort = toeval.NextDouble();
        bool groot = soort < kansGrootVlak;
        bool balk = !groot && soort < kansGrootVlak + 0.12;
        if (groot)
        {
            // Een heel groot vlak: de halve wand of meer in één keer
            x0 = Mathf.Min(toeval.Next(0, 2), xs.Count - 2);
            x1 = Mathf.Clamp(xs.Count - 1 - toeval.Next(0, 2), x0 + 1, xs.Count - 1);
            y0 = 0;
            y1 = Mathf.Max(1, ys.Count - 1 - (toeval.NextDouble() < 0.5 ? 1 : 0));
        }
        // Af en toe een lange smalle balk: kenmerkend voor Mondriaan
        else if (balk) { x0 = 0; x1 = xs.Count - 1; }
        rect = new Vector4(xs[x0] / formaat.x, ys[y0] / formaat.y, xs[x1] / formaat.x, ys[y1] / formaat.y);
        if (balk)   // balk over de hele breedte: smal maken
        {
            float midden = (rect.y + rect.w) / 2f, half = Bereik(0.03f, 0.07f) / formaat.y;
            rect.y = midden - half; rect.w = midden + half;
        }

        // Kleur kiezen; een groot vlak wordt nooit zwart
        do
        {
            float r = (float)toeval.NextDouble(), som = 0f;
            kleur = Wit;
            foreach (var (k, kans) in Palet) { som += kans; if (r <= som) { kleur = k; break; } }
        } while (groot && kleur == Zwart);
        richting = (rect.z - rect.x) * formaat.x >= (rect.w - rect.y) * formaat.y ? 0f : 1f;   // kwast langs de lange kant
    }

    static List<float> Grenzen(List<float> lijnen, float lengte)
    {
        var g = new List<float>(lijnen) { 0f, lengte };
        g.Sort();
        return g;
    }

    float Bereik(float a, float b) => a + (float)toeval.NextDouble() * (b - a);
}
