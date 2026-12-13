using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Eén regel in een state: "als deze toets (of deze NFC-tag) komt, doe dan dit".
/// </summary>
[Serializable]
public class Toetsactie
{
    [Tooltip("Korte uitleg voor jezelf, bv. 'Bezoeker legt de brief neer'.")]
    public string omschrijving;

    [Tooltip("De toets die deze actie start. Een Bluetooth-toetsenbord, ESP32 of Arduino stuurt gewoon toetsen.")]
    public Key toets = Key.None;

    [Tooltip("Of: de code van een NFC-tag (de lezer typt die code + Enter). Laat leeg als je een toets gebruikt.\n" +
             "De code van je tag zie je op het bedienscherm en in de Console nadat je hem scant.")]
    public string nfcCode = "";

    [Tooltip("Alleen voor een NFC-code: aan = de actie gebeurt als de tag wordt WEGGEHAALD in plaats van neergelegd.\n" +
             "Werkt alleen met de ESP32-lezer (NfcSerialReader); een USB-lezer in toetsenbordmodus merkt het weghalen niet.")]
    public bool bijWeghalen = false;

    [Tooltip("Of: een knop op de controller van de bezoeker (bv. Valve Index, via SteamVR). Werkt naast de toets:\n" +
             "met 'Toets' Space en 'Knop' A gaat de actie met allebei.")]
    public ControllerKnop knop = ControllerKnop.Geen;

    [Tooltip("Wat er moet gebeuren: object aan/uit (SetActive), geluid afspelen (AudioSource.Play), video op een wand (WandVideo → Speel), ...")]
    public UnityEvent acties = new UnityEvent();

    [Tooltip("Aan: na de acties gaat de productie naar 'Volgende state'. Uit: de productie blijft in deze state.")]
    public bool naarAndereState = true;

    [Tooltip("Het nummer van de state waar de productie daarna heen gaat (de eerste state is 0).")]
    public int volgendeState;
}

/// <summary>
/// Een knop op een controller van de bezoeker (links, rechts of allebei). Trigger = de knop onder de wijsvinger,
/// grip = knijpen met de hand. Gewoonte: trigger rechts = verder, trigger links = terug (VorigeState),
/// A en B doen hetzelfde als de toetsen A en B.
/// </summary>
public enum ControllerKnop
{
    // Nieuwe knoppen altijd onderaan toevoegen: Unity bewaart het nummer, niet de naam.
    [InspectorName("Geen")] Geen,
    [InspectorName("A (links of rechts)")] A_links_of_rechts,
    [InspectorName("A links")] A_links,
    [InspectorName("A rechts")] A_rechts,
    [InspectorName("B (links of rechts)")] B_links_of_rechts,
    [InspectorName("B links")] B_links,
    [InspectorName("B rechts")] B_rechts,
    [InspectorName("Trigger (links of rechts)")] Trigger_links_of_rechts,
    [InspectorName("Trigger links")] Trigger_links,
    [InspectorName("Trigger rechts")] Trigger_rechts,
    [InspectorName("Grip (links of rechts)")] Grip_links_of_rechts,
    [InspectorName("Grip links")] Grip_links,
    [InspectorName("Grip rechts")] Grip_rechts,
    [InspectorName("Trigger of A (links of rechts) = verder")] Trigger_of_A,
}

/// <summary>
/// Eén state = één plaatje uit je storyboard.
/// </summary>
[Serializable]
public class ProductieState
{
    [Tooltip("Naam van deze state, bv. 'Wachten op bezoeker'.")]
    public string naam;

    [Tooltip("Wat er gebeurt zodra de productie in deze state komt.")]
    public UnityEvent bijBinnenkomen = new UnityEvent();

    [Tooltip("Welke toetsen of NFC-tags in deze state iets doen. Dezelfde toets mag in een andere state iets anders doen.")]
    public List<Toetsactie> toetsen = new List<Toetsactie>();
}

/// <summary>
/// De productie bestaat uit states (de plaatjes van je storyboard).
/// Elke toetsaanslag, NFC-scan of knop op een controller (A/B) kan iets laten gebeuren en de productie naar een volgende state brengen.
/// Alles stel je in de Inspector in: je hoeft hiervoor niet te programmeren.
/// </summary>
public class ProductieStates : MonoBehaviour
{
    [Tooltip("De states van je productie, van boven naar beneden: state 0, 1, 2, ...")]
    public List<ProductieState> states = new List<ProductieState>();

    [Tooltip("Toetsen of NFC-tags die in ELKE state werken, bv. een 3D-geprint figuurtje dat je op de lezer zet.\n" +
             "Eerst kijkt de productie naar de toetsen van de huidige state, daarna naar deze lijst.")]
    public List<Toetsactie> inElkeState = new List<Toetsactie>();

    [Tooltip("In welke state de productie begint.")]
    public int startState = 0;

    [Tooltip("Meldingen van de productie (state, NFC, tracker, ...) ook in de Console zetten. Uit = alleen op het regiescherm, rechts in de titelbalk.")]
    public bool meldingenOokInConsole = false;

    [Tooltip("Optioneel: tekst op het bedienscherm die laat zien in welke state je bent en wat je laatst hebt gedrukt of gescand.")]
    public TMP_Text infoBedienscherm;

    public int HuidigeState { get; private set; }

    /// <summary>De tekst over de huidige state (die toont het bedienscherm vanzelf).</summary>
    public static string InfoTekst { get; private set; } = "";

    /// <summary>De ProductieStates van de scene die nu speelt (voor het regiescherm). Null = geen.</summary>
    public static ProductieStates Actief { get; private set; }

    /// <summary>De laatst gedrukte toets of knop en de laatst gescande NFC-code (voor het regiescherm).</summary>
    public static string LaatsteToets => laatsteToets;
    public static string LaatsteNfcCode => laatsteNfcCode;

    // NFC-lezers typen hun code heel snel achter elkaar, gevolgd door Enter.
    string nfcBuffer = "";
    float laatsteTekenTijd;
    static string laatsteToets = "-";
    static string laatsteNfcCode = "-";

    void OnEnable()
    {
        Actief = this;
        Melding.OokInConsole = meldingenOokInConsole;
        if (Keyboard.current != null) Keyboard.current.onTextInput += BijTeken;
        Tracker.KnopIngedrukt += BijKnop;
    }

    void OnDisable()
    {
        if (Actief == this) Actief = null;
        if (Keyboard.current != null) Keyboard.current.onTextInput -= BijTeken;
        Tracker.KnopIngedrukt -= BijKnop;
    }

    // Een knop op een controller (komt van de Tracker, via SteamVR): 'A', 'B', 'T' (trigger) of 'G' (grip)
    void BijKnop(Tracker.Controller controller, char letter)
    {
        if (states.Count == 0 || WandIndeling.BezigMetInstellen || WandKalibratie.Bezig) return;
        bool links = controller == Tracker.Links;
        laatsteToets = Tracker.KnopNaam(letter) + (links ? " links" : " rechts");
        foreach (var lijst in new[] { states[HuidigeState].toetsen, inElkeState })
        {
            foreach (var actie in lijst)
            {
                if (KnopPast(actie.knop, letter, links))
                {
                    Voer(actie);
                    return;
                }
            }
        }
        ToonInfo();
    }

    static bool KnopPast(ControllerKnop knop, char letter, bool links)
    {
        switch (knop)
        {
            case ControllerKnop.A_links_of_rechts: return letter == 'A';
            case ControllerKnop.A_links: return letter == 'A' && links;
            case ControllerKnop.A_rechts: return letter == 'A' && !links;
            case ControllerKnop.B_links_of_rechts: return letter == 'B';
            case ControllerKnop.B_links: return letter == 'B' && links;
            case ControllerKnop.B_rechts: return letter == 'B' && !links;
            case ControllerKnop.Trigger_links_of_rechts: return letter == 'T';
            case ControllerKnop.Trigger_links: return letter == 'T' && links;
            case ControllerKnop.Trigger_rechts: return letter == 'T' && !links;
            case ControllerKnop.Grip_links_of_rechts: return letter == 'G';
            case ControllerKnop.Grip_links: return letter == 'G' && links;
            case ControllerKnop.Grip_rechts: return letter == 'G' && !links;
            case ControllerKnop.Trigger_of_A: return letter == 'T' || letter == 'A';
            default: return false;
        }
    }

    /// <summary>Hoe een actie op het regiescherm staat: de toets of NFC-code en de knop, bv. { "Space", "trigger / A" }.</summary>
    public static List<string> Wanneer(Toetsactie actie)
    {
        var delen = new List<string>();
        if (!string.IsNullOrWhiteSpace(actie.nfcCode)) delen.Add("NFC " + NfcTekst(actie));
        else if (actie.toets != Key.None) delen.Add(actie.toets.ToString());
        if (actie.knop != ControllerKnop.Geen) delen.Add(KnopTekst(actie.knop));
        if (delen.Count == 0) delen.Add("-");
        return delen;
    }

    /// <summary>De NFC-code van een actie voor het scherm, met " weg" als hij bij het weghalen werkt.</summary>
    public static string NfcTekst(Toetsactie actie)
    {
        return actie.nfcCode.Trim() + (actie.bijWeghalen ? " weg" : "");
    }

    /// <summary>Naam van een controllerknop voor het scherm, bv. "trigger rechts", "A", "grip links".</summary>
    public static string KnopTekst(ControllerKnop k)
    {
        if (k == ControllerKnop.Trigger_of_A) return "trigger / A";
        string s = k.ToString().Replace("_links_of_rechts", "").Replace('_', ' ');
        return s.Replace("Trigger", "trigger").Replace("Grip", "grip");
    }

    /// <summary>
    /// Verder, alsof de bezoeker op trigger rechts drukt: voert de trigger-rechts-actie van de huidige state uit
    /// (bv. "Naar wereld Vrolijk"). Heeft deze state die niet, dan naar de volgende state (na de laatste: state 0).
    /// Handig voor een NFC-tag die in elke state 'verder' betekent.
    /// </summary>
    public void Verder()
    {
        if (states.Count == 0) return;
        foreach (var actie in states[HuidigeState].toetsen)
        {
            if (KnopPast(actie.knop, 'T', false))
            {
                Voer(actie);
                return;
            }
        }
        GaNaarState((HuidigeState + 1) % states.Count);
    }

    /// <summary>Een NFC-tag is neergelegd (bv. van de ESP32-lezer: koppel 'On Tag Touched' hieraan).</summary>
    public void NfcAangeraakt(string code)
    {
        VerwerkNfcCode(code, false);
    }

    /// <summary>Een NFC-tag is weggehaald (bv. van de ESP32-lezer: koppel 'On Tag Released' hieraan).</summary>
    public void NfcWeggehaald(string code)
    {
        VerwerkNfcCode(code, true);
    }

    /// <summary>Terug naar de vorige state (bv. aan trigger links hangen). In state 0 gebeurt er niets.</summary>
    public void VorigeState()
    {
        if (HuidigeState > 0) GaNaarState(HuidigeState - 1);
    }

    void Start()
    {
        GaNaarState(startState);
    }

    void Update()
    {
        var toetsenbord = Keyboard.current;
        if (toetsenbord == null) return;

        // Tijdens het instellen van de beamers (F12) zijn de toetsen voor de wandindeling, niet voor de productie
        if (WandIndeling.BezigMetInstellen || WandKalibratie.Bezig) { wachtendeToets = Key.None; nfcBuffer = ""; return; }

        float nu = Time.unscaledTime;
        foreach (var knop in toetsenbord.allKeys)
        {
            if (knop == null || !knop.wasPressedThisFrame) continue;

            if (knop.keyCode == Key.Enter || knop.keyCode == Key.NumpadEnter)
            {
                // Enter na een snelle reeks tekens = een NFC-code
                bool wasCode = inReeks && nfcBuffer.Length >= 4;
                if (wasCode) VerwerkNfcCode(nfcBuffer, false);
                nfcBuffer = ""; inReeks = false; wachtendeToets = Key.None;
                if (!wasCode) VerwerkToets(knop.keyCode);
                laatsteToetsTijd = nu;
                continue;
            }

            // Een NFC-lezer typt zijn code heel snel. Toetsen die snel achter elkaar komen, horen bij een code
            // en worden NIET als losse toets uitgevoerd (de code bevat soms letters zoals A of F).
            if (nu - laatsteToetsTijd < ReeksTijd) { inReeks = true; wachtendeToets = Key.None; }
            else if (inReeks && nu - laatsteToetsTijd > 0.5f) inReeks = false;
            if (!inReeks) { wachtendeToets = knop.keyCode; wachtSinds = nu; }
            laatsteToetsTijd = nu;
        }

        // Een losse toets voeren we pas uit als er heel even niets na kwam
        if (wachtendeToets != Key.None && nu - wachtSinds >= ReeksTijd)
        {
            var toets = wachtendeToets;
            wachtendeToets = Key.None;
            VerwerkToets(toets);
        }
    }

    const float ReeksTijd = 0.08f;
    Key wachtendeToets = Key.None;
    float wachtSinds, laatsteToetsTijd = -1f;
    bool inReeks;

    void BijTeken(char teken)
    {
        if (char.IsControl(teken) || WandIndeling.BezigMetInstellen || WandKalibratie.Bezig) return;
        // Meer dan een halve seconde stil? Dan begint er een nieuwe code.
        if (Time.unscaledTime - laatsteTekenTijd > 0.5f) nfcBuffer = "";
        laatsteTekenTijd = Time.unscaledTime;
        nfcBuffer += teken;
    }

    /// <summary>Gaat naar een andere state en voert de acties 'bij binnenkomen' uit. Je kunt dit ook vanuit een UnityEvent aanroepen.</summary>
    public void GaNaarState(int nummer)
    {
        if (nummer < 0 || nummer >= states.Count)
        {
            Melding.Waarschuwing("ProductieStates", "State " + nummer + " bestaat niet (er zijn " + states.Count + " states).");
            return;
        }
        HuidigeState = nummer;
        Melding.Info("State", "Naar state " + nummer + ": " + states[nummer].naam);
        states[nummer].bijBinnenkomen.Invoke();
        ToonInfo();
    }

    void VerwerkToets(Key toets)
    {
        laatsteToets = toets.ToString();
        foreach (var lijst in new[] { states[HuidigeState].toetsen, inElkeState })
        {
            foreach (var actie in lijst)
            {
                if (actie.toets == toets && string.IsNullOrWhiteSpace(actie.nfcCode))
                {
                    Voer(actie);
                    return;
                }
            }
        }
        ToonInfo();
    }

    void VerwerkNfcCode(string code, bool weggehaald)
    {
        if (states.Count == 0 || WandIndeling.BezigMetInstellen || WandKalibratie.Bezig) return;
        code = code.Trim();
        laatsteNfcCode = code + (weggehaald ? " weg" : "");
        if (weggehaald) Melding.Info("NFC", "Tag weggehaald: " + code);
        else Melding.Info("NFC", "Code gelezen: " + code + " (kopieer naar 'Nfc Code' in de Inspector)");
        foreach (var lijst in new[] { states[HuidigeState].toetsen, inElkeState })
        {
            foreach (var actie in lijst)
            {
                if (!string.IsNullOrWhiteSpace(actie.nfcCode) && actie.bijWeghalen == weggehaald &&
                    string.Equals(actie.nfcCode.Trim(), code, StringComparison.OrdinalIgnoreCase))
                {
                    Voer(actie);
                    return;
                }
            }
        }
        ToonInfo();
    }

    void Voer(Toetsactie actie)
    {
        actie.acties.Invoke();
        if (actie.naarAndereState) GaNaarState(actie.volgendeState);
        else ToonInfo();
    }

    void ToonInfo()
    {
        if (states.Count == 0) return;
        var state = states[HuidigeState];
        string tekst = "State " + HuidigeState + ": " + state.naam + "\n\nIn deze state:";
        foreach (var actie in state.toetsen)
            tekst += "\n  " + string.Join(" / ", Wanneer(actie)) + "  →  " + actie.omschrijving;
        if (inElkeState.Count > 0) tekst += "\nIn elke state:";
        foreach (var actie in inElkeState)
            tekst += "\n  " + string.Join(" / ", Wanneer(actie)) + "  →  " + actie.omschrijving;
        InfoTekst = tekst;
        if (infoBedienscherm != null) infoBedienscherm.text = tekst;
    }

    void OnDestroy()
    {
        InfoTekst = "";
    }
}
