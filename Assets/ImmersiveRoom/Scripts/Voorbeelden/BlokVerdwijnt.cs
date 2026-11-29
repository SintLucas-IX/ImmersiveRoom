using UnityEngine;

/// <summary>
/// VOORBEELD: een blok dat verdwijnt als je op een toets drukt.
///
/// Hoe hang je dit aan een toets?
///   1. Zet dit script op een blok (Add Component → BlokVerdwijnt).
///   2. Ga naar Productie → ProductieStates en kies de state waarin het moet werken.
///   3. Klik bij 'Toetsen' op + en kies de toets (bijvoorbeeld A).
///   4. Klik bij 'Acties' op +, sleep het blok in het vakje en kies BlokVerdwijnt → Verdwijn ().
///
/// Elke methode die 'public void' is, kun je zo aan een toets hangen. Dat geldt ook voor je eigen scripts.
/// </summary>
public class BlokVerdwijnt : MonoBehaviour
{
    // 'public' = andere scripts (en de Inspector) mogen deze methode gebruiken.
    // 'void'   = de methode geeft niets terug, hij doet alleen iets.
    public void Verdwijn()
    {
        // SetActive(false) zet dit object (en alles eronder) uit: je ziet het niet meer.
        gameObject.SetActive(false);
    }

    // Het blok weer laten zien. Dat kan ook als het uit staat: de state roept deze methode gewoon aan.
    public void Verschijn()
    {
        gameObject.SetActive(true);
    }
}
