/*
  NFC_Reader - ESP32 + PN532 (I2C)
  Meldt aan de pc wanneer een NFC-tag de lezer raakt en weer loslaat.
  Stuurt elk bericht tegelijk via USB (Serial) en Bluetooth Classic (SerialBT),
  zodat Unity bekabeld en draadloos kan testen zonder de ESP32 opnieuw te programmeren.

  Berichten (één per regel, 115200 baud):
    HELLO:NFC_demo   opgestart, of een Bluetooth-verbinding is gemaakt
    TAG:<uid>        een tag raakt de lezer
    GONE:<uid>       de tag is weg
    ERROR:<tekst>    er gaat iets mis (bv. PN532 niet gevonden)

  Aansluiten (PN532 -> ESP32):
    VCC -> 3V3     GND -> GND     SDA -> GPIO 21     SCL -> GPIO 22
  DIP-schakelaars op de PN532 op I2C zetten (meestal 1 = ON, 2 = OFF; zie de opdruk op de print).

  Nodig in de Arduino IDE:
    Board:       ESP32 Dev Module (Boards Manager: "esp32" van Espressif)
    Bibliotheek: Adafruit PN532 (Library Manager)
*/

#include <Wire.h>
#include <Adafruit_PN532.h>
#include <BluetoothSerial.h>

const char* DEVICE_NAME = "NFC_demo";   // Bluetooth-naam en naam in HELLO
const int SDA_PIN = 21;
const int SCL_PIN = 22;
const unsigned long RELEASE_MS = 300;   // zo lang geen tag gezien = losgelaten
const uint16_t READ_TIMEOUT_MS = 50;    // hoe lang de PN532 per keer zoekt

// I2C zonder IRQ- en RESET-draad (die zitten niet op de 4-pins header).
Adafruit_PN532 nfc(-1, -1, &Wire);
BluetoothSerial SerialBT;

String currentTag = "";                 // tag die nu op de lezer ligt ("" = geen)
unsigned long lastSeen = 0;             // millis() waarop die tag het laatst gezien is
bool btWasConnected = false;

// Stuur een regel naar USB en, als er een Bluetooth-verbinding is, ook naar Bluetooth.
void sendLine(const String& line) {
  Serial.println(line);
  if (SerialBT.hasClient()) {
    SerialBT.println(line);
  }
}

String uidToHex(const uint8_t* uid, uint8_t length) {
  String hex = "";
  for (uint8_t i = 0; i < length; i++) {
    if (uid[i] < 0x10) hex += "0";
    hex += String(uid[i], HEX);
  }
  hex.toUpperCase();
  return hex;
}

// Zoek de PN532; blijft het opnieuw proberen tot hij antwoordt.
void startPN532() {
  while (true) {
    nfc.begin();
    uint32_t version = nfc.getFirmwareVersion();
    if (version) {
      nfc.SAMConfig();  // normale leesmodus
      sendLine("HELLO:" + String(DEVICE_NAME));
      return;
    }
    sendLine("ERROR:PN532 niet gevonden, controleer draden en DIP-schakelaars (I2C)");
    delay(2000);
  }
}

void setup() {
  Serial.begin(115200);
  SerialBT.begin(DEVICE_NAME);
  Wire.begin(SDA_PIN, SCL_PIN);
  delay(200);
  startPN532();
}

void loop() {
  // Nieuwe Bluetooth-verbinding: laat Unity weten dat de lezer er is.
  bool btConnected = SerialBT.hasClient();
  if (btConnected && !btWasConnected) {
    delay(100);
    sendLine("HELLO:" + String(DEVICE_NAME));
  }
  btWasConnected = btConnected;

  uint8_t uid[7];
  uint8_t uidLength = 0;
  bool found = nfc.readPassiveTargetID(PN532_MIFARE_ISO14443A, uid, &uidLength, READ_TIMEOUT_MS);

  if (found) {
    String tag = uidToHex(uid, uidLength);
    if (tag != currentTag) {
      if (currentTag != "") {
        sendLine("GONE:" + currentTag);  // andere tag zonder tussenpauze
      }
      sendLine("TAG:" + tag);
      currentTag = tag;
    }
    lastSeen = millis();
  } else if (currentTag != "" && millis() - lastSeen > RELEASE_MS) {
    sendLine("GONE:" + currentTag);
    currentTag = "";
  }
}
