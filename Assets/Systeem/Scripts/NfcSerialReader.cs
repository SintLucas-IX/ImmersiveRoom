using System;
using System.Collections.Concurrent;
using System.IO.Ports;
using System.Threading;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Leest regels van de NFC-lezer (ESP32 + PN532) via een COM-poort en geeft ze door via events.
/// Met "Log To Console" aan verschijnen ze ook in de Console.
/// Werkt bekabeld (USB-poort van de ESP32) en draadloos (Bluetooth-poort "Uitgaand").
/// Zet dit component twee keer in de scene om beide tegelijk te testen, elk met een eigen poort.
///
/// Andere scripts reageren op de lezer via de events hieronder (bv. het dashboard, of een deur die opengaat):
///   reader.onTagTouched.AddListener(uid => ...);
/// Je kunt ze ook in de Inspector koppelen, zoals bij een Button.
///
/// Berichten van de ESP32 (één per regel):
///   HELLO:<naam>   lezer is opgestart of verbonden
///   TAG:<uid>      een tag raakt de lezer (aangeraakt)
///   GONE:<uid>     de tag is weg (losgelaten)
///   ERROR:<tekst>  er gaat iets mis op de ESP32 (bv. PN532 niet gevonden)
/// </summary>
public class NfcSerialReader : MonoBehaviour
{
    [Header("Verbinding")]
    [Tooltip("Naam voor in de Console, bv. USB of Bluetooth.")]
    public string label = "USB";

    [Tooltip("COM-poort, bv. COM5. Zie Apparaatbeheer, of rechtsklik op dit component > Toon COM-poorten.")]
    public string portName = "COM5";

    [Tooltip("Moet gelijk zijn aan de snelheid in de ESP32-code (Serial.begin).")]
    public int baudRate = 115200;

    [Tooltip("Seconden wachten voor een nieuwe poging als de poort niet open gaat of wegvalt.")]
    public float reconnectDelay = 2f;

    [Tooltip("Ook alle berichten in de Console tonen. Handig bij het zoeken naar fouten; het dashboard toont ze al.")]
    public bool logToConsole = false;

    [Header("Events")]
    [Tooltip("Een tag raakt de lezer. Geeft het nummer (UID) van de tag mee.")]
    public UnityEvent<string> onTagTouched = new UnityEvent<string>();

    [Tooltip("De tag is weggehaald. Geeft het nummer (UID) van de tag mee.")]
    public UnityEvent<string> onTagReleased = new UnityEvent<string>();

    [Tooltip("De verbinding of de foutmelding is veranderd (zie IsConnected en StatusText).")]
    public UnityEvent onStatusChanged = new UnityEvent();

    /// <summary>True als de COM-poort open is.</summary>
    public bool IsConnected { get; private set; }

    /// <summary>Korte uitleg van de toestand, voor op het scherm.</summary>
    public string StatusText { get; private set; } = "Starten...";

    /// <summary>Time.time van het laatste bericht van de lezer, of -1 als er nog niets binnenkwam.</summary>
    public float LastMessageTime { get; private set; } = -1f;

    // De seriële poort wordt op een aparte thread gelezen: ReadLine wacht, en dat mag Unity niet ophouden.
    // De thread zet regels in deze wachtrij; Update haalt ze eruit op de Unity-thread.
    readonly ConcurrentQueue<string> received = new ConcurrentQueue<string>();
    Thread readThread;
    volatile bool running;
    string lastError; // alleen gebruikt op de lees-thread

    void Start()
    {
        if (logToConsole) LogPortNames();
        running = true;
        readThread = new Thread(ReadLoop) { IsBackground = true, Name = "NFC " + label };
        readThread.Start();
    }

    void Update()
    {
        while (received.TryDequeue(out string line))
        {
            HandleLine(line);
        }
    }

    void OnDestroy()
    {
        running = false;
        if (readThread != null && readThread.IsAlive)
        {
            readThread.Join(1000);
        }
    }

    void HandleLine(string line)
    {
        // Elke regel is "SOORT:waarde"; zonder dubbele punt tonen we hem zoals hij is.
        int colon = line.IndexOf(':');
        string kind = colon >= 0 ? line.Substring(0, colon) : line;
        string value = colon >= 0 ? line.Substring(colon + 1) : "";

        // PORTOPEN en PORTERROR komen van de lees-thread hieronder, de rest van de ESP32.
        if (kind != "PORTOPEN" && kind != "PORTERROR")
        {
            LastMessageTime = Time.time;

            // Was de lezer al aan voordat de poort openging, dan komt er geen HELLO: het eerste bericht bewijst het ook.
            if (StatusText == PortOpenText)
            {
                SetStatus(true, "Lezer actief");
            }
        }

        switch (kind)
        {
            case "TAG":
                Log($"[NFC {label}] Aangeraakt: tag {value}");
                onTagTouched.Invoke(value);
                break;
            case "GONE":
                Log($"[NFC {label}] Losgelaten: tag {value}");
                onTagReleased.Invoke(value);
                break;
            case "HELLO":
                Log($"[NFC {label}] Lezer verbonden: {value}");
                SetStatus(true, $"Lezer {value} verbonden");
                break;
            case "ERROR":
                LogWarning($"[NFC {label}] Fout: {value}");
                SetStatus(IsConnected, $"Fout op de lezer: {value}");
                break;
            case "PORTOPEN":
                Log($"[NFC {label}] poort {portName} geopend, wachten op berichten");
                SetStatus(true, PortOpenText);
                break;
            case "PORTERROR":
                LogWarning($"[NFC {label}] Fout: poort {portName}: {value} (blijft elke {reconnectDelay} s opnieuw proberen)");
                SetStatus(false, $"Niet bereikbaar, probeert elke {reconnectDelay} s opnieuw");
                break;
            case "INFO":
                Log($"[NFC {label}] {value}");
                break;
            default:
                Log($"[NFC {label}] {line}");
                break;
        }
    }

    void Log(string message)
    {
        if (logToConsole) Debug.Log(message);
    }

    void LogWarning(string message)
    {
        if (logToConsole) Debug.LogWarning(message);
    }

    const string PortOpenText = "Poort open, wachten op berichten";

    void SetStatus(bool connected, string text)
    {
        IsConnected = connected;
        StatusText = text;
        onStatusChanged.Invoke();
    }

    // ---- Seriële poort (aparte thread) ----

    void ReadLoop()
    {
        while (running)
        {
            SerialPort port = null;
            try
            {
                port = new SerialPort(FullPortName(portName), baudRate)
                {
                    NewLine = "\n",
                    ReadTimeout = 500,
                };
                port.Open(); // Bluetooth: kan een paar seconden duren, en mislukt als de ESP32 uit staat.
                received.Enqueue("PORTOPEN:");
                lastError = null;

                while (running)
                {
                    try
                    {
                        string line = port.ReadLine().Trim();
                        if (line.Length > 0)
                        {
                            received.Enqueue(line);
                        }
                    }
                    catch (TimeoutException)
                    {
                        // Geen bericht binnen 500 ms: gewoon opnieuw wachten.
                    }
                }
            }
            catch (Exception e)
            {
                // Dezelfde fout niet elke 2 seconden opnieuw tonen.
                string error = "PORTERROR:" + e.Message;
                if (error != lastError)
                {
                    received.Enqueue(error);
                    lastError = error;
                }
            }
            finally
            {
                if (port != null && port.IsOpen)
                {
                    try { port.Close(); } catch { /* poort is al weg */ }
                }
            }

            if (running)
            {
                Thread.Sleep(TimeSpan.FromSeconds(reconnectDelay));
            }
        }
    }

    // Windows wil COM10 en hoger als \\.\COM10.
    static string FullPortName(string name)
    {
        if (name.StartsWith("COM", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(name.Substring(3), out int number) && number >= 10)
        {
            return @"\\.\" + name;
        }
        return name;
    }

    [ContextMenu("Toon COM-poorten")]
    void LogPortNames()
    {
        string[] ports = SerialPort.GetPortNames();
        Debug.Log($"[NFC {label}] COM-poorten op deze pc: {(ports.Length > 0 ? string.Join(", ", ports) : "geen")}");
    }
}
