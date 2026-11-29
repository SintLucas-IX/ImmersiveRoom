using System.Collections;
using UnityEngine;

/// <summary>
/// VOORBEELD: wisselen tussen werelden, met een overgang via zwart (fade).
///
/// Een wereld is een leeg GameObject met de hele wereld eronder (blokken, lampen, geluid ...).
/// Er staat altijd maar één wereld aan. Wisselen = de oude uit en de nieuwe aan (SetActive).
/// Dat is veel sneller dan een andere Unity-scene laden.
///
/// Gebruik in een state: klik bij de acties op +, sleep het object met dit script in het vakje,
/// kies WereldWisselaar → GaNaar (GameObject) en sleep de nieuwe wereld in het vakje eronder.
/// </summary>
public class WereldWisselaar : MonoBehaviour
{
    [Tooltip("Alle werelden. Elke wereld is een leeg GameObject met de hele wereld als children.")]
    public GameObject[] werelden;

    [Tooltip("Hoe lang het zwart worden duurt (en daarna weer licht worden), in seconden.")]
    public float fadeTijd = 0.5f;

    /// <summary>Naar zwart, dan alleen 'nieuweWereld' aan, dan weer licht.</summary>
    public void GaNaar(GameObject nieuweWereld)
    {
        // Was er nog een wissel bezig? Die stoppen we eerst.
        StopAllCoroutines();
        // Een coroutine is een methode die over meerdere frames loopt (zie 'yield return' hieronder).
        StartCoroutine(Wissel(nieuweWereld));
    }

    IEnumerator Wissel(GameObject nieuweWereld)
    {
        // Stap 1: van de huidige helderheid langzaam naar zwart (0).
        yield return Fade(WandKalibratie.Helderheid, 0f);

        // Stap 2: alle werelden uit, behalve de nieuwe. Niemand ziet dit: alles is zwart.
        foreach (GameObject wereld in werelden)
        {
            wereld.SetActive(wereld == nieuweWereld);
        }
        if (nieuweWereld != null) nieuweWereld.SetActive(true);

        // Stap 3: langzaam weer licht (1).
        yield return Fade(0f, 1f);
    }

    // Helderheid van alle vier de wanden in 'fadeTijd' seconden van 'van' naar 'naar' brengen.
    IEnumerator Fade(float van, float naar)
    {
        float tijd = 0f;
        while (tijd < fadeTijd)
        {
            tijd += Time.deltaTime;                                           // tijd sinds het vorige frame
            WandKalibratie.Helderheid = Mathf.Lerp(van, naar, tijd / fadeTijd); // Lerp = ergens tussen 'van' en 'naar'
            yield return null;                                                // wacht één frame
        }
        WandKalibratie.Helderheid = naar;
    }

    // Stopt dit script midden in een fade, dan niet zwart blijven.
    void OnDisable()
    {
        WandKalibratie.Helderheid = 1f;
    }
}
