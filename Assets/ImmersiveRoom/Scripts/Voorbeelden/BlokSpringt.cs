using UnityEngine;

/// <summary>
/// VOORBEELD: een blok dat omhoog springt en terugvalt als je op een toets drukt.
///
/// Het blok heeft een Rigidbody: dan doet Unity de natuurkunde. Wij geven het blok alleen een
/// snelheid omhoog, de zwaartekracht trekt het daarna vanzelf weer naar beneden.
///
/// Aan een toets hangen: zie BlokVerdwijnt. Kies hier BlokSpringt → Spring ().
/// </summary>
[RequireComponent(typeof(Rigidbody))]   // zonder Rigidbody kan dit script niet werken; Unity zet hem er dan zelf bij
public class BlokSpringt : MonoBehaviour
{
    [Tooltip("Hoe hoog het blok springt, in meter.")]
    public float hoogte = 1f;

    // Hier onthouden we de Rigidbody, zodat we hem niet elke keer hoeven te zoeken.
    Rigidbody rb;

    // Awake gebeurt één keer, als het spel start.
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    public void Spring()
    {
        // Hoe snel moet het blok omhoog om precies 'hoogte' meter te halen?
        // Natuurkunde: snelheid = wortel(2 x zwaartekracht x hoogte). De zwaartekracht is 9.81.
        float zwaartekracht = -Physics.gravity.y;
        float snelheid = Mathf.Sqrt(2f * zwaartekracht * hoogte);

        // Geef het blok die snelheid omhoog. Vector3.up = (0, 1, 0) = recht omhoog.
        rb.linearVelocity = Vector3.up * snelheid;
    }
}
