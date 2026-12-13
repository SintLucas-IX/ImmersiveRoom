using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Het regiescherm op de pc (Display 1): "Immersive Room Control". Studenten hoeven hier niets mee te doen: het staat er vanzelf,
/// in elke scene. Stijl: zoals Meta Quest Developer Hub (donker, kaarten, Segoe UI).
///
/// Bovenaan de vier wanden naast elkaar, in de volgorde 1 · 2 · 3 · 4 (zo lopen ze in elkaar over; wand 4 sluit weer aan op wand 1, links van
/// wand 1). Daaronder links de verbonden apparaten: een systeemdiagram (zie Bedienscherm.Systeemdiagram.cs) met de details
/// eronder. Rechts de state van de productie met alle controls, per apparaat, en de toetsen van de regie zelf (F3, F4, ...).
/// </summary>
public partial class Bedienscherm : MonoBehaviour
{
    static readonly int[] Volgorde = { 1, 2, 3, 4 };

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
    TMP_Text titel, meldingRegel, apparaten, stateKop, productie, regie, melding;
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
        // Rechts in de titelbalk: de laatste melding van de productie (zie Melding.cs), in plaats van tekst in de Console
        meldingRegel = Tekst(titelbalk, "", 15, false, TekstGrijs, TextAlignmentOptions.MidlineRight);
        Vul(meldingRegel.rectTransform, new Vector2(340, 0), new Vector2(-24, 0));
        meldingRegel.textWrappingMode = TextWrappingModes.NoWrap;
        meldingRegel.overflowMode = TextOverflowModes.Ellipsis;

        // De vier wanden
        wandenKaart = Vlak(wortel, "Wanden", Kaart, Straal);
        // Ondoorzichtig tekenen: de lucht in een wandbeeld is soms doorzichtig (alfa 0), op de beamer niet
        var shader = Resources.Load<Shader>("WandVoorbeeld");
        if (shader == null) Melding.Fout("Bedienscherm", "Shader WandVoorbeeld niet gevonden (Assets/Systeem/Resources).");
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
        MaakDiagram(apparatenKaart);
        // Onder het diagram de details (serienummer, plek, batterij, kenmerk van elk toetsenbord)
        apparaten = Tekst(apparatenKaart, "", 14, false, Color.white, TextAlignmentOptions.TopLeft);
        apparaten.lineSpacing = 2;
        apparaten.enableAutoSizing = true;
        apparaten.fontSizeMin = 10;
        apparaten.fontSizeMax = 14;

        // Rechts: state en controls
        stateKaart = Vlak(wortel, "State", Kaart, Straal);
        stateKop = Tekst(stateKaart, "", 15, false, Color.white, TextAlignmentOptions.TopLeft);
        productie = Tekst(stateKaart, "", 15, false, Color.white, TextAlignmentOptions.TopLeft);
        regie = Tekst(stateKaart, "", 15, false, Color.white, TextAlignmentOptions.TopLeft);
        productie.lineSpacing = regie.lineSpacing = 2;
        // Veel controls? Dan wordt de tekst kleiner in plaats van dat de onderste regels wegvallen
        productie.enableAutoSizing = true;
        productie.fontSizeMin = 10;
        productie.fontSizeMax = 15;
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
        float diagramHoog = TekenDiagram(apparatenKaart.rect.width - 40f);
        Vul(apparaten.rectTransform, new Vector2(20, 12), new Vector2(-20, -KopHoogte - 16 - diagramHoog - 4));
        apparaten.text = ApparatenTekst();
        StateTeksten();
        meldingRegel.text = MeldingRegelTekst();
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
    // Een toets die nu niets doet: donker knopje met grijze tekst
    static string UitToets(string s) => "<mark=#3A3A3AFF><color=" + Donker + "> " + s.Replace(" ", " ") + " </color></mark>";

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

    // Eén regel bij de controls: links de toets, knop of NFC-code, rechts wat hij doet
    class Control
    {
        public string knop, wat, naar;
        public bool actief;
        // Als hij nu niets doet: in welke states hij wel werkt, en wat hij daar doet
        public readonly List<int> states = new List<int>();
        public readonly List<string> watDaar = new List<string>();
    }

    readonly List<Control> keys = new List<Control>(), knuckles = new List<Control>(), nfc = new List<Control>();

    void StateTeksten()
    {
        var ps = ProductieStates.Actief;
        float kolom = 0f;
        var sb = new StringBuilder("<b>Controls:</b>\n").Append(Klein("PRODUCTIE")).Append('\n');
        if (ps == null || ps.states.Count == 0)
        {
            stateKop.text = "<size=26><b>State -</b></size>\n<color=" + Grijs + ">Deze scene heeft geen ProductieStates.</color>";
            sb.Append(Klein("geen"));
        }
        else
        {
            int n = ps.HuidigeState;
            stateKop.text = "<size=26><b>State " + n + "</b></size>\n<size=20>" + ps.states[n].naam + "</size>";
            Verzamel(ps);
            foreach (var lijst in new[] { keys, knuckles, nfc })
                foreach (var c in lijst) kolom = Mathf.Max(kolom, Breedte(productie, Toets(c.knop)));
            kolom += 24f;

            bool controllers = Tracker.Links.Verbonden || Tracker.Rechts.Verbonden;
            string knucklesNaam = Tracker.Links.Naam != "" ? Tracker.Links.Naam : Tracker.Rechts.Naam != "" ? Tracker.Rechts.Naam : "Knuckles";
            Rubriek(sb, "Keys", keys, true, kolom);
            Rubriek(sb, knucklesNaam, knuckles, controllers, kolom);
            Rubriek(sb, "NFC", nfc, true, kolom);
        }
        productie.text = sb.ToString();
        regie.text = RegieTekst();
    }

    // Alle controls van alle states, per apparaat. Volgorde = waar ze het eerst voorkomen, dan springt de lijst niet.
    void Verzamel(ProductieStates ps)
    {
        keys.Clear(); knuckles.Clear(); nfc.Clear();
        int n = ps.HuidigeState;
        for (int s = 0; s <= ps.states.Count; s++)
        {
            bool elke = s == ps.states.Count;   // de laatste ronde: 'in elke state'
            var lijst = elke ? ps.inElkeState : ps.states[s].toetsen;
            bool actief = elke || s == n;
            foreach (var actie in lijst)
            {
                bool metNfc = !string.IsNullOrWhiteSpace(actie.nfcCode);
                if (metNfc) Voeg(nfc, ProductieStates.NfcTekst(actie), actie, ps, actief, s);
                else if (actie.toets != UnityEngine.InputSystem.Key.None) Voeg(keys, actie.toets.ToString(), actie, ps, actief, s);
                if (actie.knop != ControllerKnop.Geen) Voeg(knuckles, ProductieStates.KnopTekst(actie.knop), actie, ps, actief, s);
            }
        }
        foreach (var lijst in new[] { keys, knuckles, nfc })
            foreach (var c in lijst) KiesVolgende(c, n, ps.states.Count);
    }

    static void Voeg(List<Control> lijst, string knop, Toetsactie actie, ProductieStates ps, bool actief, int state)
    {
        var c = lijst.Find(x => x.knop == knop);
        if (c == null) { c = new Control { knop = knop }; lijst.Add(c); }
        if (c.actief) return;   // de eerste actieve telt (zo zoekt ProductieStates ook)
        string wat = string.IsNullOrWhiteSpace(actie.omschrijving) ? "-" : actie.omschrijving;
        if (!actief)
        {
            if (!c.states.Contains(state)) { c.states.Add(state); c.watDaar.Add(wat); }
            return;
        }
        c.actief = true;
        c.wat = wat;
        c.naar = actie.naarAndereState && actie.volgendeState >= 0 && actie.volgendeState < ps.states.Count
            ? "→ " + actie.volgendeState + " " + ps.states[actie.volgendeState].naam : "";
    }

    // Een control die nu niets doet: toon wat hij doet in de eerstvolgende state waar hij werkt,
    // met alle states waar hij precies dat doet, bv. "Blok A verdwijnt (state 1)".
    static void KiesVolgende(Control c, int huidig, int aantal)
    {
        if (c.actief || c.states.Count == 0) return;
        int beste = 0;
        for (int i = 1; i < c.states.Count; i++)
            if ((c.states[i] - huidig + aantal) % aantal < (c.states[beste] - huidig + aantal) % aantal) beste = i;
        c.wat = c.watDaar[beste];
        c.naar = "";
        var zelfde = new List<int>();
        for (int i = 0; i < c.states.Count; i++) if (c.watDaar[i] == c.wat) zelfde.Add(c.states[i]);
        c.states.Clear(); c.states.AddRange(zelfde);
    }

    static void Rubriek(StringBuilder sb, string kop, List<Control> lijst, bool apparaatAan, float kolom)
    {
        if (lijst.Count == 0) return;
        sb.Append(HalveRegel).Append(apparaatAan ? "<color=#E6E6E6>" : "<color=" + Donker + ">").Append("<b>").Append(kop).Append("</b></color>");
        if (!apparaatAan) sb.Append("  ").Append(Klein("niet verbonden"));
        sb.Append('\n');
        foreach (var c in lijst)
        {
            bool aan = c.actief && apparaatAan;
            sb.Append(aan ? Toets(c.knop) : UitToets(c.knop)).Append("<pos=").Append(kolom.ToString("0")).Append('>');
            if (aan)
            {
                sb.Append(c.wat);
                if (c.naar != "") sb.Append("  ").Append(Klein(c.naar));
            }
            else
            {
                sb.Append("<color=" + Donker + ">").Append(c.wat);
                if (!c.actief && c.states.Count > 0) sb.Append("  <size=13>(state ").Append(string.Join(", ", c.states)).Append(")</size>");
                sb.Append("</color>");
            }
            sb.Append('\n');
        }
    }

    // De toetsen van de regie zelf (niet van de productie). Wat nu niet kan, is grijs.
    string RegieTekst()
    {
        bool beamers = Modus.Beamers, d3 = Anaglyph3D.IsAan, tracker = Tracker.Gevonden;
        float kolom = Breedte(regie, Toets("Shift+F4")) + 24f;
        var sb = new StringBuilder("\n").Append(Klein("REGIE")).Append('\n').Append(HalveRegel)
            .Append("<color=#E6E6E6><b>Keys</b></color>\n");
        RegieRegel(sb, kolom, true, "3D (rood/blauw)  " + Klein(d3 ? "aan" : "uit"), "F3");
        RegieRegel(sb, kolom, true, "hoofdtracking  " + Klein(Hoofdtracking.Aan ? "aan · " + Hoofdtracking.Bron : "uit"), "F4");
        RegieRegel(sb, kolom, tracker, "hoofdtracking ijken", "Shift+F4");
        RegieRegel(sb, kolom, d3, "3D donkerder / lichter" + (d3 ? "  " + Klein("Shift = gamma") : ""), "F5", "F6");
        RegieRegel(sb, kolom, tracker, "tracker inmeten (3 plekken)", "F7");
        RegieRegel(sb, kolom, beamers, "kleurtest 3D-bril", "F8");
        RegieRegel(sb, kolom, beamers, "wanden kalibreren met content", "F9");
        RegieRegel(sb, kolom, beamers, "hoekpunten per wand", "F11");
        RegieRegel(sb, kolom, beamers, "beamers aan de wanden koppelen", "F12");
        RegieRegel(sb, kolom, true, "stoppen met instellen", "Esc");
        return sb.ToString();
    }

    static void RegieRegel(StringBuilder sb, float kolom, bool aan, string wat, params string[] toetsen)
    {
        for (int i = 0; i < toetsen.Length; i++) sb.Append(i > 0 ? " " : "").Append(aan ? Toets(toetsen[i]) : UitToets(toetsen[i]));
        sb.Append("<pos=").Append(kolom.ToString("0")).Append('>');
        if (aan) sb.Append(wat); else sb.Append("<color=" + Donker + ">").Append(wat).Append("</color>");
        sb.Append('\n');
    }

    // Een lege regel van halve hoogte (tussen de rubrieken)
    const string HalveRegel = "<size=7>\n</size>";

    // Breedte van een stukje tekst in deze tekstvak (voor de kolom met knopjes)
    static float Breedte(TMP_Text t, string s) => t.GetPreferredValues(s).x;

    // De laatste melding: tijd grijs, tekst grijs (info), oranje (waarschuwing) of rood (fout); na 30 s donkerder
    static string MeldingRegelTekst()
    {
        if (string.IsNullOrEmpty(Melding.Laatste)) return "";
        bool oud = (System.DateTime.Now - Melding.LaatsteTijd).TotalSeconds > 30;
        string kleur = oud ? Donker : Melding.LaatsteSoort == Melding.Soort.Fout ? "#FF6060"
                     : Melding.LaatsteSoort == Melding.Soort.Waarschuwing ? Oranje : Grijs;
        return "<color=" + Donker + ">" + Melding.LaatsteTijd.ToString("HH:mm:ss") + "</color>   <color=" + kleur + ">" +
               Melding.Laatste.Replace("<", "\u2039") + "</color>";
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
