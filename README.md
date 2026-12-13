# Immersive Room – template

Startproject (Unity) voor de **Immersive Room** van IX SintLucas: een ruimte met **4 wanden en 4 beamers**.
Je bouwt een beleving in Unity; elke wand toont wat de camera voor die wand ziet. Een vijfde scherm is het
**regiescherm** (*Immersive Room Control*): daarop zie je alle vier de wanden naast elkaar, de verbonden apparaten, en in
welke state de productie is met alle toetsen en knoppen.

**Je hebt de Immersive Room niet nodig om te werken.** Druk op je eigen laptop gewoon op **Play**: het Game-venster toont
dan de vier wanden naast elkaar, precies zoals ze in de Immersive Room op de beamers komen (de **simulatie**).
Alleen de echte test doe je in de Immersive Room zelf.

## Openen

1. Open het project met **Unity 6000.3.28f1** (via Unity Hub: *Add project from disk*).
2. De scene **ImmersiveRoom-Demo** opent vanzelf (`Assets/ImmersiveRoom/Scenes`).
3. Druk op **Play**. Het **Game**-venster (*Display 1*) toont de vier wanden naast elkaar, van links naar rechts
   **wand 1, 2, 3, 4**: zo lopen ze in elkaar over, zoals je om je heen kijkt (wand 4 sluit weer aan op wand 1). Eronder staat in welke state je bent.
   Tip: maak het Game-venster breed (bv. *Free Aspect* of *16:9*) en klik erin, anders komen je toetsen niet aan.

## Hoe werkt het?

| Onderdeel in de scene | Wat het doet |
|---|---|
| **Wanden (camera's)** | Vier camera's (`Wand_1` t/m `Wand_4`) in het midden van de kamer, elk kijkt naar één wand. Elke wand heeft een **Tekst** (staat uit). Plus **Video wand 1** t/m **4**: een video op die wand, in plaats van de 3D-wereld. |
| *(regiescherm)* | Hoef je niet zelf te maken: het staat er vanzelf in elke scene. Zie hieronder. |
| **Productie** | Het script **ProductieStates**: je verhaal of puzzel, in states. Plus de **werelden** (Wereld Blokken, Vrolijk, Spacey, Mondriaan en 3D-demo), de **Wereldwisselaar**, vloer, licht en geluid. |

### Het regiescherm: Immersive Room Control

Op het scherm van de pc (in de Editor: het Game-venster *Display 1*) staat vanzelf:

- bovenaan de **vier wanden** naast elkaar (wand 1, 2, 3, 4), zoals ze op de beamers komen;
- links **Verbonden apparaten**: een **systeemdiagram** van de opstelling. Bovenaan de pc, met lijnen naar de beamers (één per
  wand), de SteamVR-apparaten (base stations, Vive Tracker, controllers met batterij) en elk toetsenbord, ESP32/Arduino of
  NFC-lezer dat aan de pc hangt. Doorgetrokken lijn = kabel, stippellijn = draadloos (Bluetooth, tracking). Licht = werkt,
  oranje = half (bv. tracker nog niet ingemeten), grijs = niet verbonden. Een toetsenbord dat net een toets stuurde, licht even
  groen op. Onder het diagram de details (serienummer, plek, kenmerk van elk toetsenbord);
- rechts de **state** waarin de productie is, met daaronder de **controls**, per apparaat: **Keys** (toetsen), de controllers
  (bv. **Knuckles**) en **NFC**. Links het knopje, rechts wat het doet. Wat in deze state niets doet, is grijs, met de state
  waarin het wel werkt, bv. *Blok A verdwijnt (state 1)*. Daarnaast de toetsen van de **regie** zelf (F3, F4, F7, ...); ook die
  zijn grijs als ze nu niet kunnen (bv. F12 zonder beamers, F7 zonder tracker).

**Eigen namen voor apparaten (docent).** Elk toetsenbord dat de pc ooit zag, staat met zijn vaste kenmerk (Bluetooth-adres,
of VID/PID bij USB) in `C:\Users\Public\ImmersiveRoom\apparaten.json`. Vul daar bij `"naam"` een eigen naam in, bv.
`"Knoppenkast"` of `"NFC-lezer"`: het regiescherm toont dan die naam. Opnieuw bouwen is niet nodig (wel de productie herstarten).

### States: je storyboard

De productie bestaat uit **states**. Een state is een plaatje uit je storyboard.
In elke state kan een **toets** (of een **NFC-tag**) iets laten gebeuren, en de productie naar een volgende state brengen.
Dezelfde toets mag in een andere state iets anders doen. Zo maak je een verhaal, een beleving of een puzzel.

Alles stel je in bij **Productie → ProductieStates** in de Inspector:

- **Bij Binnenkomen**: wat er gebeurt zodra de productie in deze state komt (bv. object aan, geluid afspelen).
- **Toetsen**: per regel een toets *of* een NFC-code, de **Acties** die dan gebeuren, en of de productie naar een
  **Volgende State** gaat.
- Acties toevoegen: klik op **+**, sleep een object in het vakje, en kies wat het moet doen, bijvoorbeeld
  `GameObject → SetActive`, `AudioSource → Play` of `WandVideo → Speel`.

Het voorbeeld in de demo:

**SPATIE** (of de **trigger rechts** op een controller) gaat altijd naar de volgende state; na de laatste state begint het
weer bij 0. De **trigger links** gaat terug naar de vorige state (in state 0 doet hij niets).
Knop **A** en **B** op een controller doen hetzelfde als de toetsen **A** en **B**.

| State | Toetsen en knoppen |
|---|---|
| 0 Wachten op bezoeker | tekstblok "Druk op SPATIE"; **SPATIE / trigger rechts** start de beleving |
| 1 Wereld Blokken A en B | **A**: blok A verdwijnt; **B**: blok B springt; **D** computergeluid; **SPATIE / trigger rechts** naar wereld Vrolijk |
| 2 Wereld Vrolijk | **SPATIE / trigger rechts** naar wereld Spacey |
| 3 Wereld Spacey | een nevel van stromende kleuren, lichtbanden, linten en sterrenstof; **SPATIE / trigger rechts** naar wereld Mondriaan |
| 4 Wereld Mondriaan | op alle wanden worden steeds nieuwe verfvlakken over de oude heen geschilderd; **SPATIE / trigger rechts** naar wereld 3D-demo |
| 5 Wereld 3D-demo | in 3D, met een **rood/blauw-brilletje**; **A**: deeltjes om je heen; **B**: aanval, objecten vliegen langs je; **SPATIE / trigger rechts** video op wand 1 |
| 6 Video op wand 1 | **SPATIE / trigger rechts** video's op alle vier de wanden |
| 7 Video op alle wanden | **SPATIE / trigger rechts** opnieuw beginnen |

(**A** en **B** zijn hier de toets én de knop op de controller.) In elke state: **trigger links** = terug.

Een knop op een controller koppel je net als een toets: kies bij een toetsactie in de Inspector een **Knop**
(A, B, trigger of grip; links, rechts of allebei). De controllers (bv. Valve Index) werken via SteamVR, net als de tracker.
Gewoonte voor bezoekers: **trigger rechts** (wijsvinger) = verder, **trigger links** = terug, **A** en **B** = hetzelfde als de
toetsen A en B. Terug naar de vorige state: actie **ProductieStates → VorigeState** (zie *In elke state* in de demo).

Liever programmeren? Kijk naar `Assets/Systeem/Scripts/VoorbeeldStatesInCode.cs`.

### Je eigen script aan een toets hangen

Elke methode die **`public void`** is, kun je aan een toets hangen. Zo werkt blok A in de demo
(`Assets/ImmersiveRoom/Scripts/Voorbeelden/BlokVerdwijnt.cs`):

```csharp
using UnityEngine;

public class BlokVerdwijnt : MonoBehaviour
{
    public void Verdwijn()
    {
        gameObject.SetActive(false);   // dit object uitzetten
    }
}
```

1. Maak je script in `Assets/ImmersiveRoom/Studenten/<Voornaam>` (rechtermuisknop → **Create → MonoBehaviour Script**).
   De naam van het bestand en van de class moeten gelijk zijn.
2. Schrijf een methode met `public void` ervoor, zoals `Verdwijn()` hierboven.
3. Zet het script op een object in je scene (sleep het erop, of **Add Component**).
4. Ga naar **Productie → ProductieStates**, klap de state open waarin het moet werken en klik bij **Toetsen** op **+**.
   Kies de **Toets** en zet **Naar Andere State** uit als de productie in deze state moet blijven.
5. Klik bij **Acties** op **+**, sleep het object met je script in het vakje en kies **JouwScript → JouwMethode ()**.

Druk op Play en op je toets: je methode wordt uitgevoerd. De state machine hoef je niet aan te passen.

Meer voorbeelden in `Assets/ImmersiveRoom/Scripts/Voorbeelden`:

| Script | Wat | In de demo |
|---|---|---|
| **BlokVerdwijnt** | `Verdwijn ()` en `Verschijn ()`: object uit en aan | toets **A** (blok A); bij binnenkomen in wereld Blokken A en B komt blok A terug |
| **BlokSpringt** | `Spring ()`: 1 meter omhoog, de zwaartekracht (Rigidbody) laat hem terugvallen | toets **B** (blok B) |
| **WereldWisselaar** | `GaNaar (GameObject)`: naar zwart, andere wereld aan, weer licht | toets **C** |

### Werelden: meer belevingen in één scene

Een **wereld** is een leeg GameObject met de hele omgeving eronder (blokken, lampen, geluid). In de demo:
**Wereld Blokken**, **Wereld Vrolijk**, **Wereld Spacey**, **Wereld Mondriaan** en **Wereld 3D-demo** onder **Productie**. Er staat altijd één wereld aan; wisselen is de oude uit
en de nieuwe aan (`SetActive`). Dat gaat veel sneller dan een andere Unity-scene laden, en je state machine,
wanden en regiescherm blijven gewoon doorlopen.

- Zet al je werelden in de lijst **Werelden** van **Productie → Wereldwisselaar**.
- In een state: **+** bij de acties, sleep **Wereldwisselaar** in het vakje, kies `WereldWisselaar → GaNaar (GameObject)`
  en sleep de nieuwe wereld in het vakje eronder.
- **Fade Tijd**: hoe lang het zwart worden duurt (en het weer licht worden). Alle vier de wanden gaan tegelijk.
- **WereldSfeer** (`Assets/ImmersiveRoom/Scripts/WereldSfeer.cs`): zet dit op het object van een wereld. Zodra de wereld
  aangaat, krijgt hij zijn eigen omgevingslicht, achtergrond, mist, hoofdlicht en eventueel **3D** (rood/blauw-brilletje).
  Zo kan de ene wereld donker en mistig zijn en de volgende licht.

Voorbeeldwerelden in de demo (alles zelf gemaakt, zonder betaalde assets; code en shaders in `Assets/ImmersiveRoom/Werelden`).
De nummers 3 en 4 ontbreken hier: die werelden (kerk, onder water) gebruiken betaalde pakketten en staan niet in deze template.

| Wereld | Hoe het werkt |
|---|---|
| **5 Spacey** | Een grote bol om de bezoeker met de shader `SpaceyNevel` (stromende ruis, langzaam verschuivende kleuren, lichtbanden), lichtende linten (`SpaceyLinten`, Trail Renderers) en sterrenstof (Particle System). Klank: zelf gemaakt. |
| **6 Mondriaan** | Op elke wand een doek (`MondriaanWand`) dat precies op de wand past. Om de paar seconden schildert een kwast een nieuw vlak (rood, geel, blauw, wit, grijs of zwart, met zwarte rand) over het oude heen. Shader `MondriaanDoek` geeft canvas, kwaststreken en barstjes. |
| **7 3D-demo** | De gangen met aanvliegende objecten uit de scene `ImmersiveRoom-3D-Demo`, als wereld. **WereldSfeer** zet 3D aan zolang deze wereld aan staat. |

### Toetsen komen van een toetsenbord, ESP32, Arduino of NFC-lezer

- Voor Unity is alles **gewone toetsenbordinvoer**: een (Bluetooth-)toetsenbord, een ESP32 of Arduino die zich als
  toetsenbord voordoet, of een **USB-NFC-lezer** in toetsenbordmodus.
- Een NFC-lezer typt de **code van de tag** en daarna Enter. Scan je tag: de code staat op het regiescherm
  (*Laatste NFC-code*) en in de Console. Kopieer die naar **Nfc Code** in de Inspector.
- Toetsen die heel snel achter elkaar komen (zoals een NFC-lezer typt) worden als NFC-code gezien en niet als losse toetsen.
  Een losse toets wordt daarom 0,08 seconde later uitgevoerd.
- Het venster van de productie moet **actief** zijn (aangeklikt), anders komen de toetsen niet aan.

### Een figuurtje op de NFC-lezer, en een tag die "verder" betekent

Handig voor een **3D-geprint figuurtje** met een NFC-sticker in de voet (zoals Skylanders): zet het op de lezer en het
karakter verschijnt op de wand. De demo heeft een **Figuur (voorbeeld)** in **Wereld Blokken**: daar laat **Tag 1**
(code `01171202`, vervang die door de code van jouw tag) of toets **F** het zien, en **weghalen** van de tag of toets **G**
haalt het weg. Het figuur hangt onder Wereld Blokken, dus het verdwijnt ook als je die wereld verlaat.
Het script **Draaien** laat het figuur ronddraaien.

Onder **In Elke State** zet je toetsen of NFC-tags die **altijd** werken, in welke state de productie ook is. In de demo:
**Tag 2** (code `1A060302`) = **verder**, net als trigger rechts (Acties → *ProductieStates → Verder*).

- **Bij Weghalen** (vinkje per actie): de actie gebeurt als de tag wordt **weggehaald** in plaats van neergelegd.
  Dat werkt alleen met de ESP32-lezer hieronder; een USB-lezer in toetsenbordmodus merkt het weghalen niet.

### NFC-lezer met een ESP32 (USB of Bluetooth)

Naast een USB-NFC-lezer in toetsenbordmodus kan ook een **ESP32 met een PN532-lezer** de tags lezen. Die meldt ook het
**weghalen**, en werkt met een kabel (USB) of draadloos (Bluetooth, op een powerbank).

- **Hardware**: ESP32 (WROOM-32, met Bluetooth Classic) en een PN532 (bv. HW-147) op I2C: VCC → 3V3, GND → GND,
  SDA → D21, SCL → D22; schakelaartjes op de PN532 op I2C (1 = ON, 2 = OFF). De code staat in de map
  `Arduino/NFC_Reader` van deze repo (bibliotheek *Adafruit PN532*, board *ESP32 Dev Module*).
- **Windows**: heeft de ESP32 geen COM-poort, installeer dan de **CP210x-driver** van Silicon Labs. Voor Bluetooth koppel
  je **NFC_demo** in de Bluetooth-instellingen; gebruik de COM-poort **Uitgaand** (zie *Meer Bluetooth-instellingen →
  COM-poorten*). "Niet verbonden" in Windows is normaal zolang de productie niet draait.
- **Unity**: het object **NFC-lezer ESP32** heeft een lezer *USB* en een lezer *Bluetooth* (**NfcSerialReader**). Vul bij
  **Port Name** de COM-poorten van jouw pc in (staan op COM5 en COM6). *On Tag Touched* en *On Tag Released* zijn
  gekoppeld aan **ProductieStates → NfcAangeraakt / NfcWeggehaald**, dus Nfc Code en Bij Weghalen werken vanzelf.
  Een lezer die niet aangesloten is, probeert het elke 2 seconden opnieuw; dat kan geen kwaad.
- Zet **Log To Console** aan als je wilt zien wat de lezer binnenkrijgt.

### Optie: 3D met een rood/blauw-brilletje (anaglyph)

Klik op **Wanden (camera's)** en zet bij **Anaglyph 3D** het vinkje **Aan**, of druk tijdens het spelen op **F3**.
Elke wand toont dan een 3D-beeld voor een brilletje met **rood glas links**. Kies bij **Bril**:
*Rood Cyaan Grijs* (rustigst en lichtst, aanrader), *Rood Cyaan Kleur* (houdt de sfeer), *Rood Cyaan Dubois*
(kleur met minder spookbeelden) of *Rood Blauw* (voor een brilletje met een blauw glas).

- **Oogafstand**: hoe sterk het 3D-effect is (normaal 0.065).
- **Focus Afstand**: op die afstand (in meter) ligt iets precies *op* de wand. Verder weg ligt achter de wand
  (rustig, de wand is een raam), dichterbij komt naar je toe (wow, maar vermoeiend als het te veel is).
- **Helderheid** en **Gamma**: maak het beeld lichter als het door het brilletje te donker is.
- Het regiescherm toont hetzelfde 3D-beeld als de wanden (zonder brilletje zie je dan rood/blauw).
- Elke wand wordt dan drie keer getekend: bij een zware scene kan het trager worden.

**Zo wordt 3D mooi:**

| Doe wel | Doe niet |
|---|---|
| Lichte achtergrond en lichte kleuren | Grote vlakken in felrood of felblauw (die ziet één oog bijna niet) |
| Textuur en randen op alles (schaakbord, stenen, patronen) | Effen vlakken zonder textuur (daar zie je geen diepte) |
| Veel kleine dingen op verschillende afstanden (deeltjes!) | Alles op dezelfde afstand |
| Dingen die op je af komen, af en toe | Alles de hele tijd vlak voor je neus |

Kijk naar de scene **ImmersiveRoom-3D-Demo**: een grote hal met zuilen en deuropeningen; objecten vliegen rond en langs je heen, van wand naar wand, en deeltjes wervelen om je heen
(SPATIE: rust → deeltjes → aanval → rust). Daar staat 3D meteen aan.

### Video op een wand

Een wand kan een **video** tonen in plaats van de 3D-wereld. Je kiest per state: op sommige wanden video, op andere de
3D-wereld, of op alle vier video. Een wand met video tekent de 3D-wereld niet (dat scheelt rekenwerk); teksten op de wand
blijven wel zichtbaar.

**1. Maak je video in het juiste formaat.** Dan vult hij precies de hele wand:

| Wand | Waar | Breedte × hoogte (pixels) |
|---|---|---|
| 1 | bij de pc | **1256 × 1080** |
| 2 | links | **1308 × 1080** |
| 3 | achterwand | **1256 × 1080** |
| 4 | rechts, met de ingang | **1308 × 1080** |

Exporteer als `.mp4` (H.264). Een paar pixels verschil maakt niet uit (dan vult hij de wand precies). Een video met een
duidelijk andere maat wordt passend getoond, met zwarte randen, en de Console zegt
welk formaat het moet zijn. In `Assets/ImmersiveRoom/Video` staat per wand een **testvideo** in het juiste formaat.

**2. Zet hem in het project** (`Assets/ImmersiveRoom/Video`) en sleep hem bij **Wanden (camera's) → Video wand 1** in het
vakje **Video**. Daar kies je ook **Herhalen** (steeds opnieuw) en het **Volume**.

**3. Start en stop hem vanuit een state.** Klik bij de acties op **+**, sleep **Video wand 1** in het vakje en kies:

| Actie | Wat |
|---|---|
| `WandVideo → Speel ()` | de video uit het vakje **Video** |
| `WandVideo → Speel (VideoClip)` | een andere video: sleep die in het vakje eronder |
| `WandVideo → Stop ()` | weer de 3D-wereld op deze wand |
| `WandVideo → Pauzeer ()` | even stilzetten, nog een keer = verder spelen |

**Na Afloop** (bij **Video wand n**): wat er gebeurt als de video klaar is, als **Herhalen** uit staat. Bijvoorbeeld
`ProductieStates → GaNaarState` met het nummer van de volgende state.

## De wanden en de beamers

Van bovenaf gezien, met de klok mee (links/rechts gezien vanaf de pc, de ruimte in kijkend):

| Wand | In de ruimte | Camera |
|---|---|---|
| 1 | de wand waar de pc tegenaan staat | `Wand_1` |
| 2 | links | `Wand_2` |
| 3 | achterwand (tegenover de pc) | `Wand_3` |
| 4 | kleine wand rechts, met de ingang | `Wand_4` |

In Unity hoef je verder niets te doen. **Simulatie of beamers?** In de Editor is het altijd de simulatie. Een build (`.exe`)
kiest zelf: op de pc van de Immersive Room (5 schermen) gaat elke wand naar zijn beamer en is het eerste scherm het
regiescherm; op een laptop is het de simulatie. Forceren kan met de startoptie `-simulatie` of `-beamers`.

**De ingang (wand 4).** Wand 4 is als muur maar ± 2,4 m breed; links ervan (naast wand 3) zit de ingang. De beamer van wand 4
schijnt wel over de hele breedte (3,27 m, zodat wand 4 netjes aansluit op wand 3), maar het stuk van de ingang blijft altijd
zwart, ook op het regiescherm. Zet dus niets belangrijks in het linkerdeel van wand 4. In de video van wand 4 (1308 × 1080) is
dat de linker **330 pixels**. De breedte van de muur (2,445 m, op de beamer afgesteld) staat in `wandkalibratie.json` bij `ruimte` → `breedteWand4` (0 = geen ingang).

De template kent de Immersive Room op school al: de maten (gemeten met de tracker: wand 1/3 3,14 m, wand 2/4 3,27 m; muur wand 4 2,445 m, hoogte 2,70 m, ooghoogte 1,65 m),
welke beamer welke wand is, en de kalibratie (25-11-2026). Die staan in `Assets/StreamingAssets/ImmersiveRoom/`. Elke wand krijgt
daarmee precies het stuk van de virtuele wereld dat je vanuit het midden van de ruimte door die wand zou zien, zodat objecten
naadloos over de hoeken lopen. Een build start daar meteen mee.

**Docent: opnieuw kalibreren (F9, alleen in de build)**
Op elke hoek verschijnt een paal met blokjes en bollen. Wand 4 is het ijkpunt: stel **wand 1** bij tot de paal op de hoek 4-1
aansluit, **Tab**, dan **wand 2** (hoek 1-2), **Tab**, dan **wand 3** (hoek 2-3). Pijltjes = de inhoud van de wand met het gele
kader verschuiven, **+ / -** = groter / kleiner (Shift = grote stappen, Ctrl = kleine), R = deze wand terug, **Enter** = opslaan,
Esc = stoppen zonder opslaan. Bewaard in `C:\Users\Public\ImmersiveRoom\wandkalibratie.json` (gaat voor de standaard).

**Docent: welke beamer is welke wand? (F12, alleen in de build)**
Windows nummert de beamers in een eigen volgorde. Druk in de build op **F12**: elke beamer toont een grote letter
(A t/m D). Het regiescherm vraagt per wand welke letter erop staat. De indeling wordt bewaard in
`C:\Users\Public\ImmersiveRoom\wandindeling.json` en geldt voor elke build op die pc. Backspace = vorige stap, Esc = stoppen.
Staat er linksonder op het regiescherm een rode balk "Wandindeling niet ingesteld", dan is dit nog niet gedaan.

**Docent: het beamerbeeld op de wand leggen (F11, alleen in de build, zelden nodig)**
Alleen als een beamer verschoven is en zijn beeld niet meer precies op de wand valt. Unity vervormt het beeld; de beamers
zelf blijven zoals ze zijn. Eén wand tegelijk krijgt een testbeeld, de andere zijn zwart.

| Toets | Wat |
|---|---|
| 1-4 | hoek kiezen (1 linksboven, 2 rechtsboven, 3 rechtsonder, 4 linksonder) |
| pijltjes | hoek verschuiven (Shift = 20 pixels, Ctrl = 1 pixel) |
| T | testbeeld of content tonen |
| PageUp / PageDown | de inhoud van deze wand omhoog / omlaag |
| R | hoeken van deze wand terug |
| Tab / Shift+Tab | volgende / vorige wand |
| Enter / Esc | opslaan / stoppen zonder opslaan |

Studenten hoeven met F9, F11 en F12 niets te doen.

**Starten met opties:** `ImmersiveRoom.exe -scene ImmersiveRoom-3D-Demo` opent meteen de 3D-demo; `-kalibratie` start meteen F9;
`-kleurtest` start de kleurtest voor de 3D-brillen (F8); `-simulatie` of `-beamers` kiest de weergave.

## Vive Tracker: waar is de bezoeker?

In de Immersive Room hangen twee **HTC Vive Base Stations**. De bezoeker draagt een **Vive Tracker** aan een hoofdband;
de tracker praat via een USB-dongle met de regie-pc. Het systeem leest de tracker uit via **SteamVR** (zonder bril).
Op het regiescherm staat onder **Verbonden apparaten** of de tracker gevonden is, met de plek of de reden.
Zonder SteamVR of tracker (bv. op je laptop) loopt alles gewoon door.

**In je eigen script:**

```csharp
if (Tracker.Gevonden)
{
    Vector3 plek = Tracker.Positie;   // in de 3D-wereld: x naar wand 2, z naar wand 1, y omhoog, vloer = 0
    float hoogte = Tracker.VanafHoek.y;
}
```

| | Wat |
|---|---|
| `Tracker.Gevonden` | `true` als de tracker nu gevolgd wordt |
| `Tracker.Positie` | plek in de 3D-wereld (dezelfde assen als de wandcamera's, midden van de kamer = 0) |
| `Tracker.VanafHoek` | meter vanaf de **hoek wand 1 / wand 2 op de vloer**: `x` = afstand tot wand 2, `y` = hoogte, `z` = afstand tot wand 1 |
| `Tracker.Rotatie` | draaiing van de tracker |
| `Tracker.Gekalibreerd` | `true` als de ruimte is ingemeten (F7) |
| `Tracker.Links`, `Tracker.Rechts` | de controllers (bv. Valve Index), elk met `.Gevonden`, `.Positie`, `.VanafHoek` en `.Rotatie` |

**Controllers.** Twee controllers (bv. Valve Index) worden ook gevolgd, als ze aan staan en in SteamVR gekoppeld zijn
(elke controller een eigen dongle). Het regiescherm toont per hand: gevonden (met de plek en de batterij) of *ziet de
base stations niet*; een controller die uit staat, staat er niet. Voorbeeld: `if (Tracker.Rechts.Gevonden) { Vector3 hand = Tracker.Rechts.Positie; }`

**Inmeten (docent, eenmalig, F7).** Druk **F7** en volg het regiescherm. Leg de tracker telkens plat op de vloer en druk
**F7**: (1) in de hoek **wand 4 / wand 1**, tegen beide muren; (2) in de hoek **wand 2 / wand 3**, tegen beide muren;
(3) ongeveer **halverwege wand 2**, tegen de muur. Het nulpunt (hoek wand 1 / wand 2) rekent het systeem zelf uit: daarboven
hangt een base station, dat niet recht naar beneden kijkt. Het resultaat (ook de gemeten breedte van wand 1 en 2) staat op het
regiescherm en wordt bewaard in
`C:\Users\Public\ImmersiveRoom\trackerkalibratie.json`. **Esc** stopt het inmeten.
Leg de tracker met het lampje naar boven. SteamVR meet het midden van de onderkant; dat ligt een straal (Vive Tracker 5 cm,
Tracker 3.0 3,75 cm) van beide muren af, en daar rekent het systeem zelf mee. Het regiescherm toont tijdens het inmeten of de
tracker gevolgd wordt. Net neergelegd ziet hij de base stations soms even niet: na F7 wacht het systeem tot 10 seconden.
Ga zelf niet tussen de tracker en de base stations staan.

**Experiment: het beeld volgt het hoofd (motion parallax, F4).** Normaal rekent het systeem het beeld uit vanaf één vast
punt: het midden van de ruimte op 1,65 m. Draagt de bezoeker de tracker op een **hoofdband**, dan kan het beeld elk frame
vanaf de plek van de ogen van de drager worden uitgerekend. Beweeg je dan je hoofd, dan verschuiven dichtbije dingen sneller dan verre,
net als in het echt. Met één oog dicht geeft dat een sterk 3D-gevoel. Het klopt alleen voor de drager: anderen zien het
beeld meebewegen.
- **F4** = aan/uit (zo vergelijk je vast en meebewegend). Startoptie `-parallax` zet het meteen aan.
- **Shift+F4** = ijken: de drager staat stil en kijkt recht naar wand 1. Daarna weet het systeem hoe de tracker op het hoofd
  zit (standaard: 12 cm boven en 8 cm achter de ogen; aan te passen in `C:\Users\Public\ImmersiveRoom\hoofdtracking.json`).
- Zonder tracker (Editor, laptop) beweegt een denkbeeldig hoofd heen en weer, zodat je het effect op het regiescherm ziet.
- Het werkt het best met dingen **dichtbij** (0,3-2 m van de kijker, tussen ± 1 en 2,5 m hoogte: vloer en plafond worden niet
  geprojecteerd) voor een verre achtergrond.

**SteamVR klaarzetten op de regie-pc (docent, eenmalig):**

1. Installeer **Steam** en daarin **SteamVR**. Steek de dongle in de pc, zet de tracker aan en koppel hem
   (SteamVR → menu → *Devices* → *Pair Controller*). Zet de base stations aan.
2. SteamVR wil normaal een bril. Zet dat uit: sluit SteamVR, open `C:\Program Files (x86)\Steam\config\steamvr.vrsettings`
   en zet in het blok `"steamvr"`: `"requireHmd" : false,` `"forcedDriver" : "null",` `"activateMultipleDrivers" : true,`
3. Zet de lege bril-driver aan: in
   `C:\Program Files (x86)\Steam\steamapps\common\SteamVR\drivers\null\resources\settings\default.vrsettings`
   bij `"driver_null"`: `"enable" : true`.
4. Start SteamVR. Het regiescherm moet nu **gevonden** tonen. Staat er *SteamVR wil een bril*, dan klopt stap 2 of 3 niet.

SteamVR hoeft niet eerst te draaien: de productie zoekt elke 5 seconden opnieuw. Sluit je SteamVR af, dan loopt de
productie gewoon door (status *SteamVR draait niet*).

## Je eigen scene uit een ander project (bv. je kermis of je Hygge-beleving)

1. In je **eigen project**: klik in het **Project**-venster met de rechtermuisknop op je map
   (bv. `Assets/VR-Basics/Studenten/<Voornaam>`) → **Export As Asset Package...**
   Zet **Include all scripts** **uit**, vink alleen jouw spullen aan en klik **Export**.
2. In **dit project**: **Assets → Import Package → Custom Package...**, kies je `.unitypackage` en klik **Import**.
3. Sleep je objecten (of prefab) in de scene onder **Productie → Wereld Blokken** (of maak er een eigen wereld van, zie *Werelden*),
   en verwijder de demo-blokken.
4. VR-onderdelen (XR Origin, controllers, grab-scripts) werken hier niet: in de Immersive Room is er geen bril.
   Laat ze weg bij het exporteren.

## Mappen

| Map | Inhoud |
|---|---|
| `Assets/ImmersiveRoom/` | **Van jou**: scenes, materialen, audio, video, en `Studenten/<Voornaam>` voor je eigen werk. |
| `Assets/Systeem/` | **Niet aankomen**: de scripts die de wanden, het regiescherm, de beamers, de video's en de tracker regelen. |

## Bronnen

Geluiden: CC0 (Kenney), zie `Assets/ImmersiveRoom/Audio/BRONNEN.md`.

`openvr_api.dll` (voor de Vive Tracker): OpenVR SDK van Valve, BSD-licentie, zie `Assets/Systeem/Plugins/x86_64/openvr_api-LICENSE.txt`.

Iconen van het regiescherm: Lucide (ISC) en Tabler Icons (MIT), plus eigen tekeningen, zie `Assets/Systeem/Resources/Iconen/LICENSE-iconen.txt`.
