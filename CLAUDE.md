# Sound Control (BullDeck-Plugin)

Ton von Windows steuern. Kennung `com.github.bullworks-at.soundcontrol`. Allgemeine Regeln: siehe `..\..\CLAUDE.md`.

## Aktionen

- **Lautstärke** (lauter/leiser mit Schrittweite und Wiederholen beim Halten, Stumm an/aus, fester Wert), **Lautstärke einer App**, **Mikrofon** (auch „sprechen, solange gedrückt“), **Ausgabegerät** (durchschalten oder festes Gerät; Symbol wählbar: Kopfhörer, Headset, Lautsprecherboxen, Bluetooth, Stereoanlage = Verstärker, Amazon Echo = Echo Dot ausgefüllt, Google Nest, automatisch nach Name), **App auswählen** (gewählt = dicker grauer Rand, 8 px, auch beim aktiven Ausgabegerät; Lautstärke- und Mikrofon-Tasten wirken dann nur auf diese App).
- Anzeige: Mikrofon an = **roter Hintergrund**, aber nur wenn ein Programm es gerade benutzt (`MicInUse`: Registry `CapabilityAccessManager\ConsentStore\microphone`, `LastUsedTimeStop` = 0, nur lesen); sonst „Aus“ ohne Hintergrund; Mikrofon stumm = **grüner Hintergrund**; Ton stumm **ohne Hintergrund**, nur durchgestrichenes Symbol und „Stumm“. Ausgabegerät zeigt das hinterlegte bzw. aktive Gerät oder den Anzeigetext.
- Die App-Tasten zeigen den Wert aus dem Windows-Lautstärkemixer; beim Start wird nichts eingestellt.

## Aufbau

- `src/CoreAudio.cs` – Core Audio per COM (IMMDeviceEnumerator, IAudioEndpointVolume, IAudioSessionManager2, ISimpleAudioVolume, IPolicyConfig für das Standardgerät); `IAudioSystem.cs` – Schnittstelle (für Tests austauschbar).
- `src/SoundController.cs` – Logik und was jede Taste zeigt (`KeyView`); `src/KeyImages.cs` – SVG-Tastenbilder und Symbole; `src/SoundControlPlugin.cs` – Protokoll, Abgleich alle 0,5 s.
- Tests: `tests/SoundControl.Tests` (`test.bat`), mit `FakeAudio`.
- Diagnose: `SoundControl.exe list`. Protokoll: `%LOCALAPPDATA%\bullworks-at\SoundControl\sound-control.log`.
- Hochladen und Release: `push.bat` eine Ebene höher in `BullDeck-Projekte` (für alle Repos gemeinsam; Beschreibung in `BullDeck\CLAUDE.md`). Im Repo selbst gibt es keine `push.bat`.
