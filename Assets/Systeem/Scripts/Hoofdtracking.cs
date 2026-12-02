using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Experiment: het beeld op de wanden volgt het hoofd van de bezoeker (motion parallax). Studenten hoeven hier niets mee te doen.
///
/// Normaal rekent het systeem het beeld uit voor één vast kijkpunt: het midden van de ruimte op ooghoogte. Beweeg je je hoofd,
/// dan verandert het beeld niet. In het echt verschuiven dichtbije dingen dan sneller dan verre (motion parallax).
/// Met de Vive Tracker op een hoofdband rekent het systeem het beeld elk frame uit vanaf de plek van de ogen van de drager.
/// Dat klopt alleen voor de drager; anderen zien het beeld meebewegen. Met één oog dicht is het effect het sterkst.
///
/// F4       = hoofdtracking aan/uit (zo vergelijk je vast en meebewegend).
/// Shift+F4 = ijken: de drager staat stil en kijkt recht naar wand 1. Daarna weet het systeem hoe de tracker op het hoofd zit,
///            en ligt het kijkpunt tussen de ogen in plaats van onder de tracker.
/// Zonder tracker (bv. in de Editor of op een laptop) beweegt een denkbeeldig hoofd heen en weer, zodat je het effect kunt zien.
/// Instellingen: C:\Users\Public\ImmersiveRoom\hoofdtracking.json (wordt aangemaakt bij het ijken).
/// </summary>
public class Hoofdtracking : MonoBehaviour
{
    /// <summary>Waar als het beeld het hoofd volgt.</summary>
    public static bool Aan { get; set; }

    /// <summary>Het kijkpunt dat nu gebruikt wordt (x naar wand 2, y = hoogte boven de vloer, z naar wand 1, midden van de ruimte = 0).</summary>
    public static Vector3 Kijkpunt { get; private set; }

    /// <summary>Voor tests: een vaste plek van het hoofd (ruimtecoördinaten, zoals Kijkpunt). Null = tracker of denkbeeldig hoofd.</summary>
    public static Vector3? Proefplek { get; set; }

    const Key Toets = Key.F4;

    [Serializable]
    class Instellingen
    {
        public float trackerBovenOgen = 0.12f;  // tracker bovenop de hoofdband: zoveel meter boven de ogen
        public float ogenVoorTracker = 0.08f;   // ... en zoveel meter achter de ogen
        public float vooruit = 0.035f;          // seconden vooruit voorspellen (vertraging van pc + beamer opvangen)
        public float demping = 0f;              // 0 = geen; 0.5 = flink (rustiger, maar trager)
        public bool geijkt = false;
        public float[] hoofdTovTracker = { 0, 0, 0, 1 }; // draaiing van het hoofd t.o.v. de tracker (quaternion x, y, z, w)
        public string ingesteldOp = "";
    }

    static Instellingen ins = new Instellingen();
    static string Pad => Path.Combine(Environment.GetEnvironmentVariable("PUBLIC") ?? Application.persistentDataPath, "ImmersiveRoom", "hoofdtracking.json");

    Vector3 gedempt;
    bool hadPlek;
    float meldingTot;
    string melding = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartAutomatisch()
    {
        if (FindAnyObjectByType<Hoofdtracking>() != null) return;
        var go = new GameObject("Hoofdtracking (automatisch)");
        DontDestroyOnLoad(go);
        go.AddComponent<Hoofdtracking>();
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-parallax") >= 0) Aan = true;
    }

    void Awake() => Laad();

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || WandKalibratie.Bezig || WandIndeling.BezigMetInstellen) return;
        if (!kb[Toets].wasPressedThisFrame) return;
        bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
        if (shift) Ijk();
        else
        {
            Aan = !Aan;
            Meld(Aan ? "Hoofdtracking AAN: het beeld volgt het hoofd van de drager." : "Hoofdtracking UIT: vast kijkpunt in het midden.", 4f);
        }
    }

    void LateUpdate()
    {
        Tracker.Vooruit = Aan ? ins.vooruit : 0f;
        var midden = new Vector3(0f, WandKalibratie.Ooghoogte, 0f);
        Vector3 doel;
        bool echt = false;
        if (!Aan) doel = midden;
        else if (Proefplek.HasValue) doel = Proefplek.Value;
        else if (Tracker.Gevonden && Tracker.Gekalibreerd) { doel = Ogen(); echt = true; }
        else if (!Modus.Beamers)
        {
            // Denkbeeldig hoofd (simulatie): rustig heen en weer, en een beetje voor- en achteruit
            float t = Time.unscaledTime;
            doel = midden + new Vector3(0.35f * Mathf.Sin(t * 0.9f), 0.05f * Mathf.Sin(t * 1.3f), 0.20f * Mathf.Sin(t * 0.55f));
        }
        else doel = midden;   // tracker kwijt: terug naar het midden

        // Zonder echte meting (tracker net kwijt, of aan/uit) zacht overgaan; met de tracker direct (eventueel gedempt)
        if (!echt || !hadPlek) gedempt = Vector3.Lerp(gedempt == Vector3.zero ? midden : gedempt, doel, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f));
        else gedempt = Vector3.Lerp(gedempt, doel, ins.demping <= 0f ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 30f * (1f - Mathf.Clamp01(ins.demping))));
        hadPlek = echt;

        // Binnen de ruimte houden (de projectie klopt niet meer als het oog voorbij een wand komt)
        var h1 = WandKalibratie.HoekPlek(0); var h3 = WandKalibratie.HoekPlek(2);   // hoek 1-2 en hoek 3-4 (t.o.v. het midden)
        var p = gedempt;
        p.x = Mathf.Clamp(p.x, Mathf.Min(h1.x, h3.x) + 0.15f, Mathf.Max(h1.x, h3.x) - 0.15f);
        p.z = Mathf.Clamp(p.z, Mathf.Min(h1.y, h3.y) + 0.15f, Mathf.Max(h1.y, h3.y) - 0.15f);
        p.y = Mathf.Clamp(p.y, 0.5f, WandKalibratie.WandHoogte - 0.1f);
        Kijkpunt = p;
        WandKalibratie.ZetKijkpunt(Aan || (p - midden).sqrMagnitude > 1e-6f ? p : (Vector3?)null);
    }

    /// <summary>Plek tussen de ogen, uit de plek en de draaiing van de tracker.</summary>
    static Vector3 Ogen()
    {
        var p = Tracker.Positie;
        if (!ins.geijkt) return p + Vector3.down * ins.trackerBovenOgen;   // nog niet geijkt: alleen omlaag
        var h = ins.hoofdTovTracker;
        var hoofd = Tracker.Rotatie * new Quaternion(h[0], h[1], h[2], h[3]);
        return p + hoofd * new Vector3(0f, -ins.trackerBovenOgen, ins.ogenVoorTracker);
    }

    // De drager kijkt recht naar wand 1 (+Z, horizontaal): onthoud hoe het hoofd t.o.v. de tracker gedraaid is
    void Ijk()
    {
        if (!Tracker.Gevonden || !Tracker.Gekalibreerd) { Meld("IJken kan niet: " + (Tracker.Gevonden ? "de ruimte is nog niet ingemeten (F7)." : "geen tracker."), 5f); return; }
        var q = Quaternion.Inverse(Tracker.Rotatie) * Quaternion.LookRotation(Vector3.forward, Vector3.up);
        ins.hoofdTovTracker = new[] { q.x, q.y, q.z, q.w };
        ins.geijkt = true;
        ins.ingesteldOp = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        Bewaar();
        Meld("Hoofdtracking geijkt (drager keek recht naar wand 1). Ogen op " + Ogen().y.ToString("0.00") + " m hoogte.", 6f);
    }

    static void Laad()
    {
        try
        {
            if (!File.Exists(Pad)) return;
            var i = JsonUtility.FromJson<Instellingen>(File.ReadAllText(Pad));
            if (i != null && i.hoofdTovTracker != null && i.hoofdTovTracker.Length == 4) ins = i;
            Debug.Log("[Hoofdtracking] Instellingen geladen uit " + Pad);
        }
        catch (Exception e) { Debug.LogWarning("[Hoofdtracking] " + Pad + " niet te lezen: " + e.Message); }
    }

    static void Bewaar()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Pad));
            File.WriteAllText(Pad, JsonUtility.ToJson(ins, true));
        }
        catch (Exception e) { Debug.LogWarning("[Hoofdtracking] Niet bewaard: " + e.Message); }
    }

    void Meld(string s, float duur) { melding = s; meldingTot = Time.unscaledTime + duur; Debug.Log("[Hoofdtracking] " + s); }

    /// <summary>Regel voor het bedienscherm.</summary>
    public static string StatusTekst
    {
        get
        {
            var i = FindAnyObjectByType<Hoofdtracking>();
            string s = "<b>Hoofdtracking (F4):</b> " + (Aan ? "<color=#7CFC00>aan</color>" : "uit");
            if (Aan)
            {
                string bron = Proefplek.HasValue ? "proefplek" : Tracker.Gevonden && Tracker.Gekalibreerd ? (ins.geijkt ? "tracker" : "tracker, nog niet geijkt (Shift+F4)")
                            : !Modus.Beamers ? "denkbeeldig hoofd (geen tracker)" : "tracker kwijt: midden";
                s += "  " + bron + "  ogen " + Kijkpunt.z.ToString("+0.00;-0.00") + " naar wand 1, " + Kijkpunt.x.ToString("+0.00;-0.00") +
                     " naar wand 2, hoogte " + Kijkpunt.y.ToString("0.00") + " m";
            }
            if (i != null && Time.unscaledTime < i.meldingTot) s += "\n<color=#FFD700>" + i.melding + "</color>";
            return s;
        }
    }
}
