using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Het eerste scherm (Display 1): de vier wanden naast elkaar, met daaronder de state van de productie. Studenten hoeven hier
/// niets mee te doen: het staat er vanzelf, in elke scene.
///
/// In de simulatie (Play in de Editor, of een build op een laptop) zie je zo alle vier de wanden tegelijk, zonder beamers.
/// In de Immersive Room is dit het bedienscherm: dezelfde vier wanden als op de beamers, als voorbeeld voor de bediener.
/// Volgorde van links naar rechts: wand 4, 1, 2, 3. Zo sluiten de wanden op elkaar aan, zoals je om je heen kijkt
/// (sta je met je gezicht naar wand 1, dan is wand 4 links en wand 2 rechts).
/// </summary>
public class Bedienscherm : MonoBehaviour
{
    static readonly int[] Volgorde = { 4, 1, 2, 3 };
    static readonly string[] WandNaam =
    {
        "",
        "Wand 1 - bij de pc",
        "Wand 2 - links",
        "Wand 3 - achterwand",
        "Wand 4 - rechts (links de ingang)",
    };

    /// <summary>Extra regels onder op het bedienscherm (bv. de tracker). Leeg = niets.</summary>
    public static string ExtraTekst { get; set; } = "";

    RectTransform wortel;
    readonly RawImage[] beelden = new RawImage[5];
    readonly RectTransform[] beeldVak = new RectTransform[5];
    readonly RectTransform[] naamVak = new RectTransform[5];
    Text kop, info, extra, toetsen;
    Vector2 vorigeMaat;

    void Start()
    {
        var go = new GameObject("Bedienscherm: vier wanden", typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.targetDisplay = 0;
        canvas.sortingOrder = 100;   // onder de meldingen van de wandindeling en de kalibratie (999-1001)
        var schaal = go.GetComponent<CanvasScaler>();
        schaal.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        schaal.referenceResolution = new Vector2(1920, 1080);
        schaal.matchWidthOrHeight = 0.5f;
        wortel = (RectTransform)go.transform;

        // Donkere achtergrond: een camera van de scene die (per ongeluk) naar dit scherm tekent, zie je dan niet
        Vlak(wortel, new Color(0.08f, 0.08f, 0.09f), Vector2.zero, Vector2.one);

        kop = Tekst(wortel, "", 28, TextAnchor.UpperLeft, new Color(0.95f, 0.85f, 0.3f));
        // Ondoorzichtig tekenen: de lucht in een wandbeeld is soms doorzichtig (alfa 0), op de beamer niet
        var shader = Resources.Load<Shader>("WandVoorbeeld");
        if (shader == null) Debug.LogError("[Bedienscherm] Shader WandVoorbeeld niet gevonden (Assets/Systeem/Resources).");
        var materiaal = shader != null ? new Material(shader) : null;
        foreach (int w in Volgorde)
        {
            var naam = Tekst(wortel, WandNaam[w], 22, TextAnchor.LowerCenter, new Color(0.8f, 0.8f, 0.8f));
            naamVak[w] = naam.rectTransform;
            var go2 = new GameObject("Wand " + w, typeof(RectTransform), typeof(RawImage));
            go2.transform.SetParent(wortel, false);
            beelden[w] = go2.GetComponent<RawImage>();
            beelden[w].raycastTarget = false;
            beelden[w].material = materiaal;
            beeldVak[w] = (RectTransform)go2.transform;
        }
        // Wand 4: links zit de ingang, daar blijft de beamer zwart (zie WandKalibratie.IngangDeel)
        Vlak(beeldVak[4], Color.black, Vector2.zero, new Vector2(WandKalibratie.IngangDeel, 1f));
        info = Tekst(wortel, "", 24, TextAnchor.UpperLeft, Color.white);
        extra = Tekst(wortel, "", 24, TextAnchor.UpperLeft, new Color(0.6f, 0.9f, 1f));
        toetsen = Tekst(wortel, "", 20, TextAnchor.LowerLeft, new Color(0.6f, 0.6f, 0.6f));
        toetsen.text = Modus.Beamers
            ? "F3 = 3D aan/uit    F4 = hoofdtracking    F7 = tracker kalibreren    F8 = kleurtest 3D-bril    F9 = kalibreren    F12 = beamers aan de wanden koppelen"
            : "F3 = 3D aan/uit    F4 = hoofdtracking    F7 = tracker kalibreren    (F9 en F12 werken alleen met de beamers in de Immersive Room)";
        kop.text = Modus.Beamers
            ? "IMMERSIVE ROOM  -  bedienscherm: zo zien de vier wanden eruit"
            : "SIMULATIE  -  zo zien de vier wanden eruit in de Immersive Room (geen beamers nodig)";
    }

    void LateUpdate()
    {
        if (wortel == null) return;
        var maat = wortel.rect.size;
        if (maat != vorigeMaat) { Indelen(maat); vorigeMaat = maat; }

        float h = Mathf.Clamp01(WandKalibratie.Helderheid);
        foreach (int w in Volgorde)
        {
            var beeld = WandKalibratie.Wandbeeld(w);
            beelden[w].texture = beeld;
            beelden[w].color = beeld != null ? new Color(h, h, h, 1f) : Color.black;
        }
        info.text = string.IsNullOrEmpty(ProductieStates.InfoTekst) ? "(deze scene heeft geen ProductieStates)" : ProductieStates.InfoTekst;
        extra.text = ExtraTekst;
    }

    // Alles op zijn plek zetten (opnieuw als het scherm of de Game-weergave een andere maat krijgt)
    void Indelen(Vector2 maat)
    {
        const float rand = 20f, tussen = 4f, kopHoogte = 50f, naamHoogte = 30f;
        float totaal = 0f;
        foreach (int w in Volgorde) totaal += WandKalibratie.WandVerhouding(w);
        float beschikbaar = maat.x - 2 * rand - tussen * (Volgorde.Length - 1);
        float hoog = Mathf.Min(beschikbaar / totaal, maat.y * 0.55f);
        float breedteAlles = hoog * totaal + tussen * (Volgorde.Length - 1);
        float x = (maat.x - breedteAlles) / 2f;
        float boven = maat.y - kopHoogte - naamHoogte;   // bovenkant van de wandbeelden, vanaf de onderkant gemeten

        Zet(kop.rectTransform, rand, maat.y - kopHoogte, maat.x - 2 * rand, kopHoogte - 8);
        foreach (int w in Volgorde)
        {
            float b = hoog * WandKalibratie.WandVerhouding(w);
            Zet(beeldVak[w], x, boven - hoog, b, hoog);
            Zet(naamVak[w], x, boven, b, naamHoogte);
            x += b + tussen;
        }
        float onder = boven - hoog - 20f;
        float kolom = (maat.x - 3 * rand) / 2f;
        Zet(info.rectTransform, rand, 60f, kolom, onder - 60f);
        Zet(extra.rectTransform, 2 * rand + kolom, 60f, kolom, onder - 60f);
        Zet(toetsen.rectTransform, rand, 12f, maat.x - 2 * rand, 40f);
    }

    // Plaats in eenheden van het canvas, gemeten vanaf linksonder
    static void Zet(RectTransform rt, float x, float y, float breed, float hoog)
    {
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(Mathf.Max(0, breed), Mathf.Max(0, hoog));
    }

    static void Vlak(Transform ouder, Color kleur, Vector2 min, Vector2 max)
    {
        var go = new GameObject("Achtergrond", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(ouder, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = kleur;
        img.raycastTarget = false;
    }

    static Text Tekst(Transform ouder, string inhoud, int grootte, TextAnchor uitlijning, Color kleur)
    {
        var go = new GameObject("Tekst", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(ouder, false);
        var t = go.GetComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = inhoud;
        t.fontSize = grootte;
        t.alignment = uitlijning;
        t.color = kleur;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.raycastTarget = false;
        return t;
    }
}
