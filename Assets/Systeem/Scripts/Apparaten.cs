using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Welke toetsenborden er aan de pc hangen: gewone toetsenborden, een ESP32 of Arduino die zich als toetsenbord voordoet, een
/// USB-NFC-lezer, via USB of Bluetooth. Unity zelf voegt alle toetsenborden samen; Windows ziet ze los (Raw Input).
/// Staat vanzelf in elke scene; het regiescherm toont de lijst onder "Verbonden apparaten".
///
/// Eigen namen: in C:\Users\Public\ImmersiveRoom\apparaten.json komt elk apparaat dat ooit gezien is, met zijn vaste kenmerk (id).
/// Vul daar "naam" in (bv. "Knoppenkast" of "NFC-lezer"): het regiescherm toont dan die naam. Niet opnieuw bouwen nodig.
///
/// In de build ziet het regiescherm ook welk apparaat de laatste toets stuurde (bv. "B (Knoppenkast)"). In de Editor alleen de lijst.
/// Alleen op Windows; elders (of bij een fout) blijft de lijst leeg en loopt de productie gewoon door.
/// </summary>
public class Apparaten : MonoBehaviour
{
    public class Apparaat
    {
        public string Id = "";          // vast kenmerk: Bluetooth-adres, of VID/PID bij USB
        public string Naam = "";        // eigen naam uit apparaten.json, anders de naam van Windows
        public string WindowsNaam = ""; // naam die het apparaat zelf opgeeft (bv. "ESP32 Keyboard")
        internal readonly List<IntPtr> handles = new List<IntPtr>();
    }

    /// <summary>De toetsenborden die nu verbonden zijn.</summary>
    public static IReadOnlyList<Apparaat> Lijst => lijst;

    /// <summary>Hoeveel seconden geleden dit apparaat (Id) een toets stuurde. Heel groot = nog nooit (of niet te zien in de Editor).</summary>
    public static float SecondenGeleden(string id) =>
        laatstGebruikt.TryGetValue(id, out float t) ? Time.unscaledTime - t : float.MaxValue;

    static readonly Dictionary<string, float> laatstGebruikt = new Dictionary<string, float>();

    /// <summary>Waar als Windows de apparaten kan opsommen.</summary>
    public static bool Werkt { get; private set; }

    /// <summary>De laatste toets met het apparaat dat hem stuurde, bv. "B (Knoppenkast)". Leeg in de Editor.</summary>
    public static string LaatsteInvoer { get; private set; } = "";

    static List<Apparaat> lijst = new List<Apparaat>();
    static string Pad => Path.Combine(Environment.GetEnvironmentVariable("PUBLIC") ?? Application.persistentDataPath, "ImmersiveRoom", "apparaten.json");

    [Serializable] class Bestand { public List<Regel> apparaten = new List<Regel>(); }
    [Serializable] class Regel { public string id; public string naam; public string windowsNaam; }
    Bestand bestand = new Bestand();
    float volgendeKeer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartAutomatisch()
    {
        if (FindAnyObjectByType<Apparaten>() != null) return;
        var go = new GameObject("Apparaten (automatisch)");
        DontDestroyOnLoad(go);
        go.AddComponent<Apparaten>();
    }

    void Start()
    {
        Laad();
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        Meeluisteren();
#endif
    }

    void Update()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        // Toetsen die Windows binnen kreeg (in de build): het apparaat erbij zoeken
        while (true)
        {
            Invoer inv;
            lock (wachtrij) { if (wachtrij.Count == 0) break; inv = wachtrij.Dequeue(); }
            var a = lijst.Find(x => x.handles.Contains(inv.apparaat));
            LaatsteInvoer = ToetsNaam(inv.vkey) + " (" + (a != null ? a.Naam : inv.apparaat == IntPtr.Zero ? "software" : "onbekend") + ")";
            if (a != null) laatstGebruikt[a.Id] = Time.unscaledTime;
        }
        // Elke 2 seconden de lijst bijwerken (aansluiten en wegvallen)
        if (Time.unscaledTime < volgendeKeer) return;
        volgendeKeer = Time.unscaledTime + 2f;
        try { Opsommen(); Werkt = true; }
        catch (Exception e) { if (Werkt) Melding.Waarschuwing("Apparaten", e.Message); Werkt = false; lijst = new List<Apparaat>(); }
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    // ---------- Opsommen ----------

    void Opsommen()
    {
        uint aantal = 0, grootte = (uint)Marshal.SizeOf<RawInputDeviceList>();
        if (GetRawInputDeviceList(null, ref aantal, grootte) == unchecked((uint)-1)) throw new Exception("GetRawInputDeviceList mislukt");
        var ruw = new RawInputDeviceList[aantal];
        if (aantal > 0 && GetRawInputDeviceList(ruw, ref aantal, grootte) == unchecked((uint)-1)) throw new Exception("GetRawInputDeviceList mislukt");

        var nieuw = new List<Apparaat>();
        bool bewaren = false;
        for (int i = 0; i < aantal; i++)
        {
            if (ruw[i].type != 1 /* RIM_TYPEKEYBOARD */) continue;
            string pad = ApparaatPad(ruw[i].handle);
            if (pad == null || Virtueel(pad)) continue;
            var bestaand = lijst.Find(x => x.handles.Contains(ruw[i].handle));
            Apparaat a;
            if (bestaand != null) a = new Apparaat { Id = bestaand.Id, WindowsNaam = bestaand.WindowsNaam };
            else
            {
                HidGegevens(pad, out string product, out ushort vid, out ushort pid);
                a = new Apparaat { Id = MaakId(pad, vid, pid), WindowsNaam = product };
            }
            var zelfde = nieuw.Find(x => x.Id == a.Id);   // een toetsenbord heeft soms meer ingangen
            if (zelfde != null) { zelfde.handles.Add(ruw[i].handle); continue; }
            a.handles.Add(ruw[i].handle);
            var regel = bestand.apparaten.Find(r => r.id == a.Id);
            if (regel == null)
            {
                regel = new Regel { id = a.Id, naam = "", windowsNaam = a.WindowsNaam };
                bestand.apparaten.Add(regel);
                bewaren = true;
                Melding.Info("Apparaten", "Nieuw apparaat: " + a.Id + " (" + a.WindowsNaam + "). Eigen naam invullen in " + Pad);
            }
            a.Naam = !string.IsNullOrWhiteSpace(regel.naam) ? regel.naam : a.WindowsNaam != "" ? a.WindowsNaam : "Toetsenbord";
            nieuw.Add(a);
        }
        lijst = nieuw;
        if (bewaren) Bewaar();
    }

    static string ApparaatPad(IntPtr handle)
    {
        uint n = 0;
        GetRawInputDeviceInfoW(handle, 0x20000007 /* RIDI_DEVICENAME */, null, ref n);
        if (n == 0) return null;
        var sb = new StringBuilder((int)n + 1);
        if ((int)GetRawInputDeviceInfoW(handle, 0x20000007, sb, ref n) < 0) return null;
        return sb.ToString();
    }

    // Toetsenborden die geen echt apparaat zijn (extern bureaublad, stuurprogramma's)
    static bool Virtueel(string pad)
    {
        string p = pad.ToUpperInvariant();
        return p.Contains("ROOT#") || p.Contains("RDP_KBD") || p.Contains("TERMINPUT");
    }

    // Vast kenmerk: bij Bluetooth Low Energy het adres (zit in het pad), anders VID/PID (USB of Bluetooth)
    static string MaakId(string pad, ushort vid, ushort pid)
    {
        string p = pad.ToUpperInvariant();
        bool bt = p.Contains("{00001124-") || p.Contains("{00001812-") || p.Contains("BTH");
        var m = Regex.Match(p, @"_([0-9A-F]{12})(&COL|#)");
        if (bt && m.Success)
        {
            string mac = m.Groups[1].Value;
            return "Bluetooth " + string.Join(":", Regex.Split(mac, @"(?<=\G..)(?!$)"));
        }
        if (vid != 0 || pid != 0) return (bt ? "Bluetooth" : "USB") + " VID " + vid.ToString("X4") + " PID " + pid.ToString("X4");
        // Ingebouwd toetsenbord e.d.: het soort apparaat uit het pad, bv. "ACPI PNP0303"
        var delen = pad.TrimStart('\\', '?').Split('#');
        return delen.Length >= 2 ? delen[0] + " " + delen[1] : pad;
    }

    // Naam en VID/PID via de HID-ingang van hetzelfde apparaat (het toetsenbordpad zelf geeft die niet)
    static void HidGegevens(string pad, out string product, out ushort vid, out ushort pid)
    {
        product = ""; vid = 0; pid = 0;
        int k = pad.LastIndexOf("#{", StringComparison.Ordinal);
        if (k < 0) return;
        string hidPad = pad.Substring(0, k) + "#{4d1e55b2-f16f-11cf-88cb-001111000030}";   // GUID_DEVINTERFACE_HID
        var h = CreateFileW(hidPad, 0, 3 /* lezen + schrijven delen */, IntPtr.Zero, 3 /* OPEN_EXISTING */, 0, IntPtr.Zero);
        if (h == IntPtr.Zero || h == new IntPtr(-1)) return;
        try
        {
            var buf = new byte[512];
            if (HidD_GetProductString(h, buf, (uint)buf.Length)) product = Encoding.Unicode.GetString(buf).TrimEnd('\0').Trim();
            var att = new HidAttributen { grootte = (uint)Marshal.SizeOf<HidAttributen>() };
            if (HidD_GetAttributes(h, ref att)) { vid = att.vid; pid = att.pid; }
        }
        finally { CloseHandle(h); }
    }

    static string ToetsNaam(ushort vk)
    {
        if (vk >= 0x30 && vk <= 0x39 || vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
        if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
        switch (vk)
        {
            case 0x20: return "Space";
            case 0x0D: return "Enter";
            case 0x1B: return "Esc";
            case 0x09: return "Tab";
            case 0x08: return "Backspace";
            case 0x25: return "\u2190";
            case 0x26: return "\u2191";
            case 0x27: return "\u2192";
            case 0x28: return "\u2193";
            case 0x10: case 0xA0: case 0xA1: return "Shift";
            case 0x11: case 0xA2: case 0xA3: return "Ctrl";
            default: return "toets " + vk;
        }
    }

    // ---------- Meeluisteren (alleen in de build) ----------
    // Windows stuurt dan bij elke toets een WM_INPUT-bericht met het apparaat erbij. We hangen ons tussen het venster van Unity
    // en zijn berichten (subclassing). In de Editor niet: daar verdwijnt dit script bij elke herlaadbeurt, en dat kan de Editor laten crashen.

    struct Invoer { public IntPtr apparaat; public ushort vkey; }
    static readonly Queue<Invoer> wachtrij = new Queue<Invoer>();
    static IntPtr venster, oudeProc;
    static WndProc nieuweProc;          // vasthouden, anders ruimt .NET hem op
    static bool zelfAangemeld;          // wij vroegen de toetsenbord-berichten aan (Unity niet)

    void Meeluisteren()
    {
        try
        {
            venster = HoofdVenster();
            if (venster == IntPtr.Zero) { Melding.Waarschuwing("Apparaten", "Venster van Unity niet gevonden: geen apparaat bij de toetsen."); return; }

            // Vraagt Unity zelf al toetsenbord-berichten (Raw Input) aan? Dan alleen meeluisteren; anders zelf aanvragen.
            uint n = 0, rg = (uint)Marshal.SizeOf<RawInputDevice>();
            GetRegisteredRawInputDevices(null, ref n, rg);
            var al = new RawInputDevice[Math.Max(1, n)];
            if (n > 0) GetRegisteredRawInputDevices(al, ref n, rg);
            bool unity = false;
            for (int i = 0; i < n; i++) if (al[i].pagina == 1 && al[i].gebruik == 6) unity = true;
            if (!unity)
            {
                var r = new[] { new RawInputDevice { pagina = 1, gebruik = 6, vlaggen = 0, doel = venster } };
                if (!RegisterRawInputDevices(r, 1, rg)) { Melding.Waarschuwing("Apparaten", "RegisterRawInputDevices mislukt"); return; }
                zelfAangemeld = true;
            }
            nieuweProc = VensterProc;
            oudeProc = SetWindowLongPtrW(venster, -4 /* GWLP_WNDPROC */, Marshal.GetFunctionPointerForDelegate(nieuweProc));
            Melding.Info("Apparaten", "Luistert mee naar toetsen per apparaat" + (unity ? " (Raw Input van Unity)" : "") + ".");
        }
        catch (Exception e) { Melding.Waarschuwing("Apparaten", "Meeluisteren lukt niet: " + e.Message); }
    }

    [AOT.MonoPInvokeCallback(typeof(WndProc))]
    static IntPtr VensterProc(IntPtr hwnd, uint bericht, IntPtr w, IntPtr l)
    {
        if (bericht == 0x00FF /* WM_INPUT */)
        {
            bool toetsenbord = false;
            try
            {
                uint kop = (uint)Marshal.SizeOf<RawInputHeader>(), grootte = 0;
                GetRawInputData(l, 0x10000003 /* RID_INPUT */, IntPtr.Zero, ref grootte, kop);
                if (grootte > 0 && grootte <= 256)
                {
                    IntPtr buf = Marshal.AllocHGlobal((int)grootte);
                    try
                    {
                        if (GetRawInputData(l, 0x10000003, buf, ref grootte, kop) == grootte)
                        {
                            var h = Marshal.PtrToStructure<RawInputHeader>(buf);
                            if (h.type == 1 /* RIM_TYPEKEYBOARD */)
                            {
                                toetsenbord = true;
                                var k = Marshal.PtrToStructure<RawKeyboard>(buf + (int)kop);
                                if ((k.vlaggen & 1 /* RI_KEY_BREAK */) == 0)
                                    lock (wachtrij) { if (wachtrij.Count < 64) wachtrij.Enqueue(new Invoer { apparaat = h.apparaat, vkey = k.vkey }); }
                            }
                        }
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
            }
            catch { }
            // Toetsenbord-berichten die wij aanvroegen gaan niet naar Unity (die verwacht ze niet)
            if (toetsenbord && zelfAangemeld) return DefWindowProcW(hwnd, bericht, w, l);
        }
        return CallWindowProcW(oudeProc, hwnd, bericht, w, l);
    }

    // Het hoofdvenster van Unity (het regiescherm), niet de vensters op de beamers
    static IntPtr HoofdVenster()
    {
        zoekGevonden = zoekEerste = IntPtr.Zero;
        zoekPlek = Screen.mainWindowPosition;
        EnumThreadWindows(GetCurrentThreadId(), teller, IntPtr.Zero);
        return zoekGevonden != IntPtr.Zero ? zoekGevonden : zoekEerste;
    }

    static IntPtr zoekGevonden, zoekEerste;
    static Vector2Int zoekPlek;
    static readonly VensterTeller teller = Bekijk;

    [AOT.MonoPInvokeCallback(typeof(VensterTeller))]
    static bool Bekijk(IntPtr h, IntPtr _)
    {
        var klasse = new StringBuilder(64);
        GetClassNameW(h, klasse, klasse.Capacity);
        if (klasse.ToString() != "UnityWndClass") return true;
        if (zoekEerste == IntPtr.Zero) zoekEerste = h;
        if (GetWindowRect(h, out var r) && r.links == zoekPlek.x && r.boven == zoekPlek.y) { zoekGevonden = h; return false; }
        return true;
    }

    void OnDestroy()
    {
        if (venster != IntPtr.Zero && oudeProc != IntPtr.Zero)
        {
            try { SetWindowLongPtrW(venster, -4, oudeProc); } catch { }
            oudeProc = IntPtr.Zero;
        }
    }

    // ---------- Windows ----------

    [StructLayout(LayoutKind.Sequential)] struct RawInputDeviceList { public IntPtr handle; public uint type; }
    [StructLayout(LayoutKind.Sequential)] struct RawInputDevice { public ushort pagina, gebruik; public uint vlaggen; public IntPtr doel; }
    [StructLayout(LayoutKind.Sequential)] struct RawInputHeader { public uint type, grootte; public IntPtr apparaat, wParam; }
    [StructLayout(LayoutKind.Sequential)] struct RawKeyboard { public ushort scancode, vlaggen, gereserveerd, vkey; public uint bericht, extra; }
    [StructLayout(LayoutKind.Sequential)] struct HidAttributen { public uint grootte; public ushort vid, pid, versie; }
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int links, boven, rechts, onder; }

    delegate IntPtr WndProc(IntPtr hwnd, uint bericht, IntPtr w, IntPtr l);
    delegate bool VensterTeller(IntPtr hwnd, IntPtr l);

    [DllImport("user32.dll", SetLastError = true)] static extern uint GetRawInputDeviceList([Out] RawInputDeviceList[] lijst, ref uint aantal, uint grootte);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint GetRawInputDeviceInfoW(IntPtr apparaat, uint wat, StringBuilder data, ref uint grootte);
    [DllImport("user32.dll")] static extern uint GetRegisteredRawInputDevices([Out] RawInputDevice[] lijst, ref uint aantal, uint grootte);
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RawInputDevice[] lijst, uint aantal, uint grootte);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr invoer, uint wat, IntPtr data, ref uint grootte, uint kop);
    [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtrW(IntPtr hwnd, int index, IntPtr waarde);
    [DllImport("user32.dll")] static extern IntPtr CallWindowProcW(IntPtr proc, IntPtr hwnd, uint bericht, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr hwnd, uint bericht, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread, VensterTeller teller, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr hwnd, StringBuilder naam, int max);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out Rect r);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateFileW(string pad, uint toegang, uint delen, IntPtr beveiliging, uint maken, uint vlaggen, IntPtr sjabloon);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("hid.dll")] static extern bool HidD_GetProductString(IntPtr h, byte[] buffer, uint grootte);
    [DllImport("hid.dll")] static extern bool HidD_GetAttributes(IntPtr h, ref HidAttributen a);
#endif

    // ---------- Eigen namen ----------

    void Laad()
    {
        try
        {
            if (File.Exists(Pad)) bestand = JsonUtility.FromJson<Bestand>(File.ReadAllText(Pad)) ?? new Bestand();
        }
        catch (Exception e) { Melding.Waarschuwing("Apparaten", Pad + " niet te lezen: " + e.Message); bestand = new Bestand(); }
    }

    void Bewaar()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Pad));
            File.WriteAllText(Pad, JsonUtility.ToJson(bestand, true));
        }
        catch (Exception e) { Melding.Waarschuwing("Apparaten", "Niet bewaard: " + e.Message); }
    }
}
