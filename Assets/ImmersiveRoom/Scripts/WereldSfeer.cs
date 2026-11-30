using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// De sfeer van één wereld: omgevingslicht, mist, de achtergrondkleur van de wanden, het hoofdlicht en 3D (anaglyph).
///
/// Zet dit script op het lege GameObject van een wereld (bv. "Wereld 5 (spacey)"). Zodra die wereld aangaat
/// (WereldWisselaar → GaNaar), worden deze instellingen gebruikt. Zo kan de ene wereld donker en mistig zijn
/// en de volgende licht en zonnig, zonder dat je iets anders hoeft te doen.
/// </summary>
public class WereldSfeer : MonoBehaviour
{
    [Header("Omgevingslicht (licht dat overal vandaan komt)")]
    [Tooltip("Aan: het licht komt van de lucht (Skybox). Uit: overal dezelfde kleur (hieronder).")]
    public bool lichtVanDeLucht = true;

    [Tooltip("Kleur van het omgevingslicht als 'Licht Van De Lucht' uit staat. Donker = sfeervol, licht = vrolijk.")]
    public Color omgevingslicht = new Color(0.2f, 0.2f, 0.25f);

    [Header("Achtergrond van de wanden")]
    [Tooltip("Aan: de lucht (Skybox) is te zien. Uit: een effen kleur (hieronder).")]
    public bool lucht = true;

    [Tooltip("Achtergrondkleur van de wanden als 'Lucht' uit staat.")]
    public Color achtergrond = Color.black;

    [Tooltip("Optioneel: een eigen lucht (Skybox-materiaal) voor deze wereld. Leeg = de lucht niet veranderen.")]
    public Material luchtMateriaal;

    [Header("Mist")]
    public bool mist = false;
    public Color mistKleur = new Color(0.1f, 0.2f, 0.3f);
    [Tooltip("Vanaf deze afstand (meter) begint de mist.")]
    public float mistBegin = 2f;
    [Tooltip("Op deze afstand (meter) zie je alleen nog mist.")]
    public float mistEind = 30f;

    [Header("Hoofdlicht (de zon)")]
    [Tooltip("Het hoofdlicht van de productie (Productie → Licht → Directional Light). Leeg = niets aanpassen.")]
    public Light hoofdlicht;
    [Tooltip("Sterkte van het hoofdlicht in deze wereld. 0 = uit.")]
    public float hoofdlichtSterkte = 2.2f;
    public Color hoofdlichtKleur = Color.white;

    [Header("3D")]
    [Tooltip("Aan: deze wereld is in 3D (rood/blauw-brilletje). Uit: gewoon beeld.")]
    public bool anaglyph3D = false;

    void OnEnable()
    {
        if (luchtMateriaal != null) RenderSettings.skybox = luchtMateriaal;

        // Omgevingslicht
        if (lichtVanDeLucht) RenderSettings.ambientMode = AmbientMode.Skybox;
        else
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = omgevingslicht;
            // In een build zonder gebakken lichtgegevens moet je het omgevingslicht ook zo zetten
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(omgevingslicht.linear);
            RenderSettings.ambientProbe = sh;
        }

        // Mist
        RenderSettings.fog = mist;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = mistKleur;
        RenderSettings.fogStartDistance = mistBegin;
        RenderSettings.fogEndDistance = mistEind;

        // Achtergrond van alle wandcamera's (en hun 3D-ogen)
        foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            // Alleen de wandcamera's (Wand_1 t/m Wand_4) en hun 3D-ogen, niet het bedienscherm of video-camera's
            if (!cam.name.StartsWith("Wand_") && !cam.name.StartsWith("Oog ")) continue;
            cam.clearFlags = lucht ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = achtergrond;
        }

        // Hoofdlicht
        if (hoofdlicht != null)
        {
            hoofdlicht.enabled = hoofdlichtSterkte > 0f;
            hoofdlicht.intensity = hoofdlichtSterkte;
            hoofdlicht.color = hoofdlichtKleur;
        }

        // 3D aan of uit
        var drieD = FindFirstObjectByType<Anaglyph3D>();
        if (drieD != null) drieD.Zet(anaglyph3D);
    }

    void OnDisable()
    {
        // Gaat een 3D-wereld uit, dan ook het 3D uit (de volgende wereld zet het eventueel weer aan)
        if (!anaglyph3D) return;
        var drieD = FindFirstObjectByType<Anaglyph3D>();
        if (drieD != null) drieD.Zet(false);
    }
}
