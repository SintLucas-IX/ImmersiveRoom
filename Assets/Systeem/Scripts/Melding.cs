using System;
using UnityEngine;

/// <summary>
/// Meldingen van de productie (state gewisseld, NFC-tag gelezen, tracker gevonden, kalibratie geladen, ...).
/// Ze staan op het regiescherm, rechts in de titelbalk, en niet in de Console. Wil je ze toch in de Console zien:
/// zet bij ProductieStates het vinkje <b>Meldingen Ook In Console</b> aan.
///
/// Gebruik in je eigen script: <c>Melding.Info("Mijn script", "Deur open");</c>
/// (of <c>Melding.Waarschuwing</c> / <c>Melding.Fout</c>). Een fout komt altijd ook in de Console.
/// </summary>
public static class Melding
{
    public enum Soort { Info, Waarschuwing, Fout }

    /// <summary>Ook in de Console zetten (vinkje bij ProductieStates). Standaard uit.</summary>
    public static bool OokInConsole = false;

    /// <summary>De laatste melding, met bron (bv. "Tracker: Verbonden met SteamVR."). Leeg = nog geen melding.</summary>
    public static string Laatste { get; private set; } = "";
    public static Soort LaatsteSoort { get; private set; }
    /// <summary>Kloktijd van de laatste melding.</summary>
    public static DateTime LaatsteTijd { get; private set; }

    public static void Info(string bron, string tekst) => Zet(Soort.Info, bron, tekst);
    public static void Waarschuwing(string bron, string tekst) => Zet(Soort.Waarschuwing, bron, tekst);
    public static void Fout(string bron, string tekst) => Zet(Soort.Fout, bron, tekst);

    static void Zet(Soort soort, string bron, string tekst)
    {
        tekst = (tekst ?? "").Replace("\n", " ").Trim();
        Laatste = string.IsNullOrEmpty(bron) ? tekst : bron + ": " + tekst;
        LaatsteSoort = soort;
        LaatsteTijd = DateTime.Now;

        // In batchmode (tests) blijft alles in het log; een fout altijd in de Console
        if (!OokInConsole && !Application.isBatchMode && soort != Soort.Fout) return;
        string regel = "[" + bron + "] " + tekst;
        if (soort == Soort.Fout) Debug.LogError(regel);
        else if (soort == Soort.Waarschuwing) Debug.LogWarning(regel);
        else Debug.Log(regel);
    }

    // Bij Play zonder domein-herladen blijven statische waarden staan: opnieuw beginnen
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Wis() { Laatste = ""; OokInConsole = false; }
}
