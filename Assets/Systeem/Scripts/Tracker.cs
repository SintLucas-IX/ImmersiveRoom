using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Vive Tracker (aan de hoofdband van de bezoeker) uitlezen via SteamVR, zonder bril en zonder XR-plugin.
/// Staat vanzelf in elke scene (net als het bedienscherm). Op het bedienscherm zie je of de tracker gevonden is, en waar hij is.
///
/// Gebruik in je eigen script:
///   if (Tracker.Gevonden) { Vector3 plek = Tracker.Positie; ... }
///   Tracker.Positie     plek in de 3D-wereld (zoals de wandcamera's: x naar wand 2, z naar wand 1, y omhoog, vloer = 0)
///   Tracker.VanafHoek   meter vanaf de hoek wand 1 / wand 2 op de vloer: x = afstand tot wand 2, y = hoogte, z = afstand tot wand 1
///   Tracker.Rotatie     draaiing van de tracker
///   Tracker.Links / Tracker.Rechts   de controllers (bv. Valve Index): .Gevonden, .Positie, .VanafHoek, .Rotatie
///   Tracker.KnopIngedrukt   gaat af bij knop A of B op een controller (in ProductieStates: kies een 'Knop' bij een toetsactie)
/// Zonder SteamVR, zonder tracker of zonder base stations is Gevonden gewoon false: de productie loopt door.
///
/// Kalibreren (F7, eenmalig per ruimte): leg de tracker plat op de vloer in hoek 4/1, hoek 2/3 en halverwege wand 2, telkens F7.
/// Bewaard in C:\Users\Public\ImmersiveRoom\trackerkalibratie.json. Levert ook de gemeten maten van de ruimte op.
/// Zonder kalibratie is Gevonden wel true, maar zijn Positie en VanafHoek niet betrouwbaar (Gekalibreerd = false).
/// </summary>
public class Tracker : MonoBehaviour
{
    /// <summary>Waar als SteamVR draait en een tracker op dit moment gevolgd wordt.</summary>
    public static bool Gevonden { get; private set; }

    /// <summary>Waar als de tracker in deze ruimte is gekalibreerd (F7).</summary>
    public static bool Gekalibreerd => kalibratie != null;

    /// <summary>Plek van de tracker in de 3D-wereld (meter): x naar wand 2, z naar wand 1, y omhoog, vloer = 0.</summary>
    public static Vector3 Positie { get; private set; }

    /// <summary>Plek vanaf de hoek wand 1 / wand 2 op de vloer (meter): x = afstand tot wand 2, y = hoogte, z = afstand tot wand 1.</summary>
    public static Vector3 VanafHoek { get; private set; }

    /// <summary>Draaiing van de tracker in de 3D-wereld.</summary>
    public static Quaternion Rotatie { get; private set; } = Quaternion.identity;

    /// <summary>Korte status voor het bedienscherm, bv. "SteamVR draait niet".</summary>
    public static string Status { get; private set; } = "";

    /// <summary>Waar als de productie met SteamVR verbonden is (los van of er een tracker is).</summary>
    public static bool SteamVRVerbonden { get; private set; }

    /// <summary>Serienummer van de gevonden tracker (leeg = geen tracker).</summary>
    public static string Serienummer { get; private set; } = "";

    /// <summary>Aantal base stations dat SteamVR nu ziet.</summary>
    public static int AantalBaseStations { get; private set; }

    /// <summary>Seconden vooruit voorspellen (Hoofdtracking zet dit; 0 = de plek van nu).</summary>
    public static float Vooruit { get; set; }

    const Key KalibratieToets = Key.F7;
    const float OpnieuwProberen = 5f;       // seconden tussen pogingen om SteamVR te vinden
    const float MeetDuur = 1f;              // seconden meten (gemiddelde) per hoek
    const float MeetGeduld = 10f;           // zo lang mag de tracker tijdens het meten kwijt zijn (bv. net neergelegd)

    // SteamVR geeft het midden van de onderkant van de tracker (de schroefdraad). Ligt hij plat in de hoek, dan zit dat punt
    // een straal van beide muren af. Vive Tracker (2017/2018): Ø 10 cm. Vive Tracker 3.0: ± 7,5 cm.
    float Straal => model.Contains("3_0") ? 0.0375f : 0.05f;
    string model = "";

    static Kalibratie kalibratie;
    static string Map => Path.Combine(Environment.GetEnvironmentVariable("PUBLIC") ?? Application.persistentDataPath, "ImmersiveRoom");
    static string Pad => Path.Combine(Map, "trackerkalibratie.json");

    [Serializable]
    class Kalibratie
    {
        public Vector3 hoek;       // hoek wand 1 / wand 2 (SteamVR-ruimte, Unity-assen)
        public Vector3 langsWand1; // eenheidsvector van die hoek langs wand 1 (naar wand 4)
        public Vector3 omhoog;     // eenheidsvector loodrecht op de vloer
        public Vector3 langsWand2; // eenheidsvector van die hoek langs wand 2 (naar wand 3)
        public float gemetenWand1; // gemeten breedte van wand 1 (meter)
        public float gemetenWand2; // gemeten breedte van wand 2 (meter)
        public string tracker;     // serienummer van de tracker bij het kalibreren
        public string model;       // soort tracker (SteamVR-rendermodel)
        public float straal;       // afstand midden tracker tot de muren in de hoek (meter)
        public string ingesteldOp;
        public string pc;
    }

    // ---------- SteamVR ----------

    bool verbonden;
    float volgendePoging;
    IntPtr systeem;                      // functietabel van IVRSystem
    PoseFunctie leesPoses;
    KlasseFunctie leesKlasse;
    KlasseFunctie leesRol;               // GetControllerRoleForTrackedDeviceIndex: zelfde vorm (apparaat in, getal uit)
    TekstFunctie leesTekst;
    EventFunctie volgendEvent;
    KnopFunctie leesKnoppen;
    GetalFunctie leesGetal;              // GetFloatTrackedDeviceProperty (bv. batterij)
    readonly Pose[] poses = new Pose[64];
    int trackerIndex = -1;
    float trackerZoeken;
    string serienummer = "";

    // ---------- Kalibreren ----------

    // Niet in de hoek wand 1 / wand 2 (het nulpunt): daarboven hangt een base station, dat niet recht naar beneden kijkt.
    // Het nulpunt wordt uitgerekend uit deze drie plekken.
    static readonly string[] HoekNaam =
    {
        "hoek wand 4 / wand 1, tegen beide muren",
        "hoek wand 2 / wand 3, tegen beide muren",
        "midden van wand 2 (ongeveer halverwege), tegen de muur",
    };
    int kalibratieStap = -1;             // -1 = niet bezig
    readonly Vector3[] gemeten = new Vector3[3];
    Vector3 som; int aantal; float meetTot;
    string melding = ""; float meldingTot;

    Vector3 ruwePositie;
    Quaternion ruweRotatie = Quaternion.identity;

    void Awake()
    {
        Laad();
        Status = "zoeken...";
    }

    void Update()
    {
        if (!verbonden && Time.unscaledTime >= volgendePoging)
        {
            volgendePoging = Time.unscaledTime + OpnieuwProberen;
            Verbind();
        }
        if (verbonden)
        {
            try { Lees(); }
            catch (Exception e) { Melding.Waarschuwing("Tracker", e.Message); Verbreek("fout bij het uitlezen"); }
        }
        else Gevonden = false;

        var kb = Keyboard.current;
        if (kb != null && kb[KalibratieToets].wasPressedThisFrame) KalibratieToetsIngedrukt();
        if (kalibratieStap >= 0 && kb != null && kb[Key.Escape].wasPressedThisFrame) { kalibratieStap = -1; Meld("Tracker kalibreren gestopt.", 4f); }
        if (kalibratieStap >= 0 && aantal > 0) Meet();

        Bedienscherm.ExtraTekst = MeldingTekst();
    }

    void Verbind()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            if (!OpenVR.VR_IsRuntimeInstalled()) { Status = "SteamVR is niet geïnstalleerd"; return; }
            var fout = 0;
            OpenVR.VR_InitInternal2(ref fout, 3 /* Background: start SteamVR niet zelf */, "");
            if (fout != 0)
            {
                Status = fout == 121 ? "SteamVR draait niet"
                       : fout == 108 || fout == 109 ? "SteamVR wil een bril: zet requireHmd uit (zie README)"
                       : "SteamVR geeft fout " + fout;
                return;
            }
            systeem = OpenVR.VR_GetGenericInterface("FnTable:IVRSystem_019", ref fout);
            if (systeem == IntPtr.Zero || fout != 0) { OpenVR.VR_ShutdownInternal(); Status = "SteamVR geeft fout " + fout; return; }
            leesPoses = Functie<PoseFunctie>(11);
            leesKlasse = Functie<KlasseFunctie>(20);
            leesRol = Functie<KlasseFunctie>(19);
            leesTekst = Functie<TekstFunctie>(28);
            volgendEvent = Functie<EventFunctie>(30);
            leesKnoppen = Functie<KnopFunctie>(34);   // GetControllerState
            leesGetal = Functie<GetalFunctie>(23);    // GetFloatTrackedDeviceProperty
            verbonden = true;
            SteamVRVerbonden = true;
            trackerIndex = -1; trackerZoeken = 0f;
            Status = "SteamVR gevonden, tracker zoeken...";
            Melding.Info("Tracker", "Verbonden met SteamVR.");
        }
        catch (DllNotFoundException) { Status = "openvr_api.dll ontbreekt"; volgendePoging = float.MaxValue; }
        catch (EntryPointNotFoundException) { Status = "openvr_api.dll is te oud"; volgendePoging = float.MaxValue; }
        catch (Exception e) { Status = "fout: " + e.Message; }
#else
        Status = "alleen op Windows";
        volgendePoging = float.MaxValue;
#endif
    }

    T Functie<T>(int nummer) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(systeem, nummer * IntPtr.Size));

    void Verbreek(string reden)
    {
        if (verbonden)
        {
            try { OpenVR.VR_ShutdownInternal(); } catch { }
            Melding.Info("Tracker", "Losgekoppeld van SteamVR: " + reden);
        }
        verbonden = false; Gevonden = false; systeem = IntPtr.Zero;
        SteamVRVerbonden = false; Serienummer = ""; AantalBaseStations = 0;
        LeegControllers();
        Status = reden;
        volgendePoging = Time.unscaledTime + OpnieuwProberen;
    }

    void Lees()
    {
        // SteamVR sluit af: loslaten, anders wacht SteamVR op ons (later opnieuw proberen)
        var ev = new VrEvent();
        uint grootte = (uint)Marshal.SizeOf<VrEvent>();
        while (volgendEvent(ref ev, grootte))
        {
            if (ev.type == 700 /* VREvent_Quit */)
            {
                // Meteen loslaten: anders schiet SteamVR na 5 seconden de hele productie af. Daarna niet te snel opnieuw verbinden.
                Verbreek("SteamVR is afgesloten");
                volgendePoging = Time.unscaledTime + 15f;
                return;
            }
            // Knop op een controller: het nummer van de knop staat in de eerste 4 bytes van de gegevens
            if (ev.type == 200 /* VREvent_ButtonPress */ || ev.type == 201 /* VREvent_ButtonUnpress */)
            {
                var c = ev.apparaat == Links.index ? Links : ev.apparaat == Rechts.index ? Rechts : null;
                int knop = (int)(ev.d0 & 0xFFFFFFFF);
                if (c != null && ev.type == 200) KnopNeer(c, knop, true);
                else if (c != null) KnopLos(c, knop);
            }
        }

        // Ruwe posities (zonder SteamVR-kamerinstelling): de kalibratie hieronder bepaalt waar de ruimte ligt
        leesPoses(2 /* RawAndUncalibrated */, Vooruit, poses, (uint)poses.Length);

        bool zoeken = Time.unscaledTime >= trackerZoeken;
        LeesControllers(zoeken);

        if (trackerIndex < 0 || zoeken)
        {
            trackerZoeken = Time.unscaledTime + 1f;
            int gevonden = -1;
            for (int i = 0; i < poses.Length && gevonden < 0; i++)
                if (poses[i].verbonden != 0 && leesKlasse((uint)i) == 3 /* GenericTracker */) gevonden = i;
            int bs = 0;
            for (int i = 0; i < poses.Length; i++)
                if (poses[i].verbonden != 0 && leesKlasse((uint)i) == 4 /* TrackingReference = base station */) bs++;
            AantalBaseStations = bs;
            if (gevonden != trackerIndex)
            {
                trackerIndex = gevonden;
                serienummer = gevonden >= 0 ? Eigenschap((uint)gevonden, 1002 /* SerialNumber */) : "";
                Serienummer = serienummer;
                model = gevonden >= 0 ? Eigenschap((uint)gevonden, 1003 /* RenderModelName */) : "";
                if (gevonden >= 0) Melding.Info("Tracker", "Tracker gevonden: " + serienummer + " (" + model + ", straal " + Straal + " m)");
            }
        }

        if (trackerIndex < 0) { Gevonden = false; Status = "SteamVR draait, geen tracker (aan? dongle?)"; return; }
        var p = poses[trackerIndex];
        if (p.geldig == 0 || p.verbonden == 0) { Gevonden = false; Status = "tracker " + serienummer + " ziet de base stations niet"; return; }

        Omzetten(p.matrix, out ruwePositie, out ruweRotatie);
        Gevonden = true;
        Status = "gevonden (" + serienummer + ")";
        NaarWereld(ruwePositie, ruweRotatie, out var vanafHoek, out var positie, out var rotatie);
        VanafHoek = vanafHoek; Positie = positie; Rotatie = rotatie;
    }

    // Ruwe SteamVR-pose naar de ruimte (na kalibratie); zonder kalibratie de ruwe waarden
    static void NaarWereld(Vector3 ruw, Quaternion ruwRot, out Vector3 vanafHoek, out Vector3 positie, out Quaternion rotatie)
    {
        if (kalibratie == null) { vanafHoek = ruw; positie = ruw; rotatie = ruwRot; return; }
        vanafHoek = NaarHoek(ruw);
        var hoek = WandKalibratie.HoekPlek(0);   // hoek wand 1 / wand 2 vanaf de kijker (x naar wand 2, z naar wand 1)
        positie = new Vector3(hoek.x - vanafHoek.x, vanafHoek.y, hoek.y - vanafHoek.z);
        rotatie = Quaternion.Inverse(Quaternion.LookRotation(-kalibratie.langsWand2, kalibratie.omhoog)) * ruwRot;
    }

    // ---------- Controllers (bv. Valve Index) ----------

    /// <summary>Een controller in de hand van de bezoeker (0 = links, 1 = rechts).</summary>
    public class Controller
    {
        public bool Gevonden;           // aan, gekoppeld en gevolgd door de base stations
        public bool Verbonden;          // aan en gekoppeld (maar misschien niet zichtbaar voor de base stations)
        public Vector3 Positie;         // in de 3D-wereld, net als Tracker.Positie
        public Vector3 VanafHoek;       // meter vanaf de hoek wand 1 / wand 2, net als Tracker.VanafHoek
        public Quaternion Rotatie = Quaternion.identity;
        public string Naam = "";        // soort controller, bv. "Knuckles" (Valve Index)
        public float Batterij = -1f;    // 0-1, of -1 als SteamVR het niet weet
        internal int index = -1;
        internal ulong neer;                            // knoppen die nu ingedrukt zijn (bit per knopnummer)
        internal readonly float[] gemeld = new float[64]; // wanneer elke knop voor het laatst is gemeld
    }

    /// <summary>Linker controller (bv. Valve Index). Gebruik: if (Tracker.Links.Gevonden) { var plek = Tracker.Links.Positie; }</summary>
    public static Controller Links { get; } = new Controller();
    /// <summary>Rechter controller.</summary>
    public static Controller Rechts { get; } = new Controller();

    void LeesControllers(bool zoeken)
    {
        if (zoeken)
        {
            Links.index = Rechts.index = -1;
            int los = -1;   // controller zonder links/rechts (dan krijgt hij de vrije hand)
            for (int i = 0; i < poses.Length; i++)
            {
                if (poses[i].verbonden == 0 || leesKlasse((uint)i) != 2 /* Controller */) continue;
                int rol = leesRol((uint)i);   // 1 = linkerhand, 2 = rechterhand
                if (rol == 1 && Links.index < 0) Links.index = i;
                else if (rol == 2 && Rechts.index < 0) Rechts.index = i;
                else if (los < 0) los = i;
            }
            if (los >= 0) { if (Links.index < 0) Links.index = los; else if (Rechts.index < 0) Rechts.index = los; }
            foreach (var c in new[] { Links, Rechts })
            {
                string naam = c.index >= 0 ? Eigenschap((uint)c.index, 1001 /* ModelNumber */) : "";
                if (naam != c.Naam && naam != "") Melding.Info("Tracker", "Controller " + (c == Links ? "links" : "rechts") + ": " + naam);
                c.Naam = naam;
            }
        }
        foreach (var c in new[] { Links, Rechts })
        {
            c.Verbonden = c.index >= 0 && poses[c.index].verbonden != 0;
            c.Gevonden = c.Verbonden && poses[c.index].geldig != 0;
            if (zoeken) c.Batterij = c.Verbonden ? Getal((uint)c.index, 1012 /* DeviceBatteryPercentage */) : -1f;
            LeesKnoppen(c);
            if (!c.Gevonden) continue;
            Omzetten(poses[c.index].matrix, out var ruw, out var ruwRot);
            NaarWereld(ruw, ruwRot, out c.VanafHoek, out c.Positie, out c.Rotatie);
        }
    }

    static void LeegControllers()
    {
        foreach (var c in new[] { Links, Rechts }) { c.Gevonden = c.Verbonden = false; c.index = -1; c.neer = 0; c.Batterij = -1f; }
    }

    // ---------- Knoppen op de controllers (A, B, trigger, grip) ----------

    /// <summary>
    /// Gaat af als de bezoeker op een knop van een controller drukt: (welke controller, letter).
    /// 'A' = knop A, 'B' = knop B, 'T' = trigger (wijsvinger), 'G' = grip (knijpen).
    /// ProductieStates gebruikt dit voor de knoppen in de Inspector. Eigen script: Tracker.KnopIngedrukt += MijnMethode;
    /// </summary>
    public static event Action<Controller, char> KnopIngedrukt;

    // Nummers van de knoppen bij SteamVR (oude invoer, zonder SteamVR Input). Valve Index: A = 7, B = 1 (menuknop),
    // grip = 2, trigger = 33 (as 1: "klik" als je hem helemaal indrukt).
    // Klopt het niet met jouw controllers? In de Console staat het nummer van elke knop die je indrukt.
    public static int KnopNummerA = 7;
    public static int KnopNummerB = 1;
    public static int KnopNummerGrip = 2;
    public static int KnopNummerTrigger = 33;

    /// <summary>De laatst ingedrukte knop, voor het bedienscherm (bv. "rechts A").</summary>
    public static string LaatsteKnop { get; private set; } = "";

    // SteamVR meldt een knop op twee manieren: als bericht (event) en in de status van de controller.
    // We lezen beide en voeren een knop maar één keer uit.
    void LeesKnoppen(Controller c)
    {
        if (c.index < 0 || leesKnoppen == null) { c.neer = 0; return; }
        var s = new KnopStatus();
        if (!leesKnoppen((uint)c.index, ref s, (uint)Marshal.SizeOf<KnopStatus>())) return;
        ulong nieuw = s.ingedrukt & ~c.neer;
        for (int knop = 0; knop < 64; knop++)
            if ((nieuw & (1UL << knop)) != 0) KnopNeer(c, knop, false);
        c.neer &= s.ingedrukt;   // losgelaten knoppen
    }

    void KnopNeer(Controller c, int knop, bool viaEvent)
    {
        if (knop < 0 || knop > 63) return;
        ulong bit = 1UL << knop;
        if ((c.neer & bit) != 0) return;   // al ingedrukt
        c.neer |= bit;
        if (viaEvent && Time.unscaledTime - c.gemeld[knop] < 0.25f) return;   // net al via de status gemeld
        c.gemeld[knop] = Time.unscaledTime;

        char letter = knop == KnopNummerA ? 'A' : knop == KnopNummerB ? 'B' : knop == KnopNummerTrigger ? 'T' : knop == KnopNummerGrip ? 'G' : '?';
        string hand = c == Links ? "links" : "rechts";
        LaatsteKnop = hand + " " + (letter != '?' ? KnopNaam(letter) + " (nr " + knop + ")" : "nr " + knop);
        Melding.Info("Tracker", "Knop " + LaatsteKnop);
        if (letter != '?') KnopIngedrukt?.Invoke(c, letter);
    }

    /// <summary>Naam van een knop voor het scherm: 'T' = "trigger", 'G' = "grip", anders de letter.</summary>
    public static string KnopNaam(char letter) => letter == 'T' ? "trigger" : letter == 'G' ? "grip" : letter.ToString();

    static void KnopLos(Controller c, int knop)
    {
        if (knop >= 0 && knop < 64) c.neer &= ~(1UL << knop);
    }

    float Getal(uint apparaat, int eigenschap)
    {
        if (leesGetal == null) return -1f;
        int fout = 0;
        float v = leesGetal(apparaat, eigenschap, ref fout);
        return fout == 0 && v >= 0f && v <= 1f ? v : -1f;
    }

    string Eigenschap(uint apparaat, int eigenschap)
    {
        var sb = new StringBuilder(128);
        int fout = 0;
        leesTekst(apparaat, eigenschap, sb, (uint)sb.Capacity, ref fout);
        return fout == 0 ? sb.ToString() : "?";
    }

    // OpenVR (rechtshandig, rij-matrix 3x4) naar Unity (linkshandig)
    static void Omzetten(Matrix34 m, out Vector3 positie, out Quaternion rotatie)
    {
        positie = new Vector3(m.m3, m.m7, -m.m11);
        var vooruit = new Vector3(-m.m2, -m.m6, m.m10);
        var boven = new Vector3(m.m1, m.m5, -m.m9);
        rotatie = vooruit.sqrMagnitude > 0 && boven.sqrMagnitude > 0 ? Quaternion.LookRotation(vooruit, boven) : Quaternion.identity;
    }

    // Ruwe SteamVR-positie naar meters vanaf de hoek wand 1 / wand 2
    static Vector3 NaarHoek(Vector3 ruw)
    {
        var d = ruw - kalibratie.hoek;
        return new Vector3(Vector3.Dot(d, kalibratie.langsWand1), Vector3.Dot(d, kalibratie.omhoog), Vector3.Dot(d, kalibratie.langsWand2));
    }

    // ---------- Kalibreren met F7 ----------

    void KalibratieToetsIngedrukt()
    {
        if (aantal > 0) return;   // nog aan het meten
        if (kalibratieStap < 0)
        {
            if (!verbonden || trackerIndex < 0) { Meld("Tracker kalibreren kan niet: " + Status + ".", 5f); return; }
            kalibratieStap = 0; return;
        }
        // Meten: alleen momenten waarop de tracker gevolgd wordt tellen mee; een seconde lang, gemiddelde (de tracker ligt stil).
        // Net neergelegd ziet hij de base stations soms even niet: dan wachten we (max. MeetGeduld seconden).
        som = Vector3.zero; aantal = 1; meetTot = Time.unscaledTime + MeetGeduld; goedeTijd = 0f;
    }

    float goedeTijd;   // seconden dat de tracker tijdens dit meten gevolgd werd

    void Meet()
    {
        if (!Gevonden)
        {
            if (Time.unscaledTime < meetTot) return;   // nog even wachten
            aantal = 0;
            Meld("Tracker ziet de base stations niet in deze hoek. Zie de tip hieronder; daarna opnieuw F7.", 10f);
            return;
        }
        som += ruwePositie; aantal++;
        goedeTijd += Time.unscaledDeltaTime;
        if (goedeTijd < MeetDuur) return;
        gemeten[kalibratieStap] = som / (aantal - 1);
        Melding.Info("Tracker", HoekNaam[kalibratieStap] + ": " + gemeten[kalibratieStap].ToString("F3") + " (" + (aantal - 1) + " metingen)");
        aantal = 0;
        kalibratieStap++;
        if (kalibratieStap < 3) return;
        kalibratieStap = -1;
        string fout;
        var k = Bereken(gemeten[0], gemeten[1], gemeten[2], Straal, out fout);
        if (k == null) { Meld("Tracker kalibreren mislukt: " + fout + " Opnieuw: F7.", 8f); return; }
        k.tracker = serienummer;
        k.model = model;
        k.straal = Straal;
        k.ingesteldOp = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        k.pc = Environment.MachineName;
        kalibratie = k;
        Bewaar();
        Meld("Tracker gekalibreerd. Gemeten: wand 1 = " + k.gemetenWand1.ToString("0.00") + " m, wand 2 = " + k.gemetenWand2.ToString("0.00") + " m.", 10f);
    }

    /// <summary>
    /// Uit drie plekken op de vloer (hoek 4/1, hoek 2/3, ergens tegen wand 2): het nulpunt (hoek 1/2), de richtingen en de maten.
    /// Het midden van de tracker ligt steeds een straal van de muur(en) af; dat rekenen we terug.
    /// </summary>
    static Kalibratie Bereken(Vector3 hoek41, Vector3 hoek23, Vector3 opWand2, float straal, out string fout)
    {
        fout = "";
        if ((hoek23 - hoek41).magnitude < 2f) { fout = "de twee hoeken liggen te dicht bij elkaar."; return null; }
        if ((hoek23 - opWand2).magnitude < 0.5f) { fout = "het punt op wand 2 ligt te dicht bij hoek 2/3: kies het midden van wand 2."; return null; }

        var omhoog = Vector3.Cross(hoek23 - hoek41, opWand2 - hoek41).normalized;   // loodrecht op de vloer
        if (omhoog.y < 0) omhoog = -omhoog;
        if (omhoog.y < 0.95f) { fout = "de drie plekken liggen niet vlak op de vloer, of het punt op wand 2 ligt niet tegen wand 2."; return null; }

        // Wand 2 loopt door het punt op wand 2 en hoek 2/3 (beide een straal van wand 2 af), richting wand 3
        var b = Vector3.ProjectOnPlane(hoek23 - opWand2, omhoog).normalized;
        var a = Vector3.Cross(omhoog, b).normalized;                                  // langs wand 1, van wand 2 naar wand 4
        if (Vector3.Dot(hoek41 - opWand2, a) < 0) { fout = "de plekken zijn in de verkeerde volgorde gemeten (eerst 4/1, dan 2/3, dan wand 2)."; return null; }

        // Het midden van de tracker als hij in de hoek 1/2 had gelegen: op de lijn van wand 2, even ver van wand 1 als hoek 4/1
        var nul = opWand2 + b * Vector3.Dot(hoek41 - opWand2, b);
        nul -= omhoog * Vector3.Dot(nul - hoek41, omhoog);                             // op de vloer

        var k = new Kalibratie
        {
            hoek = nul - a * straal - b * straal,
            langsWand1 = a, omhoog = omhoog, langsWand2 = b,
            gemetenWand1 = Vector3.Dot(hoek41 - nul, a) + 2 * straal,
            gemetenWand2 = Vector3.Dot(hoek23 - nul, b) + 2 * straal,
        };
        if (k.gemetenWand1 < 1.5f || k.gemetenWand1 > 10f || k.gemetenWand2 < 1.5f || k.gemetenWand2 > 10f)
        { fout = "de gemeten maten kloppen niet (wand 1 " + k.gemetenWand1.ToString("0.00") + " m, wand 2 " + k.gemetenWand2.ToString("0.00") + " m)."; return null; }
        return k;
    }

    void Laad()
    {
        try
        {
            if (!File.Exists(Pad)) return;
            var k = JsonUtility.FromJson<Kalibratie>(File.ReadAllText(Pad));
            if (k == null || k.omhoog.sqrMagnitude < 0.5f) return;
            kalibratie = k;
            Melding.Info("Tracker", "Kalibratie geladen (" + k.ingesteldOp + ", " + k.pc + ").");
        }
        catch (Exception e) { Melding.Waarschuwing("Tracker", "Kalibratie niet te lezen: " + e.Message); }
    }

    void Bewaar()
    {
        try
        {
            Directory.CreateDirectory(Map);
            File.WriteAllText(Pad, JsonUtility.ToJson(kalibratie, true));
            Melding.Info("Tracker", "Kalibratie bewaard in " + Pad);
        }
        catch (Exception e) { Meld("Kalibratie niet bewaard: " + e.Message, 8f); }
    }

    void Meld(string s, float duur) { melding = s; meldingTot = Time.unscaledTime + duur; Melding.Info("Tracker", s); }

    // Meldingen voor het regiescherm: de stappen van het inmeten (F7) en korte meldingen. De status van de tracker en de
    // controllers toont het regiescherm zelf (zie Bedienscherm).
    string MeldingTekst()
    {
        var sb = new StringBuilder();
        if (kalibratieStap >= 0)
        {
            sb.Append("<b>Tracker inmeten (" + (kalibratieStap + 1) + " van 3)</b>\nLeg de tracker plat op de vloer (lampje boven), in de " +
                      HoekNaam[kalibratieStap] + ", en druk op F7." +
                      (aantal > 0 ? (Gevonden ? "  Meten..." : "  Wachten tot de tracker de base stations ziet...") : "") +
                      "\nNu: " + (Gevonden ? "tracker wordt gevolgd" : "<color=#FF6060>tracker ziet de base stations niet</color>") +
                      "\nTip: sta niet tussen de tracker en de base stations.  Esc = stoppen");
        }
        if (Time.unscaledTime < meldingTot) sb.Append((sb.Length > 0 ? "\n" : "") + melding);
        return sb.ToString();
    }

    void OnDestroy()
    {
        Verbreek("gestopt");
        Gevonden = false;
        Bedienscherm.ExtraTekst = "";
    }

    // ---------- Minimale koppeling met openvr_api.dll (OpenVR, Valve, BSD-licentie) ----------

    [StructLayout(LayoutKind.Sequential)]
    struct Matrix34 { public float m0, m1, m2, m3, m4, m5, m6, m7, m8, m9, m10, m11; }

    [StructLayout(LayoutKind.Sequential)]
    struct Pose
    {
        public Matrix34 matrix;
        public float vx, vy, vz, ax, ay, az;   // snelheid en draaisnelheid
        public int resultaat;
        public byte geldig;
        public byte verbonden;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct VrEvent
    {
        public uint type, apparaat;
        public float leeftijd;
        public ulong d0, d1, d2, d3;   // IVRSystem_019 verwacht 48 bytes (gemeten 30-11-2026: 64 bytes geeft geen enkel bericht)
    }

    [StructLayout(LayoutKind.Sequential)]
    struct KnopStatus   // VRControllerState_t: 64 bytes
    {
        public uint pakket;
        public ulong ingedrukt, aangeraakt;   // bit per knopnummer
        public float x0, y0, x1, y1, x2, y2, x3, y3, x4, y4;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.I1)]
    delegate bool KnopFunctie(uint apparaat, ref KnopStatus status, uint grootte);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate float GetalFunctie(uint apparaat, int eigenschap, ref int fout);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void PoseFunctie(int universum, float vooruitSeconden, [In, Out] Pose[] poses, uint aantal);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int KlasseFunctie(uint apparaat);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate uint TekstFunctie(uint apparaat, int eigenschap, StringBuilder waarde, uint grootte, ref int fout);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.I1)]
    delegate bool EventFunctie(ref VrEvent ev, uint grootte);

    static class OpenVR
    {
        [DllImport("openvr_api", CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        public static extern bool VR_IsRuntimeInstalled();
        [DllImport("openvr_api", CallingConvention = CallingConvention.Cdecl)]
        public static extern uint VR_InitInternal2(ref int fout, int soort, [MarshalAs(UnmanagedType.LPStr)] string opstartInfo);
        [DllImport("openvr_api", CallingConvention = CallingConvention.Cdecl)]
        public static extern void VR_ShutdownInternal();
        [DllImport("openvr_api", CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr VR_GetGenericInterface([MarshalAs(UnmanagedType.LPStr)] string versie, ref int fout);
    }
}
