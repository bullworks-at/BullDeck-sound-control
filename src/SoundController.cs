using System.Text.Json.Nodes;

namespace SoundControl;

public enum SoundAction { Volume, AppVolume, Mic, Output }

/// <summary>Einstellungen einer Taste (so wie sie die Einstellungsseite speichert).</summary>
public sealed record ActionSettings(
    string Mode, int Step, int Value, string App, string Label, string Device, IReadOnlyList<string> Devices)
{
    public static ActionSettings Parse(JsonObject? s)
    {
        string Str(string k, string def = "") => s?[k] is JsonValue v && v.TryGetValue<string>(out var x) ? x.Trim() : def;
        int Int(string k, int def)
        {
            if (s?[k] is not JsonValue v) return def;
            if (v.TryGetValue<int>(out var i)) return i;
            if (v.TryGetValue<double>(out var d)) return (int)Math.Round(d);
            return v.TryGetValue<string>(out var str) && int.TryParse(str, out var p) ? p : def;
        }
        var list = s?["devices"] is JsonArray a
            ? a.Select(n => n is JsonValue jv && jv.TryGetValue<string>(out var x) ? x : null).Where(x => !string.IsNullOrEmpty(x)).Cast<string>().ToList()
            : [];
        return new ActionSettings(Str("mode"), Math.Clamp(Int("step", 5), 1, 50), Math.Clamp(Int("value", 50), 0, 100),
            Str("app"), Str("label"), Str("device"), list);
    }
}

/// <summary>Was eine Taste anzeigt.</summary>
public sealed record KeyView(SoundAction Action, string Icon, string Caption, string Value, float? Level, bool Muted, bool Active);

/// <summary>
/// Die vier Aktionen: Gesamtlautstärke, Lautstärke pro App, Mikrofon, Ausgabegerät.
/// Kennt kein Windows – die Audioschnittstelle wird übergeben (so lässt sich alles ohne Soundkarte testen).
/// </summary>
public sealed class SoundController(IAudioSystem audio)
{
    public const string Prefix = "com.github.bullworks-at.soundcontrol.";

    public static SoundAction? ActionOf(string? uuid) => uuid switch
    {
        Prefix + "volume" => SoundAction.Volume,
        Prefix + "appvolume" => SoundAction.AppVolume,
        Prefix + "mic" => SoundAction.Mic,
        Prefix + "output" => SoundAction.Output,
        _ => null,
    };

    /// <summary>„Spotify.exe“, „ Spotify “ → „spotify“.</summary>
    public static string NormalizeApp(string app)
    {
        var a = app.Trim().ToLowerInvariant();
        return a.EndsWith(".exe", StringComparison.Ordinal) ? a[..^4] : a;
    }

    /// <summary>Nächster Wert in Schritten, an den Schritten ausgerichtet (47 % +5 → 50 %, 47 % −5 → 45 %).</summary>
    public static int StepPercent(int current, int step, bool up)
    {
        current = Math.Clamp(current, 0, 100);
        int next = up ? (current / step + 1) * step : ((current + step - 1) / step - 1) * step;
        return Math.Clamp(next, 0, 100);
    }

    static int Pct(float v) => (int)Math.Round(v * 100);

    /// <summary>Lässt sich die Taste gedrückt halten (wiederholt auslösen)?</summary>
    public static bool Repeats(SoundAction a, ActionSettings s) =>
        a is SoundAction.Volume or SoundAction.AppVolume && s.Mode is "up" or "down";

    /// <summary>Taste gedrückt. false = nichts zu tun möglich (z. B. App läuft nicht) → Warnzeichen.</summary>
    public bool Press(SoundAction a, ActionSettings s)
    {
        switch (a)
        {
            case SoundAction.Volume:
                return Level(s, () => audio.GetVolume(Flow.Output), () => audio.GetMute(Flow.Output),
                    v => audio.SetVolume(v, Flow.Output), m => audio.SetMute(m, Flow.Output));

            case SoundAction.AppVolume:
            {
                var app = Find(s.App);
                if (app == null) return false;
                return Level(s, () => app.Volume, () => app.Muted,
                    v => audio.SetAppVolume(app.App, v), m => audio.SetAppMute(app.App, m));
            }

            case SoundAction.Mic:
            {
                var dev = DeviceOrNull(s.Device, Flow.Input);
                if (audio.Default(Flow.Input) == null && dev == null) return false;
                bool muted = audio.GetMute(Flow.Input, dev);
                bool target = s.Mode switch { "mute" => true, "unmute" => false, "ptt" => false, _ => !muted };
                audio.SetMute(target, Flow.Input, dev);
                return true;
            }

            case SoundAction.Output:
            {
                var devices = audio.Devices(Flow.Output);
                if (devices.Count == 0) return false;
                if (s.Mode == "set")
                {
                    var d = devices.FirstOrDefault(x => x.Id == s.Device);
                    if (d == null) return false;
                    audio.SetDefault(d.Id);
                    return true;
                }
                var next = NextOutput(devices, s.Devices, audio.Default(Flow.Output)?.Id);
                if (next == null) return false;
                audio.SetDefault(next.Id);
                return true;
            }
        }
        return false;
    }

    /// <summary>Taste losgelassen – nur für „Sprechen solange gedrückt“ beim Mikrofon.</summary>
    public void Release(SoundAction a, ActionSettings s)
    {
        if (a == SoundAction.Mic && s.Mode == "ptt") audio.SetMute(true, Flow.Input, DeviceOrNull(s.Device, Flow.Input));
    }

    bool Level(ActionSettings s, Func<float> get, Func<bool> muted, Action<float> set, Action<bool> mute)
    {
        switch (s.Mode)
        {
            case "down":
                set(StepPercent(Pct(get()), s.Step, up: false) / 100f);
                return true;
            case "set":
                set(s.Value / 100f);
                if (muted()) mute(false);
                return true;
            case "mute":
                mute(!muted());
                return true;
            default:   // "up"
                set(StepPercent(Pct(get()), s.Step, up: true) / 100f);
                if (muted()) mute(false);
                return true;
        }
    }

    AudioApp? Find(string app)
    {
        if (string.IsNullOrWhiteSpace(app)) return null;
        var key = NormalizeApp(app);
        return audio.Apps().FirstOrDefault(a => a.App == key);
    }

    string? DeviceOrNull(string id, Flow flow) =>
        string.IsNullOrEmpty(id) ? null : audio.Devices(flow).Any(d => d.Id == id) ? id : null;

    /// <summary>
    /// Nächstes Gerät beim Durchschalten. Leere Auswahl = alle Geräte. Nicht angeschlossene Geräte der Auswahl
    /// werden übersprungen; ist das aktuelle Gerät nicht in der Auswahl, kommt das erste.
    /// </summary>
    public static AudioDevice? NextOutput(IReadOnlyList<AudioDevice> present, IReadOnlyList<string> chosen, string? current)
    {
        var ring = chosen.Count == 0 ? present.ToList() : chosen.Select(id => present.FirstOrDefault(d => d.Id == id)).Where(d => d != null).Cast<AudioDevice>().ToList();
        if (ring.Count == 0) return null;
        int i = ring.FindIndex(d => d.Id == current);
        return ring[(i + 1) % ring.Count];   // i = -1 → erstes Gerät
    }

    // ------------------------------------------------------------------ Anzeige

    public KeyView View(SoundAction a, ActionSettings s)
    {
        switch (a)
        {
            case SoundAction.Volume:
            {
                if (audio.Default(Flow.Output) == null) return new(a, "speaker", Caption(s, "Lautstärke"), "kein Gerät", null, false, false);
                var m = audio.GetMute(Flow.Output);
                var v = audio.GetVolume(Flow.Output);
                return new(a, m ? "speaker-off" : "speaker", Caption(s, "Lautstärke"), m ? "Stumm" : $"{Pct(v)} %", v, m, true);
            }
            case SoundAction.AppVolume:
            {
                if (string.IsNullOrWhiteSpace(s.App)) return new(a, "mixer", Caption(s, "App"), "wählen", null, false, false);
                var app = Find(s.App);
                var name = Caption(s, app?.Name ?? Capitalize(NormalizeApp(s.App)));
                if (app == null) return new(a, "mixer", name, "aus", null, false, false);
                return new(a, app.Muted ? "speaker-off" : "mixer", name, app.Muted ? "Stumm" : $"{Pct(app.Volume)} %", app.Volume, app.Muted, true);
            }
            case SoundAction.Mic:
            {
                var dev = DeviceOrNull(s.Device, Flow.Input);
                if (dev == null && audio.Default(Flow.Input) == null) return new(a, "mic", Caption(s, "Mikrofon"), "kein Gerät", null, false, false);
                var m = audio.GetMute(Flow.Input, dev);
                return new(a, m ? "mic-off" : "mic", Caption(s, "Mikrofon"), m ? "Stumm" : "An", null, m, true);
            }
            case SoundAction.Output:
            {
                var current = audio.Default(Flow.Output);
                if (s.Mode == "set")
                {
                    var d = audio.Devices(Flow.Output).FirstOrDefault(x => x.Id == s.Device);
                    if (d == null) return new(a, "headphones", Caption(s, "Gerät"), string.IsNullOrEmpty(s.Device) ? "wählen" : "fehlt", null, false, false);
                    return new(a, "headphones", Caption(s, ShortName(d.Name)), d.Id == current?.Id ? "aktiv" : "", null, false, d.Id == current?.Id);
                }
                return new(a, "headphones", Caption(s, "Ausgabe"), current != null ? ShortName(current.Name) : "kein Gerät", null, false, current != null);
            }
        }
        return new(a, "speaker", "", "", null, false, false);
    }

    static string Caption(ActionSettings s, string def) => s.Label.Length > 0 ? s.Label : def;

    static string Capitalize(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;

    /// <summary>„Lautsprecher (Realtek(R) Audio)“ → „Lautsprecher“; „Kopfhörer (WH-1000XM4)“ → „WH-1000XM4“.</summary>
    public static string ShortName(string name)
    {
        int p = name.IndexOf(" (", StringComparison.Ordinal);
        if (p <= 0 || !name.EndsWith(')')) return name;
        var head = name[..p].Trim();
        var inner = name[(p + 2)..^1].Trim();
        // Allgemeine Bezeichnungen durch den Gerätenamen in Klammern ersetzen
        string[] generic = ["Lautsprecher", "Speakers", "Kopfhörer", "Headphones", "Headset", "Mikrofon", "Microphone", "Kopfhörerausgang", "Line"];
        return generic.Any(g => head.Equals(g, StringComparison.OrdinalIgnoreCase)) && !inner.Contains("Realtek", StringComparison.OrdinalIgnoreCase)
               && !inner.Contains("High Definition", StringComparison.OrdinalIgnoreCase)
            ? inner : head;
    }
}
