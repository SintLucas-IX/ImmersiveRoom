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
/// Zonder SteamVR, zonder tracker of zonder base stations is Gevonden gewoon false: de productie loopt door.
///
/// Kalibreren (F7, eenmalig per ruimte): leg de tracker plat op de vloer in drie hoeken en druk telkens op F7.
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

    const Key KalibratieToets = Key.F7;
    const float OpnieuwProberen = 5f;       // seconden tussen pogingen om SteamVR te vinden
    const float HoekMarge = 0.035f;         // midden van de tracker (Ø 7 cm) tot de muren als hij in de hoek ligt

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
        public string ingesteldOp;
        public string pc;
    }

    // ---------- SteamVR ----------

    bool verbonden;
    float volgendePoging;
    IntPtr systeem;                      // functietabel van IVRSystem
    PoseFunctie leesPoses;
    KlasseFunctie leesKlasse;
    TekstFunctie leesTekst;
    EventFunctie volgendEvent;
    readonly Pose[] poses = new Pose[64];
    int trackerIndex = -1;
    float trackerZoeken;
    string serienummer = "";

    // ---------- Kalibreren ----------

    static readonly string[] HoekNaam = { "hoek wand 1 / wand 2 (nulpunt)", "hoek wand 4 / wand 1", "hoek wand 2 / wand 3" };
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
            catch (Exception e) { Debug.LogWarning("[Tracker] " + e.Message); Verbreek("fout bij het uitlezen"); }
        }
        else Gevonden = false;

        var kb = Keyboard.current;
        if (kb != null && kb[KalibratieToets].wasPressedThisFrame) KalibratieToetsIngedrukt();
        if (kalibratieStap >= 0 && kb != null && kb[Key.Escape].wasPressedThisFrame) { kalibratieStap = -1; Meld("Tracker kalibreren gestopt.", 4f); }
        if (kalibratieStap >= 0 && aantal > 0) Meet();

        Bedienscherm.ExtraTekst = Tekst();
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
            leesTekst = Functie<TekstFunctie>(28);
            volgendEvent = Functie<EventFunctie>(30);
            verbonden = true;
            trackerIndex = -1; trackerZoeken = 0f;
            Status = "SteamVR gevonden, tracker zoeken...";
            Debug.Log("[Tracker] Verbonden met SteamVR.");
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
            Debug.Log("[Tracker] Losgekoppeld van SteamVR: " + reden);
        }
        verbonden = false; Gevonden = false; systeem = IntPtr.Zero;
        Status = reden;
        volgendePoging = Time.unscaledTime + OpnieuwProberen;
    }

    void Lees()
    {
        // SteamVR sluit af: loslaten, anders wacht SteamVR op ons (later opnieuw proberen)
        var ev = new VrEvent();
        uint grootte = (uint)Marshal.SizeOf<VrEvent>();
        while (volgendEvent(ref ev, grootte))
            if (ev.type == 700 /* VREvent_Quit */) { Verbreek("SteamVR is afgesloten"); return; }

        // Ruwe posities (zonder SteamVR-kamerinstelling): de kalibratie hieronder bepaalt waar de ruimte ligt
        leesPoses(2 /* RawAndUncalibrated */, 0f, poses, (uint)poses.Length);

        if (trackerIndex < 0 || Time.unscaledTime >= trackerZoeken)
        {
            trackerZoeken = Time.unscaledTime + 1f;
            int gevonden = -1;
            for (int i = 0; i < poses.Length && gevonden < 0; i++)
                if (poses[i].verbonden != 0 && leesKlasse((uint)i) == 3 /* GenericTracker */) gevonden = i;
            if (gevonden != trackerIndex)
            {
                trackerIndex = gevonden;
                serienummer = gevonden >= 0 ? Eigenschap((uint)gevonden, 1002 /* SerialNumber */) : "";
                if (gevonden >= 0) Debug.Log("[Tracker] Tracker gevonden: " + serienummer);
            }
        }

        if (trackerIndex < 0) { Gevonden = false; Status = "SteamVR draait, geen tracker (aan? dongle?)"; return; }
        var p = poses[trackerIndex];
        if (p.geldig == 0 || p.verbonden == 0) { Gevonden = false; Status = "tracker " + serienummer + " ziet de base stations niet"; return; }

        Omzetten(p.matrix, out ruwePositie, out ruweRotatie);
        Gevonden = true;
        Status = "gevonden (" + serienummer + ")";
        if (kalibratie != null)
        {
            VanafHoek = NaarHoek(ruwePositie);
            var hoek = WandKalibratie.HoekPlek(0);   // hoek wand 1 / wand 2 vanaf de kijker (x naar wand 2, z naar wand 1)
            Positie = new Vector3(hoek.x - VanafHoek.x, VanafHoek.y, hoek.y - VanafHoek.z);
            var naarWereld = Quaternion.Inverse(Quaternion.LookRotation(-kalibratie.langsWand2, kalibratie.omhoog));
            Rotatie = naarWereld * ruweRotatie;
        }
        else
        {
            VanafHoek = ruwePositie; Positie = ruwePositie; Rotatie = ruweRotatie;
        }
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
        if (!Gevonden) { Meld("Tracker kalibreren kan niet: " + Status + ".", 5f); return; }
        if (aantal > 0) return;   // nog aan het meten
        if (kalibratieStap < 0) { kalibratieStap = 0; return; }
        // Een seconde lang meten en het gemiddelde nemen (de tracker ligt stil)
        som = Vector3.zero; aantal = 1; meetTot = Time.unscaledTime + 1f;
    }

    void Meet()
    {
        if (!Gevonden) { aantal = 0; Meld("Tracker kwijt tijdens het meten: probeer opnieuw (F7).", 5f); return; }
        som += ruwePositie; aantal++;
        if (Time.unscaledTime < meetTot) return;
        gemeten[kalibratieStap] = som / (aantal - 1);
        aantal = 0;
        kalibratieStap++;
        if (kalibratieStap < 3) return;
        kalibratieStap = -1;
        string fout;
        var k = Bereken(gemeten[0], gemeten[1], gemeten[2], out fout);
        if (k == null) { Meld("Tracker kalibreren mislukt: " + fout + " Opnieuw: F7.", 8f); return; }
        k.tracker = serienummer;
        k.ingesteldOp = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        k.pc = Environment.MachineName;
        kalibratie = k;
        Bewaar();
        Meld("Tracker gekalibreerd. Gemeten: wand 1 = " + k.gemetenWand1.ToString("0.00") + " m, wand 2 = " + k.gemetenWand2.ToString("0.00") + " m.", 10f);
    }

    /// <summary>Uit drie hoekpunten op de vloer: het nulpunt, de richtingen en de maten van de ruimte.</summary>
    static Kalibratie Bereken(Vector3 hoek12, Vector3 hoek41, Vector3 hoek23, out string fout)
    {
        fout = "";
        Vector3 langs1 = hoek41 - hoek12, langs2 = hoek23 - hoek12;
        if (langs1.magnitude < 1f || langs2.magnitude < 1f) { fout = "de hoeken liggen te dicht bij elkaar."; return null; }
        var omhoog = Vector3.Cross(langs2, langs1).normalized;   // loodrecht op de vloer
        if (omhoog.y < 0.8f) { fout = "de vloer staat scheef of de hoeken zijn in de verkeerde volgorde gemeten."; return null; }
        float hoekTussen = Vector3.Angle(langs1, langs2);
        if (Mathf.Abs(hoekTussen - 90f) > 10f) { fout = "de wanden staan niet haaks (" + hoekTussen.ToString("0") + " graden)."; return null; }

        var a = langs1.normalized;
        var b = Vector3.Cross(a, omhoog).normalized;   // langs wand 2, precies haaks op wand 1
        // De tracker ligt met zijn midden een stukje van de muren: dat stukje terugrekenen
        return new Kalibratie
        {
            hoek = hoek12 - a * HoekMarge - b * HoekMarge,
            langsWand1 = a, omhoog = omhoog, langsWand2 = b,
            gemetenWand1 = Vector3.Dot(langs1, a) + 2 * HoekMarge,
            gemetenWand2 = Vector3.Dot(langs2, b) + 2 * HoekMarge,
        };
    }

    void Laad()
    {
        try
        {
            if (!File.Exists(Pad)) return;
            var k = JsonUtility.FromJson<Kalibratie>(File.ReadAllText(Pad));
            if (k == null || k.omhoog.sqrMagnitude < 0.5f) return;
            kalibratie = k;
            Debug.Log("[Tracker] Kalibratie geladen (" + k.ingesteldOp + ", " + k.pc + ").");
        }
        catch (Exception e) { Debug.LogWarning("[Tracker] Kalibratie niet te lezen: " + e.Message); }
    }

    void Bewaar()
    {
        try
        {
            Directory.CreateDirectory(Map);
            File.WriteAllText(Pad, JsonUtility.ToJson(kalibratie, true));
            Debug.Log("[Tracker] Kalibratie bewaard in " + Pad);
        }
        catch (Exception e) { Meld("Kalibratie niet bewaard: " + e.Message, 8f); }
    }

    void Meld(string s, float duur) { melding = s; meldingTot = Time.unscaledTime + duur; Debug.Log("[Tracker] " + s); }

    string Tekst()
    {
        var sb = new StringBuilder();
        sb.Append("<b>Tracker:</b> ");
        if (!Gevonden) sb.Append("niet gevonden <color=#999999>(" + Status + ")</color>");
        else if (kalibratie == null) sb.Append("<color=#7CFC00>gevonden</color>, nog niet gekalibreerd: druk F7");
        else sb.Append("<color=#7CFC00>gevonden</color>\n  " + VanafHoek.z.ToString("0.00") + " m van wand 1, " + VanafHoek.x.ToString("0.00") +
                       " m van wand 2, hoogte " + VanafHoek.y.ToString("0.00") + " m");
        if (kalibratieStap >= 0)
        {
            sb.Append("\n\n<color=#FFD700><b>Tracker kalibreren (" + (kalibratieStap + 1) + " van 3)</b>\nLeg de tracker plat op de vloer in de\n" +
                      HoekNaam[kalibratieStap] + ", tegen beide muren,\nen druk op F7." + (aantal > 0 ? "  Meten..." : "") + "\nEsc = stoppen</color>");
        }
        if (Time.unscaledTime < meldingTot) sb.Append("\n\n<color=#FFD700>" + melding + "</color>");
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
        public ulong d0, d1, d2, d3;
    }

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
