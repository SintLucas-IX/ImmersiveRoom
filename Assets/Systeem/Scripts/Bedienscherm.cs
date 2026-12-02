using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Het regiescherm op de pc (Display 1): "Immersive Room Control". Studenten hoeven hier niets mee te doen: het staat er vanzelf,
/// in elke scene. Stijl: zoals Meta Quest Developer Hub (donker, kaarten, Segoe UI).
///
/// Bovenaan de vier wanden naast elkaar, in de volgorde 4 · 1 · 2 · 3 (sta je met je gezicht naar wand 1, dan is wand 4 links en
/// wand 2 rechts). Daaronder links de verbonden apparaten (tracker, controllers, toetsenborden, NFC-lezer, ...) en rechts de state
/// van de productie met alle controls: de toetsen van de productie en de toetsen van de regie zelf (F3, F4, ...).
/// </summary>
public class Bedienscherm : MonoBehaviour
{
    static readonly int[] Volgorde = { 4, 1, 2, 3 };

    /// <summary>Melding onder op het regiescherm (bv. de stappen van het tracker-inmeten). Leeg = geen melding.</summary>
    public static string ExtraTekst { get; set; } = "";

    // Kleuren en maten (zoals MQDH en de regie van het Spookhuis)
    static readonly Color Achtergrond = Hex("232323");
    static readonly Color Titelbalk = Hex("1A1A1A");
    static readonly Color Kaart = Hex("303030");
    static readonly Color KaartKop = Hex("363636");
    static readonly Color TekstGrijs = Hex("B0B0B0");
    const string Grijs = "#B0B0B0", Groen = "#3DDC3D", Oranje = "#F2A33A", Donker = "#6E6E6E";
    const float Rand = 16f, TitelHoogte = 56f, KopHoogte = 44f, Straal = 10f;

    RectTransform wortel, titelbalk, wandenKaart, apparatenKaart, stateKaart;
    readonly RawImage[] beelden = new RawImage[5];
    readonly RectTransform[] beeldVak = new RectTransform[5];
    readonly TMP_Text[] wandNaam = new TMP_Text[5];
    TMP_Text titel, apparaten, stateKop, productie, regie, melding;
    RectTransform meldingVak;
    Vector2 vorigeMaat;
    float volgendeTekst;

    void Start()
    {
        var go = new GameObject("Regiescherm: Immersive Room Control", typeof(Canvas), typeof(CanvasScaler));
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
        Vlak(wortel, "Achtergrond", Achtergrond, 0f);
        titelbalk = Vlak(wortel, "Titelbalk", Titelbalk, 0f);
        titel = Tekst(titelbalk, "Immersive Room Control", 22, true, Color.white, TextAlignmentOptions.MidlineLeft);
        Vul(titel.rectTransform, new Vector2(24, 0), new Vector2(-24, 0));

        // De vier wanden
        wandenKaart = Vlak(wortel, "Wanden", Kaart, Straal);
        // Ondoorzichtig tekenen: de lucht in een wandbeeld is soms doorzichtig (alfa 0), op de beamer niet
        var shader = Resources.Load<Shader>("WandVoorbeeld");
        if (shader == null) Debug.LogError("[Bedienscherm] Shader WandVoorbeeld niet gevonden (Assets/Systeem/Resources).");
        var materiaal = shader != null ? new Material(shader) : null;
        foreach (int w in Volgorde)
        {
            var b = new GameObject("Wand " + w, typeof(RectTransform), typeof(RawImage));
            b.transform.SetParent(wandenKaart, false);
            beelden[w] = b.GetComponent<RawImage>();
            beelden[w].raycastTarget = false;
            beelden[w].material = materiaal;
            beeldVak[w] = (RectTransform)b.transform;
            wandNaam[w] = Tekst(wandenKaart, "Wand " + w, 14, false, TekstGrijs, TextAlignmentOptions.Center);
        }
        // Wand 4: links zit de ingang, daar blijft de beamer zwart (zie WandKalibratie.IngangDeel)
        var ingang = Vlak(beeldVak[4], "Ingang", Color.black, 0f);
        ingang.anchorMax = new Vector2(WandKalibratie.IngangDeel, 1f);

        // Links: verbonden apparaten
        apparatenKaart = Vlak(wortel, "Verbonden apparaten", Kaart, Straal);
        Kop(apparatenKaart, "Verbonden apparaten");
        apparaten = Tekst(apparatenKaart, "", 15, false, Color.white, TextAlignmentOptions.TopLeft);
        Vul(apparaten.rectTransform, new Vector2(20, 16), new Vector2(-20, -KopHoogte - 14));
        apparaten.lineSpacing = 6;

        // Rechts: state en controls
        stateKaart = Vlak(wortel, "State", Kaart, Straal);
        stateKop = Tekst(stateKaart, "", 15, false, Color.white, TextAlignmentOptions.TopLeft);
        productie = Tekst(stateKaart, "", 15, false, Color.white, TextAlignmentOptions.TopLeft);
        regie = Tekst(stateKaart, "", 15, false, Color.white, TextAlignmentOptions.TopLeft);
        productie.lineSpacing = regie.lineSpacing = 10;
        meldingVak = Vlak(stateKaart, "Melding", Hex("3A3326"), 6f);
        melding = Tekst(meldingVak, "", 15, false, Hex("FFD27A"), TextAlignmentOptions.TopLeft);
        Vul(melding.rectTransform, new Vector2(14, 10), new Vector2(-14, -10));
        meldingVak.gameObject.SetActive(false);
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

        // De teksten 10 keer per seconde (TextMeshPro opnieuw opmaken kost tijd)
        if (Time.unscaledTime < volgendeTekst) return;
        volgendeTekst = Time.unscaledTime + 0.1f;
        apparaten.text = ApparatenTekst();
        StateTeksten();
        string m = MeldingTekst();
        bool aan = m.Length > 0;
        if (meldingVak.gameObject.activeSelf != aan) { meldingVak.gameObject.SetActive(aan); vorigeMaat = Vector2.zero; }
        melding.text = m;
    }

    // ---------- Indeling ----------

    void Indelen(Vector2 maat)
    {
        Zet(titelbalk, 0, maat.y - TitelHoogte, maat.x, TitelHoogte);

        // Wanden: zo groot als past (breedte), maar hooguit 42 % van de hoogte
        const float tussen = 6f, pad = 14f, naam = 26f;
        float totaal = 0f;
        foreach (int w in Volgorde) totaal += WandKalibratie.WandVerhouding(w);
        float binnen = maat.x - 2 * Rand - 2 * pad;
        float hoog = Mathf.Min((binnen - tussen * (Volgorde.Length - 1)) / totaal, maat.y * 0.42f);
        float kaartHoog = pad + hoog + naam + 4f;
        float kaartBoven = maat.y - TitelHoogte - Rand;
        Zet(wandenKaart, Rand, kaartBoven - kaartHoog, maat.x - 2 * Rand, kaartHoog);
        float breedteAlles = hoog * totaal + tussen * (Volgorde.Length - 1);
        float x = (maat.x - 2 * Rand - breedteAlles) / 2f;
        foreach (int w in Volgorde)
        {
            float b = hoog * WandKalibratie.WandVerhouding(w);
            Zet(beeldVak[w], x, naam + 4f, b, hoog);
            Zet(wandNaam[w].rectTransform, x, 2f, b, naam);
            x += b + tussen;
        }

        // Twee kolommen: links smal (apparaten), rechts breed (state en controls)
        float boven = kaartBoven - kaartHoog - Rand;
        float kolomHoog = boven - Rand;
        float links = Mathf.Max(380f, (maat.x - 3 * Rand) * 0.3f);
        float rechts = maat.x - 3 * Rand - links;
        Zet(apparatenKaart, Rand, Rand, links, kolomHoog);
        Zet(stateKaart, 2 * Rand + links, Rand, rechts, kolomHoog);

        // In de rechterkaart: kop (state + naam), dan de controls in twee kolommen, onderaan eventueel een melding
        const float kop = 80f;
        bool metMelding = meldingVak.gameObject.activeSelf;
        float meldingHoog = metMelding ? Mathf.Min(170f, kolomHoog * 0.4f) : 0f;
        Zet(stateKop.rectTransform, 22, kolomHoog - kop - 14, rechts - 44, kop);
        float lijstOnder = 16 + (metMelding ? meldingHoog + 12 : 0);
        float lijstHoog = kolomHoog - kop - 24 - lijstOnder;
        float half = (rechts - 44 - 30) / 2f;
        Zet(productie.rectTransform, 22, lijstOnder, half * 1.1f, lijstHoog);
        Zet(regie.rectTransform, 22 + half * 1.1f + 30, lijstOnder, half * 0.9f, lijstHoog);
        if (metMelding) Zet(meldingVak, 16, 16, rechts - 32, meldingHoog);
    }

    // ---------- Teksten ----------

    static string Bol(string kleur) => "<color=" + kleur + ">●</color>  ";
    static string Klein(string s) => "<size=13><color=" + Grijs + ">" + s + "</color></size>";
    // Een toets als "knopje": lichtgrijs vlak achter de tekst, met een spatie ruimte aan beide kanten
    static string Toets(string s) => "<mark=#5A5A5AFF><color=#FFFFFF> " + s.Replace(" ", " ") + " </color></mark>";

    string ApparatenTekst()
    {
        var sb = new StringBuilder();

        // SteamVR: tracker, controllers, base stations
        if (!Tracker.SteamVRVerbonden)
            sb.Append(Bol(Donker)).Append("SteamVR  ").Append(Klein(Tracker.Status)).Append('\n');
        else
        {
            sb.Append(Bol(Tracker.Gevonden ? Groen : Tracker.Serienummer != "" ? Oranje : Donker)).Append("Vive Tracker");
            if (Tracker.Serienummer != "") sb.Append("  ").Append(Klein(Tracker.Serienummer));
            sb.Append('\n').Append("      ");
            if (!Tracker.Gevonden) sb.Append(Klein(Tracker.Status));
            else if (!Tracker.Gekalibreerd) sb.Append(Klein("nog niet ingemeten: druk F7"));
            else sb.Append(Klein(Plek(Tracker.VanafHoek)));
            sb.Append('\n');
            Controller(sb, Tracker.Links, "Controller links");
            Controller(sb, Tracker.Rechts, "Controller rechts");
            int bs = Tracker.AantalBaseStations;
            sb.Append(Bol(bs >= 2 ? Groen : bs == 1 ? Oranje : Donker)).Append("Base stations  ").Append(Klein(bs + " gezien")).Append('\n');
        }

        // Toetsenborden, ESP32, NFC-lezer, ... (Windows)
        sb.Append('\n');
        var lijst = Apparaten.Lijst;
        if (!Apparaten.Werkt) sb.Append(Klein("Toetsenborden en NFC-lezers: alleen op Windows te zien.")).Append('\n');
        foreach (var a in lijst)
        {
            sb.Append(Bol(Groen)).Append(a.Naam);
            if (a.Naam != a.WindowsNaam && a.WindowsNaam != "") sb.Append("  ").Append(Klein(a.WindowsNaam));
            sb.Append('\n').Append("      ").Append(Klein(a.Id)).Append('\n');
        }
        if (Apparaten.LaatsteInvoer != "") sb.Append('\n').Append(Klein("Laatste toets: " + Apparaten.LaatsteInvoer));
        return sb.ToString();
    }

    static void Controller(StringBuilder sb, Tracker.Controller c, string naam)
    {
        if (!c.Verbonden) return;   // niet aan of niet gekoppeld: niet tonen
        sb.Append(Bol(c.Gevonden ? Groen : Oranje)).Append(naam);
        if (c.Naam != "") sb.Append("  ").Append(Klein(c.Naam));
        sb.Append('\n').Append("      ");
        string s = c.Gevonden ? (Tracker.Gekalibreerd ? Plek(c.VanafHoek) : "gevonden") : "ziet de base stations niet";
        if (c.Batterij >= 0) s += "  ·  batterij " + Mathf.RoundToInt(c.Batterij * 100) + " %";
        sb.Append(Klein(s)).Append('\n');
    }

    static string Plek(Vector3 v) =>
        v.z.ToString("0.00") + " m van wand 1  ·  " + v.x.ToString("0.00") + " m van wand 2  ·  hoogte " + v.y.ToString("0.00") + " m";

    void StateTeksten()
    {
        var ps = ProductieStates.Actief;
        if (ps == null || ps.states.Count == 0)
        {
            stateKop.text = "<size=26><b>Geen states</b></size>\n<color=" + Grijs + ">Deze scene heeft geen ProductieStates.</color>";
            productie.text = "<b>Controls:</b>";
        }
        else
        {
            int n = ps.HuidigeState;
            stateKop.text = "<size=26><b>State " + n + "</b></size>\n<size=20>" + ps.states[n].naam + "</size>";
            var sb = new StringBuilder("<b>Controls:</b>\n\n").Append(Klein("PRODUCTIE")).Append('\n');
            foreach (var actie in ps.states[n].toetsen) Regel(sb, ps, actie);
            if (ps.inElkeState.Count > 0)
            {
                sb.Append('\n').Append(Klein("IN ELKE STATE")).Append('\n');
                foreach (var actie in ps.inElkeState) Regel(sb, ps, actie);
            }
            sb.Append('\n').Append(Klein("Laatste toets: " + ProductieStates.LaatsteToets + "     Laatste NFC-code: " + ProductieStates.LaatsteNfcCode));
            productie.text = sb.ToString();
        }
        regie.text = RegieTekst();
    }

    static void Regel(StringBuilder sb, ProductieStates ps, Toetsactie actie)
    {
        var delen = ProductieStates.Wanneer(actie);
        for (int i = 0; i < delen.Count; i++) sb.Append(i > 0 ? "  " : "").Append(Toets(delen[i]));
        sb.Append("   ").Append(string.IsNullOrWhiteSpace(actie.omschrijving) ? "-" : actie.omschrijving);
        if (actie.naarAndereState && actie.volgendeState >= 0 && actie.volgendeState < ps.states.Count)
            sb.Append("  ").Append(Klein("→ " + actie.volgendeState + " " + ps.states[actie.volgendeState].naam));
        sb.Append('\n');
    }

    // De toetsen van de regie zelf (niet van de productie)
    static string RegieTekst()
    {
        bool beamers = Modus.Beamers;
        var sb = new StringBuilder("\n\n").Append(Klein("REGIE")).Append('\n');
        bool d3 = Anaglyph3D.IsAan;
        sb.Append(Toets("F3")).Append("   3D (rood/blauw)  ").Append(Klein(d3 ? "aan" : "uit")).Append('\n');
        sb.Append(Toets("F4")).Append("   hoofdtracking  ").Append(Klein(Hoofdtracking.Aan ? "aan · " + Hoofdtracking.Bron : "uit")).Append('\n');
        sb.Append(Toets("Shift+F4")).Append("   hoofdtracking ijken\n");
        if (d3) sb.Append(Toets("F5")).Append(' ').Append(Toets("F6")).Append("   3D donkerder / lichter  ").Append(Klein("Shift = gamma")).Append('\n');
        sb.Append(Toets("F7")).Append("   tracker inmeten (3 plekken)\n");
        AlleenBeamers(sb, beamers, "F8", "kleurtest 3D-bril");
        AlleenBeamers(sb, beamers, "F9", "wanden kalibreren met content");
        AlleenBeamers(sb, beamers, "F11", "hoekpunten per wand");
        AlleenBeamers(sb, beamers, "F12", "beamers aan de wanden koppelen");
        sb.Append(Toets("Esc")).Append("   stoppen met instellen\n");
        if (!beamers) sb.Append('\n').Append(Klein("Simulatie: F8, F9, F11 en F12 werken alleen met de beamers."));
        return sb.ToString();
    }

    static void AlleenBeamers(StringBuilder sb, bool beamers, string toets, string wat)
    {
        if (beamers) sb.Append(Toets(toets)).Append("   ").Append(wat).Append('\n');
        else sb.Append("<alpha=#66>").Append(Toets(toets)).Append("<alpha=#66>   ").Append(wat).Append("<alpha=#FF>\n");
    }

    static string MeldingTekst()
    {
        string m = ExtraTekst ?? "";
        string h = Hoofdtracking.MeldingNu;
        if (h != "") m = m.Length > 0 ? m + "\n" + h : h;
        return m.Trim();
    }

    // ---------- Hulpjes ----------

    static Color Hex(string s) { ColorUtility.TryParseHtmlString("#" + s, out var c); return c; }

    // Plaats in eenheden van de ouder, gemeten vanaf linksonder
    static void Zet(RectTransform rt, float x, float y, float breed, float hoog)
    {
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(Mathf.Max(0, breed), Mathf.Max(0, hoog));
    }

    static void Vul(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = min; rt.offsetMax = max;
    }

    void Kop(RectTransform kaart, string tekst)
    {
        var kop = Vlak(kaart, "Kop", KaartKop, Straal);
        kop.anchorMin = new Vector2(0, 1); kop.anchorMax = Vector2.one;
        kop.offsetMin = new Vector2(0, -KopHoogte); kop.offsetMax = Vector2.zero;
        var t = Tekst(kop, tekst, 16, true, Color.white, TextAlignmentOptions.MidlineLeft);
        Vul(t.rectTransform, new Vector2(20, 0), new Vector2(-20, 0));
    }

    static RectTransform Vlak(Transform ouder, string naam, Color kleur, float straal)
    {
        var go = new GameObject(naam, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(ouder, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = kleur;
        img.raycastTarget = false;
        if (straal > 0)
        {
            img.sprite = Afgerond();
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 10f / straal;
        }
        return rt;
    }

    static Sprite afgerond;

    // Witte 9-slice met afgeronde hoeken (bij multiplier 1 is de hoekradius 10 eenheden)
    static Sprite Afgerond()
    {
        if (afgerond != null) return afgerond;
        const int r = 32, n = r * 2 + 2;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(r - x - 0.5f, x + 0.5f - (n - r)));
                float dy = Mathf.Max(0, Mathf.Max(r - y - 0.5f, y + 0.5f - (n - r)));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f) * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        afgerond = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f * r / 10f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        return afgerond;
    }

    static TMP_FontAsset gewoon, vet;
    static bool lettersGeladen;

    // Segoe UI zoals MQDH (staat op elke Windows-pc). Anders het standaardlettertype van TextMeshPro.
    static TMP_FontAsset Letter(bool zwaar)
    {
        if (!lettersGeladen)
        {
            lettersGeladen = true;
            gewoon = SysteemLetter("Regular");
            vet = SysteemLetter("Semibold");
        }
        return zwaar ? vet : gewoon;
    }

    static TMP_FontAsset SysteemLetter(string stijl)
    {
        TMP_FontAsset f = null;
        try { f = TMP_FontAsset.CreateFontAsset("Segoe UI", stijl); } catch { }
        if (f == null) return null;
        // Tekens die Segoe UI niet heeft (bv. het bolletje) uit het standaardlettertype
        if (TMP_Settings.defaultFontAsset != null) f.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
        return f;
    }

    static TMP_Text Tekst(Transform ouder, string inhoud, float grootte, bool zwaar, Color kleur, TextAlignmentOptions uitlijning)
    {
        var go = new GameObject("Tekst", typeof(RectTransform));
        go.transform.SetParent(ouder, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        var f = Letter(zwaar);
        if (f != null) t.font = f;
        else if (zwaar) t.fontStyle = FontStyles.Bold;
        t.text = inhoud;
        t.fontSize = grootte;
        t.color = kleur;
        t.alignment = uitlijning;
        t.richText = true;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        return t;
    }
}
