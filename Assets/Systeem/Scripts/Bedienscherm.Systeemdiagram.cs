using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Het systeemdiagram bovenaan "Verbonden apparaten" op het regiescherm: de pc, met lijnen naar de beamers, de
/// SteamVR-apparaten (base stations, tracker, controllers) en de toetsenborden en NFC-lezers.
/// Doorgetrokken lijn = kabel, stippellijn = draadloos. Licht = werkt, oranje = half (bv. tracker nog niet ingemeten),
/// grijs = niet verbonden (wel in beeld). Een apparaat dat net een toets stuurde, licht even groen op.
/// </summary>
public partial class Bedienscherm
{
    enum Stand { Uit, Half, Aan }

    class Knoop { public RectTransform vak; public RawImage icoon, badge; public TMP_Text label; }

    struct Item
    {
        public string icoon, label;
        public Stand stand;
        public bool draadloos, spiegel, flits;
    }

    // Een apparaat dat deze sessie verbonden was: valt het weg, dan blijft het grijs in het diagram staan
    class Gezien { public string id, naam; public bool bluetooth; }

    static readonly Color IcoonAan = Hex("E6E6E6"), IcoonUit = Hex("4A4A4A"), IcoonHalf = Hex("F2A33A");
    static readonly Color LabelAan = Hex("CFCFCF"), LabelUit = Hex("6E6E6E"), LabelFlits = Hex("3DDC3D");
    static readonly Color LijnAan = Hex("8A8A8A"), LijnUit = Hex("454545");
    const float PcIcoon = 36f, Icoon = 30f, RijHoog = 72f, Stap = 78f, LabelBreed = 76f, EersteX = 56f;

    RectTransform diagram;
    readonly List<Knoop> knopen = new List<Knoop>();
    readonly List<Image> streepjes = new List<Image>();
    readonly Dictionary<string, Texture2D> iconen = new Dictionary<string, Texture2D>();
    readonly List<Gezien> gezien = new List<Gezien>();
    readonly List<Item> rij = new List<Item>();
    int knopenGebruikt, streepjesGebruikt;
    TMP_Text pcLabel;

    void MaakDiagram(RectTransform kaart)
    {
        var go = new GameObject("Systeemdiagram", typeof(RectTransform));
        go.transform.SetParent(kaart, false);
        diagram = (RectTransform)go.transform;
        diagram.anchorMin = diagram.anchorMax = diagram.pivot = new Vector2(0, 1);
        diagram.anchoredPosition = new Vector2(20, -KopHoogte - 16);
        pcLabel = Tekst(diagram, "", 15, true, Color.white, TextAlignmentOptions.MidlineLeft);
    }

    /// <summary>Tekent het diagram opnieuw en geeft de hoogte terug.</summary>
    float TekenDiagram(float breed)
    {
        knopenGebruikt = streepjesGebruikt = 0;
        float stam = 6f + PcIcoon / 2f;   // x van de verticale lijn onder de pc

        // De pc
        var pc = NieuweKnoop();
        Plaats(pc.vak, 6f, 0f, PcIcoon, PcIcoon);
        Plaats(pc.icoon.rectTransform, 0, 0, PcIcoon, PcIcoon);
        pc.icoon.texture = IcoonTex("pc"); pc.icoon.color = IcoonAan; pc.icoon.uvRect = new Rect(0, 0, 1, 1);
        pc.label.text = ""; pc.badge.gameObject.SetActive(false);
        Plaats(pcLabel.rectTransform, PcIcoon + 18f, 0f, breed - PcIcoon - 24f, PcIcoon);
        pcLabel.text = "Pc  " + Klein(SystemInfo.deviceName);

        float y = PcIcoon + 10f, laatsteRail = y;

        // Beamers (één per wand, met een kabel)
        rij.Clear();
        foreach (int w in Volgorde)
            rij.Add(new Item { icoon = "beamer", label = "Wand " + w, stand = BeamerAan(w) ? Stand.Aan : Stand.Uit });
        y = TekenRij(y, breed, stam, ref laatsteRail);

        // SteamVR: base stations, tracker en controllers (draadloos)
        rij.Clear();
        bool steam = Tracker.SteamVRVerbonden;
        int bs = steam ? Tracker.AantalBaseStations : 0;
        for (int i = 0; i < Mathf.Max(2, bs); i++)
            rij.Add(new Item { icoon = "basestation", label = "Base " + (i + 1), stand = i < bs ? Stand.Aan : Stand.Uit, draadloos = true });
        Stand tracker = !steam ? Stand.Uit : !Tracker.Gevonden ? Stand.Uit : Tracker.Gekalibreerd ? Stand.Aan : Stand.Half;
        rij.Add(new Item { icoon = "tracker", label = "Tracker", stand = tracker, draadloos = true });
        rij.Add(ControllerItem(Tracker.Links, "Links", true));
        rij.Add(ControllerItem(Tracker.Rechts, "Rechts", false));
        y = TekenRij(y, breed, stam, ref laatsteRail);

        // Toetsenborden, knoppenkasten en NFC-lezers (USB of Bluetooth)
        foreach (var a in Apparaten.Lijst)
        {
            var g = gezien.Find(x => x.id == a.Id);
            if (g == null) gezien.Add(g = new Gezien { id = a.Id });
            g.naam = a.Naam;
            g.bluetooth = a.Id.StartsWith("Bluetooth");
        }
        rij.Clear();
        foreach (var g in gezien)
        {
            bool verbonden = false;
            foreach (var a in Apparaten.Lijst) if (a.Id == g.id) { verbonden = true; break; }
            rij.Add(new Item
            {
                icoon = ApparaatIcoon(g.naam), label = g.naam, stand = verbonden ? Stand.Aan : Stand.Uit,
                draadloos = g.bluetooth, flits = verbonden && Apparaten.SecondenGeleden(g.id) < 0.6f
            });
        }
        if (rij.Count > 0) y = TekenRij(y, breed, stam, ref laatsteRail);

        // De stam: van de pc naar beneden, tot de laatste rij
        Lijn(stam, PcIcoon + 2f, stam, laatsteRail + 1f, LijnAan, false);

        for (int i = knopenGebruikt; i < knopen.Count; i++) knopen[i].vak.gameObject.SetActive(false);
        for (int i = streepjesGebruikt; i < streepjes.Count; i++) streepjes[i].gameObject.SetActive(false);
        return y;
    }

    static Item ControllerItem(Tracker.Controller c, string kant, bool links)
    {
        var it = new Item { icoon = "knuckles", label = kant, draadloos = true, spiegel = links };
        it.stand = !Tracker.SteamVRVerbonden || !c.Verbonden ? Stand.Uit : c.Gevonden ? Stand.Aan : Stand.Half;
        if (it.stand != Stand.Uit && c.Batterij >= 0) it.label += " " + Mathf.RoundToInt(c.Batterij * 100) + "%";
        return it;
    }

    static bool BeamerAan(int wand)
    {
        if (!Modus.Beamers) return false;
        int d = WandIndeling.DisplayVanWand(wand);
        return d >= 0 && d < Display.displays.Length && Display.displays[d].active;
    }

    static string ApparaatIcoon(string naam)
    {
        string n = (naam ?? "").ToLowerInvariant();
        if (n.Contains("nfc")) return "nfc";
        if (n.Contains("receiver") || n.Contains("ontvanger") || n.Contains("dongle")) return "usb";
        return "toetsenbord";
    }

    // Eén rij apparaten (zo nodig over meer regels): een rail vanaf de stam, met een lijntje naar elk icoon.
    float TekenRij(float y, float breed, float stam, ref float laatsteRail)
    {
        int perRegel = Mathf.Max(1, Mathf.FloorToInt((breed - EersteX + Stap - LabelBreed) / Stap));
        for (int start = 0; start < rij.Count; start += perRegel)
        {
            int eind = Mathf.Min(rij.Count, start + perRegel);
            float rail = y + 4f, icoonY = y + 20f;
            bool railAan = false, railDraadloos = true;
            for (int i = start; i < eind; i++) { railAan |= rij[i].stand != Stand.Uit; railDraadloos &= rij[i].draadloos; }
            float laatsteX = EersteX + (eind - 1 - start) * Stap + Icoon / 2f;
            Lijn(stam, rail, laatsteX + 1f, rail, railAan ? LijnAan : LijnUit, railDraadloos);
            laatsteRail = rail;

            for (int i = start; i < eind; i++)
            {
                var it = rij[i];
                float x = EersteX + (i - start) * Stap;
                float midden = x + Icoon / 2f;
                Lijn(midden, rail, midden, icoonY - 2f, it.stand != Stand.Uit ? LijnAan : LijnUit, it.draadloos);

                var k = NieuweKnoop();
                Plaats(k.vak, midden - LabelBreed / 2f, icoonY, LabelBreed, Icoon + 18f);
                Plaats(k.icoon.rectTransform, (LabelBreed - Icoon) / 2f, 0f, Icoon, Icoon);
                k.icoon.texture = IcoonTex(it.icoon);
                k.icoon.color = it.stand == Stand.Aan ? IcoonAan : it.stand == Stand.Half ? IcoonHalf : IcoonUit;
                k.icoon.uvRect = it.spiegel ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1);
                Plaats(k.label.rectTransform, 0f, Icoon + 2f, LabelBreed, 16f);
                k.label.text = it.label;
                k.label.color = it.flits ? LabelFlits : it.stand == Stand.Uit ? LabelUit : LabelAan;

                // Bluetooth: een klein logo naast het lijntje
                bool bt = it.draadloos && it.icoon != "basestation" && it.icoon != "tracker" && it.icoon != "knuckles";
                k.badge.gameObject.SetActive(bt);
                if (bt)
                {
                    k.badge.texture = IcoonTex("bluetooth");
                    k.badge.color = k.icoon.color;
                    Plaats(k.badge.rectTransform, LabelBreed / 2f + 3f, -15f, 11f, 11f);
                }
            }
            y += RijHoog;
        }
        return y;
    }

    Knoop NieuweKnoop()
    {
        if (knopenGebruikt == knopen.Count)
        {
            var go = new GameObject("Apparaat", typeof(RectTransform));
            go.transform.SetParent(diagram, false);
            var k = new Knoop { vak = (RectTransform)go.transform };
            k.icoon = Plaatje(k.vak, "Icoon");
            k.badge = Plaatje(k.vak, "Bluetooth");
            k.label = Tekst(k.vak, "", 12, false, LabelAan, TextAlignmentOptions.Top);
            k.label.textWrappingMode = TextWrappingModes.NoWrap;
            knopen.Add(k);
        }
        var knoop = knopen[knopenGebruikt++];
        knoop.vak.gameObject.SetActive(true);
        return knoop;
    }

    static RawImage Plaatje(Transform ouder, string naam)
    {
        var go = new GameObject(naam, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(ouder, false);
        var r = go.GetComponent<RawImage>();
        r.raycastTarget = false;
        return r;
    }

    // Een rechte lijn (horizontaal of verticaal), doorgetrokken of gestippeld
    void Lijn(float x1, float y1, float x2, float y2, Color kleur, bool gestippeld)
    {
        const float dik = 2f, streep = 5f, gat = 4f;
        bool horizontaal = Mathf.Abs(y2 - y1) < 0.01f;
        float van = horizontaal ? Mathf.Min(x1, x2) : Mathf.Min(y1, y2);
        float tot = horizontaal ? Mathf.Max(x1, x2) : Mathf.Max(y1, y2);
        float stap = gestippeld ? streep + gat : tot - van;
        for (float p = van; p < tot - 0.5f; p += Mathf.Max(1f, stap))
        {
            float lengte = Mathf.Min(gestippeld ? streep : tot - van, tot - p);
            var s = NieuwStreepje();
            s.color = kleur;
            if (horizontaal) Plaats(s.rectTransform, p, y1 - dik / 2f, lengte, dik);
            else Plaats(s.rectTransform, x1 - dik / 2f, p, dik, lengte);
        }
    }

    Image NieuwStreepje()
    {
        if (streepjesGebruikt == streepjes.Count)
        {
            var go = new GameObject("Lijn", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(diagram, false);
            go.transform.SetAsFirstSibling();   // lijnen achter de iconen
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            streepjes.Add(img);
        }
        var s = streepjes[streepjesGebruikt++];
        s.gameObject.SetActive(true);
        return s;
    }

    Texture2D IcoonTex(string naam)
    {
        if (!iconen.TryGetValue(naam, out var t))
        {
            t = Resources.Load<Texture2D>("Iconen/" + naam);
            if (t == null) Melding.Waarschuwing("Bedienscherm", "Icoon niet gevonden: Assets/Systeem/Resources/Iconen/" + naam + ".png");
            iconen[naam] = t;
        }
        return t;
    }

    // Plaats in het diagram, gemeten vanaf linksboven (y naar beneden)
    static void Plaats(RectTransform rt, float x, float y, float breed, float hoog)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(breed, hoog);
    }
}
