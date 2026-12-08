# Sound Control for BullDeck

*[Deutsche Version](README.md)*

A plugin in the **Stream Deck plugin format** for [BullDeck](https://github.com/bullworks-at/bulldeck) that controls Windows audio. The keys always show the current state, even when you change the volume through Windows, the keyboard or an app.

| Action | What it does | What the key shows |
|---|---|---|
| **Volume** | master volume up, down, mute on/off, or a fixed value | level in % with a bar; "Stumm" (muted) in red |
| **App volume** | the same for a single program, e.g. Spotify, Teams or a browser | the app's name and level; "aus" (off) while it isn't running |
| **Microphone** | mute on/off, mute, unmute, or *push to talk* | "An" (on) or "Stumm" (muted) in red |
| **Output device** | switch to the next device (e.g. speakers ↔ headset) or select a specific one | the active device |

Holding a volume up/down key repeats the step. The step size is adjustable (default 5 %), and values snap to the step: 47 % +5 % → 50 %.

It uses the standard Stream Deck plugin protocol, so it should also work in OpenDeck and the Stream Deck app. So far it has only been tested with BullDeck.

## Settings

- **App volume:** the list shows programs currently playing audio. You can also enter another program's process name, e.g. `spotify` (without `.exe`). If a program has several audio sessions, as browsers do, all of them are controlled together.
- **Microphone "Standard":** mutes both the Windows default and default communications microphones, so Teams, Zoom & co. are muted even if they use a different device. You can also pick a specific microphone.
- **Switch output device:** checked devices are cycled in order; if none are checked, all devices are used. Disconnected devices are skipped. The selected device is set for all purposes (console, multimedia, communications).
- **Top caption:** replaces the text at the top of the key, e.g. "Musik" instead of "Spotify".

## Technical notes

- Audio is controlled through the Windows Core Audio interfaces, the same ones the Windows volume mixer uses. No additional software is required.
- The default device is set via the Windows interface `IPolicyConfig`, as the "Audio Switcher" plugin does. It is not officially documented but has been unchanged since Windows 7.
- Keys are refreshed twice per second, and a new image is sent only when something changed.
- Log: `%LOCALAPPDATA%\bullworks-at\SoundControl\sound-control.log`
- Diagnostics: `SoundControl.exe list` lists all devices with their levels and all apps playing audio.

## Install

Download `SoundControl-<version>.streamDeckPlugin` from the [releases](https://github.com/bullworks-at/BullDeck-sound-control/releases) and drop it onto the BullDeck window. With the Stream Deck app installed, double-clicking the file also works.

If this repository sits next to BullDeck (`..\BullDeck-sound-control`), BullDeck's `build.bat` builds it too.

Requirements: Windows 10/11, .NET 10 Runtime or newer.

## Build and test

```
dotnet publish SoundControl.csproj -c Release -o out/com.github.bullworks-at.soundcontrol.sdPlugin
dotnet test tests/SoundControl.Tests/SoundControl.Tests.csproj
```

The tests use simulated Windows audio and don't need a sound card.

## License

[MIT](LICENSE), © 2026 bullworks-at.
