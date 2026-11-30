using System;
using UnityEngine;

/// <summary>
/// Draait de productie op de beamers van de Immersive Room, of als simulatie op één scherm? Studenten hoeven hier niets mee te doen.
///
/// Simulatie (in de Editor altijd, en in een build op een gewone laptop): het eerste scherm toont de vier wanden naast elkaar.
/// Beamers (een build op de pc van de Immersive Room, met 5 schermen: bedienscherm + 4 beamers): elke wand gaat naar zijn beamer,
/// en het bedienscherm toont dezelfde vier wanden als voorbeeld.
/// Forceren kan met de startoptie -simulatie of -beamers.
/// </summary>
public static class Modus
{
    /// <summary>Zoveel schermen heeft de Immersive Room: het bedienscherm en vier beamers.</summary>
    public const int SchermenImmersiveRoom = 5;

    static bool? beamers;

    // De productie moet doorlopen als de bediener een ander venster aanklikt (bv. SteamVR): anders bevriezen de beamers,
    // en schiet SteamVR de productie bij het afsluiten af omdat die niet meer reageert.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void DoorlopenOpDeAchtergrond() => Application.runInBackground = true;

    /// <summary>Waar als de wanden naar echte beamers gaan (alleen in een build).</summary>
    public static bool Beamers
    {
        get
        {
            if (beamers == null) beamers = Bepaal();
            return beamers.Value;
        }
    }

    /// <summary>Waar als de vier wanden op één scherm worden nagebootst (Editor of laptop).</summary>
    public static bool Simulatie => !Beamers;

    static bool Bepaal()
    {
        if (Application.isEditor) return false;
        var args = Environment.GetCommandLineArgs();
        bool gekozen;
        string reden;
        if (Array.IndexOf(args, "-simulatie") >= 0) { gekozen = false; reden = "startoptie -simulatie"; }
        else if (Array.IndexOf(args, "-beamers") >= 0) { gekozen = true; reden = "startoptie -beamers"; }
        else
        {
            gekozen = Display.displays.Length >= SchermenImmersiveRoom;
            reden = Display.displays.Length + " scherm(en) gevonden";
        }
        Debug.Log("[Modus] " + (gekozen ? "Beamers" : "Simulatie") + " (" + reden + ")");
        return gekozen;
    }
}
