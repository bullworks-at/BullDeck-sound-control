# Sound Control für BullDeck

*[English version](README.en.md)*

Ein Plugin im **Stream-Deck-Plugin-Format** für [BullDeck](https://github.com/bullworks-at/bulldeck). Es steuert den Ton von Windows. Die Tasten zeigen dabei immer den aktuellen Zustand, auch wenn du die Lautstärke über Windows, die Tastatur oder eine App änderst.

**Läuft nur unter Windows** (10/11).

| Aktion | Was sie macht | Was die Taste zeigt |
|---|---|---|
| **Lautstärke** | Gesamtlautstärke lauter, leiser, stumm an/aus oder auf einen festen Wert | Pegel in % mit Balken bzw. „Stumm“ mit durchgestrichenem Lautsprecher; bei *stumm an/aus* nur das Symbol (und „Stumm“), ohne % und Balken |
| **Lautstärke einer App** | dasselbe für ein einzelnes Programm, z. B. Spotify, Teams oder einen Browser | Name der App und ihren Pegel; „aus“, wenn sie gerade nicht läuft |
| **Mikrofon** | stumm an/aus, stumm schalten, einschalten oder *sprechen, solange gedrückt* | „An“ auf rotem Hintergrund, wenn ein Programm das Mikrofon gerade benutzt (z. B. Teams im Anruf); „Aus“ ohne Hintergrund, wenn es keines benutzt; „Stumm“ auf grünem Hintergrund |
| **Ausgabegerät** | zum nächsten Gerät wechseln (z. B. Lautsprecher ↔ Headset) oder ein bestimmtes Gerät einstellen | Symbol (wählbar) und das Gerät bzw. der Anzeigetext |
| **App auswählen** | wählt eine App, auf die dann die Lautstärke- und Mikrofon-Tasten wirken (siehe unten) | Name und Pegel der App; dicker grauer Rand, wenn sie gewählt ist |

Hält man eine Taste für Lauter oder Leiser gedrückt, wird der Schritt wiederholt. Die Schrittweite ist einstellbar, Standard ist 5 %. Die Werte werden an den Schritten ausgerichtet: aus 47 % wird mit +5 % → 50 %.

Da es das übliche Stream-Deck-Plugin-Protokoll verwendet, sollte es auch in OpenDeck und der Stream-Deck-App laufen. Getestet ist es bisher nur mit BullDeck.

## App auswählen

Für jede App, die du regeln willst, legst du eine Taste **App auswählen** an, z. B. für Spotify, Teams und Discord.

- **Drücken** wählt die App: Die Taste bekommt einen dicken grauen Rand, alle anderen App-Tasten sind abgewählt.
- **Eine andere App-Taste drücken** wählt um.
- **Die gewählte Taste nochmal drücken** wählt ab.

Solange eine App gewählt ist, gilt:

- **Lautstärke-Tasten** (Lauter, Leiser, Stumm, fester Wert) regeln nur diese App, nicht die Gesamtlautstärke. Die Taste zeigt dann den Namen und Pegel der App.
- **Mikrofon-Tasten** schalten nur das Mikrofon dieser App stumm. Teams hört dich dann z. B. nicht mehr, andere Programme schon. Das geht nur, solange die App gerade aufnimmt, etwa in einem Anruf. Sonst zeigt die Taste „kein Mikro“.

Ist keine App gewählt, wirken die Tasten wie gewohnt auf die Gesamtlautstärke bzw. das ganze Mikrofon. Die Auswahl gilt bis zum nächsten Start von BullDeck.

## Einstellungen

- **Lautstärke einer App:** Die Liste zeigt die Programme, die gerade Ton ausgeben. Ein anderes Programm lässt sich über seinen Prozessnamen eintragen, z. B. `spotify` (ohne `.exe`). Hat ein Programm mehrere Audiositzungen, wie Browser, werden alle zusammen gesteuert.
- **Mikrofon „Standard“:** schaltet das Standard- und das Kommunikationsmikrofon von Windows. Damit sind auch Teams, Zoom & Co. stumm, selbst wenn sie ein anderes Gerät verwenden. Alternativ ein bestimmtes Mikrofon wählen.
- **Ausgabegerät wechseln:** Angehakte Geräte werden der Reihe nach durchgeschaltet; ist nichts angehakt, alle. Nicht angeschlossene Geräte werden übersprungen. Das gewählte Gerät wird für alle Zwecke eingestellt (Wiedergabe, Multimedia, Kommunikation). Auf der Taste steht das hinterlegte bzw. aktive Gerät, mit Anzeigetext dieser. Symbol wählbar: Kopfhörer, Headset, Lautsprecherboxen, Bluetooth, Stereoanlage, Amazon Echo, Google Nest oder automatisch nach dem Gerätenamen.
- **Eigener Text:** Die Tasten zeigen oben keine Beschriftung, nur Symbol und Wert. Bei *Ausgabegerät* und *App auswählen* ersetzt der Anzeigetext in BullDeck den Namen, z. B. „Musik“ statt „Spotify“.
- **Ausgabegerät (festes Gerät):** Die Taste des gerade aktiven Geräts hat einen dicken grauen Rand.

## Technik

- Gesteuert wird über die Core-Audio-Schnittstellen von Windows, dieselben, die der Windows-Lautstärkemixer verwendet. Es braucht keine zusätzlichen Programme.
- Das Standardgerät wird wie beim Plugin „Audio Switcher“ über die Windows-Schnittstelle `IPolicyConfig` gesetzt. Sie ist nicht offiziell dokumentiert, funktioniert aber seit Windows 7 unverändert.
- Die Tasten werden zweimal pro Sekunde abgeglichen. Ein neues Bild wird nur gesendet, wenn sich etwas geändert hat.
- Protokoll: `%LOCALAPPDATA%\bullworks-at\SoundControl\sound-control.log`
- Diagnose: `SoundControl.exe list` zeigt alle Geräte mit Pegel und die Apps mit Ton.

| Datei | Aufgabe |
|---|---|
| `IAudioSystem.cs` | Schnittstelle zu den Audiogeräten |
| `CoreAudio.cs` | Umsetzung für Windows (Core Audio über COM) |
| `SoundController.cs` | was beim Drücken passiert und was die Taste anzeigt |
| `KeyImages.cs` | Tastenbilder als SVG |
| `SoundControlPlugin.cs` | Verbindung zu BullDeck/Stream Deck, Gedrückt-halten, laufende Aktualisierung |

## Installieren

- **Mit dem BullDeck-Setup:** [BullDeck-Setup.exe](https://github.com/bullworks-at/bulldeck/releases/latest/download/BullDeck-Setup.exe) ausführen und „Sound Control“ in der Plugin-Liste anhaken. Ist BullDeck schon installiert, das Setup einfach nochmal ausführen; das bringt auch die Plugins auf den neuesten Stand.
- **Von Hand:** `SoundControl-<version>.streamDeckPlugin` unter [Releases](https://github.com/bullworks-at/BullDeck-sound-control/releases) herunterladen und ins BullDeck-Fenster ziehen. Bei installierter Stream-Deck-App genügt ein Doppelklick.

Voraussetzungen: Windows 10/11, .NET 10 Runtime oder neuer (bringt das BullDeck-Setup mit).

## Bauen und testen

```
dotnet publish SoundControl.csproj -c Release -o out/com.github.bullworks-at.soundcontrol.sdPlugin
dotnet test tests/SoundControl.Tests/SoundControl.Tests.csproj
```

- `pack.ps1` baut und verpackt das Plugin als `.streamDeckPlugin`, `test.bat` führt die Tests aus.
- Liegt dieses Repository neben BullDeck (`..\BullDeck-sound-control`), baut `build.bat` von BullDeck das Plugin gleich mit.
- Für jedes veröffentlichte Release laufen auf GitHub die Tests, und das Paket wird angehängt.

Die Tests arbeiten mit nachgebautem Windows-Audio, brauchen also keine Soundkarte. Sie prüfen:
- Lauter/Leiser mit Schritten
- Stumm und festen Wert
- Lautstärke pro App
- Mikrofon inklusive „sprechen, solange gedrückt“
- Gerätewechsel mit fehlenden Geräten
- Kurznamen der Geräte
- Tastenbilder

## Datenschutz

Das Plugin **sammelt keine Daten**, enthält keine Statistik oder Telemetrie und **überträgt nichts** – weder an mich (den Entwickler, bullworks-at) noch an irgendeinen anderen Web-Dienst.

## Lizenz

PolyForm Strict 1.0.0 – siehe [LICENSE](LICENSE), © 2026 bullworks-at. Nutzung für nicht-kommerzielle Zwecke erlaubt; Verändern und Weitergeben nicht.
