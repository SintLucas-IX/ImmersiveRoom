using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Een video op één wand, in plaats van de 3D-wereld. Elke wand heeft er één: Wanden (camera's) → Video wand 1 t/m 4.
///
/// Gebruik in een state (Productie → ProductieStates): klik op + bij de acties, sleep "Video wand 1" in het vakje en kies
///   WandVideo → Speel ()            de video uit 'Video' hieronder
///   WandVideo → Speel (VideoClip)   een andere video, die sleep je in het vakje eronder
///   WandVideo → Stop ()             weer de 3D-wereld op deze wand
/// Speelt er een video, dan tekent die wand de 3D-wereld niet meer (dat scheelt rekenwerk). Teksten op de wand blijven zichtbaar.
///
/// Maak je video precies zo groot als de wand, dan vult hij de hele wand (zie de README):
///   wand 1 en 3: 1256 x 1080 pixels, wand 2 en 4: 1308 x 1080 pixels (uit de gemeten maten, 30-11-2026).
/// Een video met een andere maat wordt passend getoond, met zwarte randen.
/// </summary>
public class WandVideo : MonoBehaviour
{
    [Tooltip("Welke wand: 1 = bij de pc, 2 = links, 3 = achterwand, 4 = rechts (ingang).")]
    [Range(1, 4)] public int wand = 1;

    [Tooltip("De video voor deze wand (een .mp4 uit Assets/ImmersiveRoom/Video).")]
    public VideoClip video;

    [Tooltip("Aan: de video begint steeds opnieuw. Uit: de video stopt aan het eind (en 'Na Afloop' gebeurt).")]
    public bool herhalen = true;

    [Tooltip("Hoe hard het geluid van de video is (0 = uit, 1 = vol).")]
    [Range(0f, 1f)] public float volume = 1f;

    [Tooltip("Wat er gebeurt als de video klaar is (alleen als Herhalen uit staat). Bijvoorbeeld: ProductieStates → GaNaarState.")]
    public UnityEvent naAfloop = new UnityEvent();

    /// <summary>De hoogte van een wandvideo in pixels. De breedte volgt uit de verhouding van de wand.</summary>
    public const int VideoHoogte = 1080;

    /// <summary>Het juiste formaat (breedte x hoogte in pixels) voor een video op wand 1-4.</summary>
    public static Vector2Int Formaat(int wand)
    {
        int breed = Mathf.RoundToInt(VideoHoogte * WandKalibratie.WandVerhouding(wand) / 2f) * 2;   // even getal (nodig voor .mp4)
        return new Vector2Int(breed, VideoHoogte);
    }

    static readonly HashSet<int> spelend = new HashSet<int>();

    /// <summary>Waar als er nu een video op wand 1-4 staat.</summary>
    public static bool ToontVideo(int wand) => spelend.Contains(wand);

    VideoPlayer speler;
    RenderTexture beeld;
    GameObject videoCanvas;
    Camera wandCamera;
    bool speelt;

    void Awake()
    {
        var f = Formaat(wand);
        beeld = new RenderTexture(f.x, f.y, 0) { name = "Video wand " + wand };
        beeld.Create();

        speler = gameObject.AddComponent<VideoPlayer>();
        speler.playOnAwake = false;
        speler.renderMode = VideoRenderMode.RenderTexture;
        speler.targetTexture = beeld;
        speler.aspectRatio = VideoAspectRatio.FitInside;   // verkeerde maat: passend, met zwarte randen
        speler.audioOutputMode = VideoAudioOutputMode.Direct;
        speler.loopPointReached += BijEinde;
        speler.prepareCompleted += BijKlaargezet;
        speler.errorReceived += (s, melding) => Melding.Fout("WandVideo", "Wand " + wand + ": " + melding);
    }

    void Start()
    {
        wandCamera = WandKalibratie.WandCamera(wand);
        if (wandCamera == null)
        {
            Melding.Waarschuwing("WandVideo", "Deze scene heeft geen camera Wand_" + wand + "; de video van wand " + wand + " kan nergens heen.");
            return;
        }
        MaakCanvas();
    }

    // Een plat vlak met de video, precies over het hele wandbeeld (achter de teksten van de wand)
    void MaakCanvas()
    {
        videoCanvas = new GameObject("Videobeeld wand " + wand, typeof(Canvas));
        videoCanvas.transform.SetParent(transform, false);
        var canvas = videoCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        WandKalibratie.RegistreerCanvas(canvas, wandCamera, 0.7f);

        var zwart = new GameObject("Zwart", typeof(RectTransform), typeof(Image));
        zwart.transform.SetParent(videoCanvas.transform, false);
        Vul((RectTransform)zwart.transform);
        zwart.GetComponent<Image>().color = Color.black;
        zwart.GetComponent<Image>().raycastTarget = false;

        var go = new GameObject("Video", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(videoCanvas.transform, false);
        Vul((RectTransform)go.transform);
        var raw = go.GetComponent<RawImage>();
        raw.texture = beeld;
        raw.raycastTarget = false;

        ZetLaag(videoCanvas, LayerMask.NameToLayer("UI"));
        videoCanvas.SetActive(speelt);
    }

    /// <summary>Speelt de video uit het vakje 'Video' op deze wand. De 3D-wereld verdwijnt van deze wand.</summary>
    public void Speel()
    {
        Speel(video);
    }

    /// <summary>Speelt een andere video op deze wand.</summary>
    public void Speel(VideoClip clip)
    {
        if (clip == null)
        {
            Melding.Waarschuwing("WandVideo", "Wand " + wand + ": geen video gekozen. Sleep een video in het vakje 'Video' van " + name + ".");
            return;
        }
        Leeg();
        speler.clip = clip;
        speler.isLooping = herhalen;
        speler.SetDirectAudioVolume(0, volume);
        speler.Play();
        ZetAan(true);
    }

    /// <summary>Stopt de video: deze wand toont weer de 3D-wereld.</summary>
    public void Stop()
    {
        if (speler != null) speler.Stop();
        ZetAan(false);
    }

    /// <summary>Zet de video even stil (of speelt hem verder als hij al stil stond).</summary>
    public void Pauzeer()
    {
        if (speler == null || !speelt) return;
        if (speler.isPlaying) speler.Pause(); else speler.Play();
    }

    void ZetAan(bool aan)
    {
        speelt = aan;
        if (aan) spelend.Add(wand); else spelend.Remove(wand);
        if (videoCanvas != null) videoCanvas.SetActive(aan);
        // Op deze wand de 3D-wereld niet tekenen zolang de video speelt
        WandKalibratie.ZetAlleenUI(wandCamera, "video", aan);
    }

    void BijEinde(VideoPlayer vp)
    {
        if (herhalen) return;
        naAfloop.Invoke();
    }

    void BijKlaargezet(VideoPlayer vp)
    {
        var f = Formaat(wand);
        float verhouding = (float)vp.width / Mathf.Max(1, vp.height);
        bool bijnaGoed = Mathf.Abs(verhouding - (float)f.x / f.y) <= 0.02f;
        // Bijna het juiste formaat (een paar pixels verschil): precies passend maken, anders zie je smalle zwarte randjes op de wand
        vp.aspectRatio = bijnaGoed ? VideoAspectRatio.Stretch : VideoAspectRatio.FitInside;
        if (!bijnaGoed)
            Melding.Waarschuwing("WandVideo", "Video '" + vp.clip.name + "' is " + vp.width + " x " + vp.height + " pixels. Voor wand " + wand +
                             " is het juiste formaat " + f.x + " x " + f.y + ". Hij wordt nu passend getoond, met zwarte randen.");
    }

    // Het videobeeld zwart maken, zodat je niet heel even de vorige video ziet
    void Leeg()
    {
        var oud = RenderTexture.active;
        RenderTexture.active = beeld;
        GL.Clear(false, true, Color.black);
        RenderTexture.active = oud;
    }

    void OnDisable()
    {
        if (speelt) Stop();
    }

    void OnDestroy()
    {
        spelend.Remove(wand);
        if (beeld != null) { beeld.Release(); Destroy(beeld); }
    }

    static void Vul(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void ZetLaag(GameObject go, int laag)
    {
        go.layer = laag;
        foreach (Transform t in go.transform) ZetLaag(t.gameObject, laag);
    }
}
