using System.Text.Json.Nodes;

namespace SoundControl;

public enum SoundAction { Volume, AppVolume, Mic, Output, AppSelect }

/// <summary>Einstellungen einer Taste (so wie sie die Einstellungsseite speichert).</summary>
public sealed record ActionSettings(
    string Mode, int Step, int Value, string App, string Label, string Device, IReadOnlyList<string> Devices)
{
    /// <summary>Symbol der Ausgabegerät-Taste („auto“ bzw. leer = nach dem Gerätenamen).</summary>
    public string Icon { get; init; } = "";

    /// <summary>Anzeigetext der Taste aus BullDeck bzw. Stream Deck (titleParametersDidChange); leer = keiner.</summary>
    public string Title { get; init; } = "";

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
            Str("app"), Str("label"), Str("device"), list) { Icon = Str("icon") };
    }
}

/// <summary>Was eine Taste anzeigt. <paramref name="Selected"/> = dicker grauer Rand (gewählte App).</summary>
public sealed record KeyView(SoundAction Action, string Icon, string Caption, string Value, float? Level, bool Muted, bool Active, bool Selected = false)
{
    /// <summary>Ausgabegerät-Taste mit festem Gerät: dieses Gerät ist gerade aktiv (blaues Symbol, Balken unten).</summary>
    public bool Current { get; init; }
}

/// <summary>
/// Die Aktionen: Gesamtlautstärke, Lautstärke pro App, Mikrofon, Ausgabegerät und App-Auswahl.
/// Ist über eine App-Taste eine App gewählt, wirken Lautstärke- und Mikrofon-Tasten nur auf diese App.
/// Kennt kein Windows – die Audioschnittstelle wird übergeben (so lässt sich alles ohne Soundkarte testen).
/// </summary>
public sealed class SoundController(IAudioSystem audio)
{
    public const string Prefix = "com.github.bullworks-at.soundcontrol.";

    /// <summary>Gewählte App (Prozessname) oder null = Gesamtlautstärke bzw. ganzes Mikrofon.</summary>
    public string? ActiveApp { get; private set; }

    public static SoundAction? ActionOf(string? uuid) => uuid switch
    {
        Prefix + "volume" => SoundAction.Volume,
        Prefix + "appvolume" => SoundAction.AppVolume,
        Prefix + "mic" => SoundAction.Mic,
        Prefix + "output" => SoundAction.Output,
        Prefix + "appselect" => SoundAction.AppSelect,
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
            case SoundAction.AppSelect:
            {
                if (string.IsNullOrWhiteSpace(s.App)) return false;
                var app = NormalizeApp(s.App);
                ActiveApp = ActiveApp == app ? null : app;   // nochmal drücken = abwählen
                return true;
            }

            case SoundAction.Volume:
            {
                if (ActiveApp != null)
                {
                    var app = Find(ActiveApp);
                    if (app == null) return false;
                    return Level(s, () => app.Volume, () => app.Muted,
                        v => audio.SetAppVolume(app.App, v), m => audio.SetAppMute(app.App, m));
                }
                return Level(s, () => audio.GetVolume(Flow.Output), () => audio.GetMute(Flow.Output),
                    v => audio.SetVolume(v, Flow.Output), m => audio.SetMute(m, Flow.Output));
            }

            case SoundAction.AppVolume:
            {
                var app = Find(s.App);
                if (app == null) return false;
                return Level(s, () => app.Volume, () => app.Muted,
                    v => audio.SetAppVolume(app.App, v), m => audio.SetAppMute(app.App, m));
            }

            case SoundAction.Mic when ActiveApp != null:
            {
                // Nur das Mikrofon dieser App (ihre Aufnahmesitzung), z. B. Teams im Anruf
                var app = Find(ActiveApp, Flow.Input);
                if (app == null) return false;
                bool target = s.Mode switch { "mute" => true, "unmute" => false, "ptt" => false, _ => !app.Muted };
                return audio.SetAppMute(app.App, target, Flow.Input);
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
        if (a != SoundAction.Mic || s.Mode != "ptt") return;
        if (ActiveApp != null) audio.SetAppMute(ActiveApp, true, Flow.Input);
        else audio.SetMute(true, Flow.Input, DeviceOrNull(s.Device, Flow.Input));
    }

    /// <summary>Modus „Stumm an/aus“: nur Symbol (und „Stumm“), ohne Prozent und Balken.</summary>
    static KeyView OnlyIcon(ActionSettings s, KeyView v) =>
        s.Mode == "mute" ? v with { Value = v.Muted ? "Stumm" : "", Level = null } : v;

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

    AudioApp? Find(string app, Flow flow = Flow.Output)
    {
        if (string.IsNullOrWhiteSpace(app)) return null;
        var key = NormalizeApp(app);
        return audio.Apps(flow).FirstOrDefault(a => a.App == key);
    }

    /// <summary>Anzeigename einer App (auch wenn sie gerade keinen Ton hat).</summary>
    string AppName(string app) =>
        (Find(app) ?? Find(app, Flow.Input))?.Name ?? Capitalize(NormalizeApp(app));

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
            case SoundAction.AppSelect:
            {
                if (string.IsNullOrWhiteSpace(s.App)) return new(a, "app", Caption(s, "App"), "wählen", null, false, false);
                var key = NormalizeApp(s.App);
                var app = Find(key);
                bool selected = ActiveApp == key;
                // Anzeigetext der Taste vor Beschriftung aus den Plugin-Einstellungen vor Programmname
                var name = s.Title.Trim().Length > 0 ? s.Title.Trim() : Caption(s, AppName(key));
                if (app == null) return new(a, "app", name, selected ? "gewählt" : "aus", null, false, false, selected);
                return new(a, app.Muted ? "speaker-off" : "app", name, app.Muted ? "Stumm" : $"{Pct(app.Volume)} %", app.Volume, app.Muted, true, selected);
            }

            case SoundAction.Volume when ActiveApp != null:
            {
                var app = Find(ActiveApp);
                var name = AppName(ActiveApp);   // immer die gewählte App zeigen, damit klar ist, was die Taste regelt
                if (app == null) return new(a, LevelIcon(s, "speaker"), name, "aus", null, false, false);
                return OnlyIcon(s, new(a, app.Muted ? "speaker-off" : LevelIcon(s, "speaker"), name, app.Muted ? "Stumm" : $"{Pct(app.Volume)} %", app.Volume, app.Muted, true));
            }

            case SoundAction.Mic when ActiveApp != null:
            {
                var app = Find(ActiveApp, Flow.Input);
                var name = AppName(ActiveApp);
                if (app == null) return new(a, "mic", name, "kein Mikro", null, false, false);
                return new(a, app.Muted ? "mic-off" : "mic", name, app.Muted ? "Stumm" : "An", null, app.Muted, true);
            }

            case SoundAction.Volume:
            {
                if (audio.Default(Flow.Output) == null) return new(a, "speaker", Caption(s, "Lautstärke"), "kein Gerät", null, false, false);
                var m = audio.GetMute(Flow.Output);
                var v = audio.GetVolume(Flow.Output);
                return OnlyIcon(s, new(a, m ? "speaker-off" : LevelIcon(s, "speaker"), Caption(s, "Lautstärke"), m ? "Stumm" : $"{Pct(v)} %", v, m, true));
            }
            case SoundAction.AppVolume:
            {
                if (string.IsNullOrWhiteSpace(s.App)) return new(a, LevelIcon(s, "mixer"), Caption(s, "App"), "wählen", null, false, false);
                var app = Find(s.App);
                var name = Caption(s, app?.Name ?? Capitalize(NormalizeApp(s.App)));
                if (app == null) return new(a, LevelIcon(s, "mixer"), name, "aus", null, false, false);
                return OnlyIcon(s, new(a, app.Muted ? "speaker-off" : LevelIcon(s, "mixer"), name, app.Muted ? "Stumm" : $"{Pct(app.Volume)} %", app.Volume, app.Muted, true));
            }
            case SoundAction.Mic:
            {
                var dev = DeviceOrNull(s.Device, Flow.Input);
                if (dev == null && audio.Default(Flow.Input) == null) return new(a, "mic", Caption(s, "Mikrofon"), "kein Gerät", null, false, false);
                var m = audio.GetMute(Flow.Input, dev);
                if (m) return new(a, "mic-off", Caption(s, "Mikrofon"), "Stumm", null, true, true);
                // Nicht stumm: „An“ (rot) nur, wenn ein Programm das Mikrofon gerade benutzt; sonst „Aus“ ohne Hintergrund
                return audio.MicInUse()
                    ? new(a, "mic", Caption(s, "Mikrofon"), "An", null, false, true)
                    : new(a, "mic", Caption(s, "Mikrofon"), "Aus", null, false, false);
            }
            case SoundAction.Output:
            {
                // Text: Anzeigetext der Taste, sonst Beschriftung aus den Einstellungen, sonst der Name des Geräts
                var current = audio.Default(Flow.Output);
                // „Wechseln“ mit genau einem angehakten Gerät wirkt wie ein festes Gerät → ebenso anzeigen (grauer Rand, wenn aktiv)
                var fixedId = s.Mode == "set" ? s.Device : s.Devices.Count == 1 ? s.Devices[0] : null;
                if (fixedId != null)
                {
                    var d = audio.Devices(Flow.Output).FirstOrDefault(x => x.Id == fixedId);
                    if (d == null) return new(a, OutputIcon(s, ""), Text(s, "Gerät"), string.IsNullOrEmpty(fixedId) ? "wählen" : "fehlt", null, false, false);
                    bool on = d.Id == current?.Id;
                    return new(a, OutputIcon(s, d.Name), Text(s, ShortName(d.Name)), "", null, false, on) { Current = on };
                }
                if (current == null) return new(a, OutputIcon(s, ""), Text(s, "Ausgabe"), "kein Gerät", null, false, false);
                return new(a, OutputIcon(s, current.Name), Text(s, ShortName(current.Name)), "", null, false, true);
            }
        }
        return new(a, "speaker", "", "", null, false, false);
    }

    /// <summary>Eigenes Symbol für Lauter (+, auch ohne Einstellung – Standard ist Lauter) und Leiser (−), sonst das allgemeine.</summary>
    static string LevelIcon(ActionSettings s, string other) => s.Mode switch { "up" or "" => "speaker-up", "down" => "speaker-down", _ => other };

    // Die frühere Einstellung „Beschriftung oben“ gibt es nicht mehr; eigener Text nur über den Anzeigetext in BullDeck
    static string Caption(ActionSettings s, string def) => def;

    /// <summary>Anzeigetext der Taste vor Beschriftung aus den Plugin-Einstellungen vor <paramref name="def"/>.</summary>
    static string Text(ActionSettings s, string def) => s.Title.Trim().Length > 0 ? s.Title.Trim() : Caption(s, def);

    /// <summary>Wählbare Symbole der Ausgabegerät-Taste.</summary>
    public static readonly string[] OutputIcons = ["headphones", "headset", "speakers", "bluetooth", "stereo", "echo", "nest"];

    /// <summary>Gewähltes Symbol; bei „Automatisch“ nach dem Gerätenamen geraten.</summary>
    public static string OutputIcon(ActionSettings s, string deviceName)
    {
        if (OutputIcons.Contains(s.Icon)) return s.Icon;
        var n = deviceName.ToLowerInvariant();
        if (n.Contains("echo") || n.Contains("alexa")) return "echo";
        if (n.Contains("nest") || n.Contains("google")) return "nest";
        if (n.Contains("headset") || n.Contains("hands-free") || n.Contains("freisprech")) return "headset";
        if (n.Contains("kopfhörer") || n.Contains("headphone") || n.Contains("buds") || n.Contains("airpods")) return "headphones";
        if (n.Contains("bluetooth")) return "bluetooth";
        if (n.Contains("receiver") || n.Contains("stereo") || n.Contains("verstärker") || n.Contains("amplifier") || n.Contains("hdmi")) return "stereo";
        if (n.Contains("lautsprecher") || n.Contains("speaker")) return "speakers";
        return "headphones";
    }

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
