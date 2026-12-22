# Sound Control for BullDeck

*[Deutsche Version](README.md)*

A plugin in the **Stream Deck plugin format** for [BullDeck](https://github.com/bullworks-at/bulldeck) that controls Windows audio. The keys always show the current state, even when you change the volume through Windows, the keyboard or an app.

**Windows only** (10/11).

| Action | What it does | What the key shows |
|---|---|---|
| **Volume** | master volume up, down, mute on/off, or a fixed value | level in % with a bar, or "Stumm" (muted) with a crossed-out speaker |
| **App volume** | the same for a single program, e.g. Spotify, Teams or a browser | the app's name and level; "aus" (off) while it isn't running |
| **Microphone** | mute on/off, mute, unmute, or *push to talk* | "An" (on) on a red background while a program is using the microphone (e.g. Teams in a call); "Aus" (off) without background when none is; "Stumm" (muted) on a green background |
| **Output device** | switch to the next device (e.g. speakers ↔ headset) or select a specific one | an icon (selectable) and the device or the key title |
| **Select app** | selects an app that the volume and microphone keys then control (see below) | the app's name and level; thick grey border while selected |

Holding a volume up/down key repeats the step. The step size is adjustable (default 5 %), and values snap to the step: 47 % +5 % → 50 %.

It uses the standard Stream Deck plugin protocol, so it should also work in OpenDeck and the Stream Deck app. So far it has only been tested with BullDeck.

## Select app

Create a **Select app** key for each app you want to control, e.g. Spotify, Teams and Discord.

- **Pressing a key** selects its app: the key gets a thick grey border and all other app keys are deselected.
- **Pressing another app key** switches the selection.
- **Pressing the selected key again** deselects it.

While an app is selected:

- **Volume keys** (up, down, mute, fixed value) control only that app instead of the master volume. The keys then show the app's name and level.
- **Microphone keys** mute only that app's microphone input, e.g. Teams no longer hears you but other programs still do. This works only while the app is recording, for example during a call; otherwise the key shows "kein Mikro" (no microphone).

With no app selected, the keys control the master volume and the whole microphone as usual. The selection lasts until BullDeck restarts.

## Settings

- **App volume:** the list shows programs currently playing audio. You can also enter another program's process name, e.g. `spotify` (without `.exe`). If a program has several audio sessions, as browsers do, all of them are controlled together.
- **Microphone "Standard":** mutes both the Windows default and default communications microphones, so Teams, Zoom & co. are muted even if they use a different device. You can also pick a specific microphone.
- **Switch output device:** checked devices are cycled in order; if none are checked, all devices are used. Disconnected devices are skipped. The selected device is set for all purposes (console, multimedia, communications). The key shows the configured or active device, or the key title if one is set. Icon options: headphones, headset, speakers, Bluetooth, stereo, Amazon Echo, Google Nest, or automatic based on the device name.
- **Own text:** keys show no caption at the top, only icon and value. On *output device* and *select app* keys the title set in BullDeck replaces the name, e.g. "Musik" instead of "Spotify".
- **Output device (fixed device):** the key of the currently active device has a thick grey border.

## Technical notes

- Audio is controlled through the Windows Core Audio interfaces, the same ones the Windows volume mixer uses. No additional software is required.
- The default device is set via the Windows interface `IPolicyConfig`, as the "Audio Switcher" plugin does. It is not officially documented but has been unchanged since Windows 7.
- Keys are refreshed twice per second, and a new image is sent only when something changed.
- Log: `%LOCALAPPDATA%\bullworks-at\SoundControl\sound-control.log`
- Diagnostics: `SoundControl.exe list` lists all devices with their levels and all apps playing audio.

## Install

- **With the BullDeck setup:** run [BullDeck-Setup.exe](https://github.com/bullworks-at/bulldeck/releases/latest/download/BullDeck-Setup.exe) and tick "Sound Control" in the plugin list. If BullDeck is already installed, just run the setup again; it also updates the plugins.
- **By hand:** download `SoundControl-<version>.streamDeckPlugin` from the [releases](https://github.com/bullworks-at/BullDeck-sound-control/releases) and drop it onto the BullDeck window. With the Stream Deck app installed, double-click it.

Requirements: Windows 10/11, .NET 10 runtime or newer (included by the BullDeck setup).

## Build and test

```
dotnet publish SoundControl.csproj -c Release -o out/com.github.bullworks-at.soundcontrol.sdPlugin
dotnet test tests/SoundControl.Tests/SoundControl.Tests.csproj
```

- `pack.ps1` builds and packs the plugin as a `.streamDeckPlugin`, `test.bat` runs the tests.
- If this repository sits next to BullDeck (`..\BullDeck-sound-control`), BullDeck's `build.bat` builds the plugin as well.
- For every published release GitHub runs the tests and attaches the package.

The tests use simulated Windows audio and don't need a sound card. They check:
- volume up/down in steps
- mute and fixed value
- per-app volume
- microphone including push to talk
- device switching with missing devices
- short device names
- key images

## Privacy

The plugin **collects no data**, contains no statistics or telemetry and **transmits nothing** – neither to me (the developer, bullworks-at) nor to any other web service.

## License

PolyForm Strict 1.0.0 – see [LICENSE](LICENSE), © 2026 bullworks-at. Noncommercial use is permitted; modifying and redistributing are not.
