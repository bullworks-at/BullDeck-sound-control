using System.Globalization;
using System.Security;
using System.Text;

namespace SoundControl;

/// <summary>Tastenbilder als SVG (144×144): Beschriftung oben, Symbol, Wert und – bei Lautstärken – ein Pegelbalken.</summary>
public static class KeyImages
{
    const string Fg = "#FFFFFF", Muted = "#9AA0A8", Accent = "#56B4E9", Track = "#34373D";
    // Ausgewählt (App-Taste) bzw. aktives Ausgabegerät: dicker grauer Rand statt grünem Hintergrund
    const string SelFrame = "#5A5A5A";
    const float SelWidth = 8;
    /// <summary>Mikrofon an: roter Hintergrund.</summary>
    const string Live = "#C62828", LiveMuted = "#FFD9D9";
    /// <summary>Mikrofon stumm: grüner Hintergrund (sicher, man ist nicht zu hören).</summary>
    const string Safe = "#1E8E3E", SafeMuted = "#CDEBD6";

    /// <summary>Symbole im 24er-Raster (Linien, 2 px).</summary>
    static string Icon(string name, string color) => name switch
    {
        "speaker" => $"<path d='M3 9.5v5h4l5 4.5v-14L7 9.5z' fill='{color}'/><path d='M15.5 8.5a5 5 0 0 1 0 7M18.5 5.5a9 9 0 0 1 0 13' fill='none' stroke='{color}' stroke-width='1.4' stroke-linecap='round'/>",
        "speaker-up" => $"<path d='M2 9.5v5h4l5 4.5v-14L6 9.5z' fill='{color}'/><path d='M14.5 12h7M18 8.5v7' fill='none' stroke='{color}' stroke-width='1.68' stroke-linecap='round'/>",
        "speaker-down" => $"<path d='M2 9.5v5h4l5 4.5v-14L6 9.5z' fill='{color}'/><path d='M14.5 12h7' fill='none' stroke='{color}' stroke-width='1.68' stroke-linecap='round'/>",
        "speaker-off" => $"<path d='M3 9.5v5h4l5 4.5v-14L7 9.5z' fill='{color}'/><path d='M16 9.5l5 5M21 9.5l-5 5' fill='none' stroke='{color}' stroke-width='1.4' stroke-linecap='round'/>",
        "mic" => $"<rect x='9' y='2.5' width='6' height='11.5' rx='3' fill='{color}'/><path d='M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5v3.5M8.5 21h7' fill='none' stroke='{color}' stroke-width='1.4' stroke-linecap='round'/>",
        "mic-off" => $"<rect x='9' y='2.5' width='6' height='11.5' rx='3' fill='{color}'/><path d='M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5v3.5M8.5 21h7' fill='none' stroke='{color}' stroke-width='1.4' stroke-linecap='round'/><path d='M3.5 3.5l17 17' stroke='#000000' stroke-width='3.15' stroke-linecap='round'/><path d='M3.5 3.5l17 17' stroke='{color}' stroke-width='1.4' stroke-linecap='round'/>",
        "headphones" => $"<path d='M4 15v-3a8 8 0 0 1 16 0v3' fill='none' stroke='{color}' stroke-width='1.4' stroke-linecap='round'/><rect x='3' y='14' width='4.5' height='7' rx='1.5' fill='{color}'/><rect x='16.5' y='14' width='4.5' height='7' rx='1.5' fill='{color}'/>",
        "headset" => $"<path d='M4 14v-2a8 8 0 0 1 16 0v2' fill='none' stroke='{color}' stroke-width='1.4' stroke-linecap='round'/><rect x='3' y='12.5' width='4.5' height='7' rx='1.5' fill='{color}'/><rect x='16.5' y='12.5' width='4.5' height='7' rx='1.5' fill='{color}'/><path d='M5.2 19.5c0 1.8 1.4 2.6 4 2.6h1.8' fill='none' stroke='{color}' stroke-width='1.4' stroke-linecap='round'/><rect x='10.5' y='20.4' width='4' height='3.2' rx='1.4' fill='{color}'/>",
        "speakers" => $"<rect x='2' y='3' width='9' height='18' rx='1.8' fill='none' stroke='{color}' stroke-width='1.4'/><circle cx='6.5' cy='8' r='1.5' fill='{color}'/><circle cx='6.5' cy='15' r='3' fill='none' stroke='{color}' stroke-width='1.4'/><rect x='13' y='3' width='9' height='18' rx='1.8' fill='none' stroke='{color}' stroke-width='1.4'/><circle cx='17.5' cy='8' r='1.5' fill='{color}'/><circle cx='17.5' cy='15' r='3' fill='none' stroke='{color}' stroke-width='1.4'/>",
        "bluetooth" => $"<path d='M6.5 7.5 17 16.5 12 21V3l5 4.5L6.5 16.5' fill='none' stroke='{color}' stroke-width='1.54' stroke-linecap='round' stroke-linejoin='round'/>",
        "stereo" => $"<rect x='1.5' y='6.5' width='21' height='12' rx='1.6' fill='none' stroke='{color}' stroke-width='1.4'/><rect x='4' y='9' width='8' height='4.2' rx='.8' fill='none' stroke='{color}' stroke-width='0.98'/><path d='M8 12.4l1.8-2.6' stroke='{color}' stroke-width='0.84' stroke-linecap='round'/><circle cx='5' cy='15.6' r='.9' fill='{color}'/><circle cx='7.8' cy='15.6' r='.9' fill='{color}'/><circle cx='10.6' cy='15.6' r='.9' fill='{color}'/><circle cx='17.4' cy='12.5' r='3.3' fill='none' stroke='{color}' stroke-width='1.26'/><path d='M17.4 12.5l-1.3-1.9' stroke='{color}' stroke-width='1.12' stroke-linecap='round'/><path d='M4 20.5h2.5M17.5 20.5H20' stroke='{color}' stroke-width='1.4' stroke-linecap='round'/>",
        "echo" => $"<path d='M4.41 16.9A9.2 9.2 0 1 1 19.59 16.9ZM8.2 5.8a0.8 0.8 0 1 0 1.6 0a0.8 0.8 0 1 0 -1.6 0M10.2 5.2a0.8 0.8 0 1 0 1.6 0a0.8 0.8 0 1 0 -1.6 0M12.2 5.2a0.8 0.8 0 1 0 1.6 0a0.8 0.8 0 1 0 -1.6 0M14.2 5.8a0.8 0.8 0 1 0 1.6 0a0.8 0.8 0 1 0 -1.6 0' fill='{color}' fill-rule='evenodd'/><path d='M5.8 19.3h12.4' stroke='{color}' stroke-width='1.6' stroke-linecap='round'/>",
        "nest" => $"<path d='M3 16.5a9 8 0 0 1 18 0z' fill='none' stroke='{color}' stroke-width='1.4' stroke-linejoin='round'/><path d='M3 16.5v1.5a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-1.5' fill='none' stroke='{color}' stroke-width='1.4'/><circle cx='8.6' cy='12.8' r='1' fill='{color}'/><circle cx='10.9' cy='12.8' r='1' fill='{color}'/><circle cx='13.1' cy='12.8' r='1' fill='{color}'/><circle cx='15.4' cy='12.8' r='1' fill='{color}'/>",
        "app" => $"<rect x='3' y='4' width='18' height='16' rx='3' fill='none' stroke='{color}' stroke-width='1.4'/><path d='M3 8.5h18' stroke='{color}' stroke-width='1.4'/><path d='M8 12.5v4M12 11v5.5M16 13.5v3' stroke='{color}' stroke-width='1.4' stroke-linecap='round'/>",
        "mixer" => $"<path d='M6 3v18M12 3v18M18 3v18' stroke='{color}' stroke-width='1.4' stroke-linecap='round' opacity='.55'/><rect x='3' y='12' width='6' height='3.5' rx='1.2' fill='{color}'/><rect x='9' y='6' width='6' height='3.5' rx='1.2' fill='{color}'/><rect x='15' y='15' width='6' height='3.5' rx='1.2' fill='{color}'/>",
        _ => "",
    };

    public static string Svg(KeyView v)
    {
        bool sel = v.Selected;
        // Mikrofon an: roter Hintergrund (Achtung, man ist zu hören); Mikrofon stumm: grüner Hintergrund.
        // Ton stumm (Lautstärke-Tasten): kein Hintergrund, nur durchgestrichenes Symbol und „Stumm“.
        bool micLive = v.Action == SoundAction.Mic && v.Active && !v.Muted;
        bool micMuted = v.Action == SoundAction.Mic && v.Active && v.Muted;
        string muted = micLive ? LiveMuted : micMuted ? SafeMuted : Muted;
        // Ausgabegerät-Taste mit dem aktuell gewählten Gerät: dicker grauer Rand
        bool currentOut = v.Action == SoundAction.Output && v.Current;
        string iconColor = !v.Active ? muted : currentOut ? Fg : v.Current ? Accent : Fg;
        var sb = new StringBuilder();
        sb.Append("<svg xmlns='http://www.w3.org/2000/svg' width='144' height='144' viewBox='0 0 144 144'>");
        // Hintergrund nur beim Mikrofon (rot = an, grün = stumm); sonst durchsichtig, damit die in BullDeck eingestellte Farbe sichtbar ist
        if (micLive) sb.Append("<rect width='144' height='144' fill='").Append(Live).Append("'/>");
        else if (micMuted) sb.Append("<rect width='144' height='144' fill='").Append(Safe).Append("'/>");
        if (v.Action == SoundAction.Output)
        {
            // Ausgabegerät: Symbol oben, darunter groß das Gerät bzw. der Anzeigetext, ggf. ein Hinweis
            sb.Append("<g transform='translate(45.6 20) scale(2.2)'>").Append(Icon(v.Icon, iconColor)).Append("</g>");
            var lines = Wrap(v.Caption, 12);
            int longest = lines.Max(l => l.Length);
            // gleiche Schriftgröße wie die Prozentzahl der Lautstärke-Taste
            float size = longest <= 6 ? 30 : longest <= 9 ? 24 : 20;
            bool note = v.Value.Length > 0;
            // eine Zeile: auf derselben Höhe wie die Prozentzahl der Lautstärke-Taste
            float y = lines.Count == 1 ? 112 : (note ? 84 : 90);
            foreach (var l in lines) { sb.Append(Text(l, 72, y, size, Fg, "700")); y += size * 1.12f; }
            if (note) sb.Append(Text(Fit(v.Value, 14), 72, 134, 16, !v.Active ? muted : Fg, "600"));
            if (currentOut) sb.Append(Frame());
            sb.Append("</svg>");
            return sb.ToString();
        }
        if (v.Action == SoundAction.AppSelect)
        {
            // App-Taste: statt Symbol der App-Name groß (bis zu zwei Zeilen)
            var lines = Wrap(v.Caption, 12);
            int longest = lines.Max(l => l.Length);
            float size = longest <= 6 ? 32 : longest <= 8 ? 28 : longest <= 10 ? 24 : 20;
            string color = !v.Active ? muted : Fg;
            if (lines.Count == 1) sb.Append(Text(lines[0], 72, 50 + size * 0.35f, size, color, "700"));
            else
            {
                sb.Append(Text(lines[0], 72, 40, size, color, "700"));
                sb.Append(Text(lines[1], 72, 40 + size * 1.15f, size, color, "700"));
            }
        }
        else
        {
            // Keine Beschriftung oben. Symbol – ohne Wert und Pegel (z. B. „Stumm an/aus“) groß und mittig
            // wie die Emojis von Teams Control (98 px), sonst oben über dem Wert
            if (v.Value.Length == 0 && v.Level == null)
                sb.Append("<g transform='translate(23 23) scale(4.0833)'>").Append(Icon(v.Icon, iconColor)).Append("</g>");
            else
                sb.Append("<g transform='translate(45.6 20) scale(2.2)'>").Append(Icon(v.Icon, iconColor)).Append("</g>");
        }
        // Wert
        if (v.Value.Length > 0)
        {
            var value = Fit(v.Value, 11);
            float size = value.Length <= 6 ? 30 : value.Length <= 9 ? 24 : 20;
            // immer dieselbe Höhe (z. B. Mikrofon „An“/„Stumm“ wie die Prozentzahl der Lautstärke)
            sb.Append(Text(value, 72, 112, size, !v.Active ? muted : Fg, "700"));
        }
        // Pegel
        if (v.Level is { } lv)
        {
            float w = 112 * Math.Clamp(lv, 0, 1);
            sb.Append("<rect x='16' y='124' width='112' height='7' rx='3.5' fill='").Append(Track).Append("'/>");
            if (w > 0.5f) sb.Append("<rect x='16' y='124' width='").Append(F(Math.Max(w, 7))).Append("' height='7' rx='3.5' fill='").Append(v.Muted ? muted : Accent).Append("'/>");
        }
        if (sel || currentOut) sb.Append(Frame());
        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>Rand innen an der abgerundeten Tastenkante (BullDeck rundet mit 15 % der Kantenlänge).</summary>
    static string Frame()
    {
        float i = SelWidth / 2, r = 144 * 0.15f - i;
        return $"<rect x='{F(i)}' y='{F(i)}' width='{F(144 - SelWidth)}' height='{F(144 - SelWidth)}' rx='{F(r)}' fill='none' stroke='{SelFrame}' stroke-width='{F(SelWidth)}'/>";
    }

    public static string DataUrl(KeyView v) => "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(Svg(v)));

    static string Text(string s, float x, float y, float size, string color, string weight) =>
        $"<text x='{F(x)}' y='{F(y)}' font-family='Segoe UI, Arial, sans-serif' font-size='{F(size)}' font-weight='{weight}' fill='{color}' text-anchor='middle'>{SecurityElement.Escape(s)}</text>";

    static string F(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Auf höchstens zwei Zeilen umbrechen (an Leerzeichen), zu lange Zeilen kürzen.</summary>
    public static List<string> Wrap(string s, int max)
    {
        s = s.Replace("\r", "").Trim();
        // Eigene Zeilenumbrüche (Anzeigetext mit Enter) übernehmen
        if (s.Contains('\n'))
            return s.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(2).Select(l => Fit(l, max)).ToList();
        if (s.Length <= max || !s.Contains(' ')) return [Fit(s, max)];
        var words = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // Trennstelle mit möglichst gleich langen Zeilen
        int best = 1; int bestLen = int.MaxValue;
        for (int i = 1; i < words.Length; i++)
        {
            int len = Math.Max(string.Join(' ', words[..i]).Length, string.Join(' ', words[i..]).Length);
            if (len < bestLen) { bestLen = len; best = i; }
        }
        return [Fit(string.Join(' ', words[..best]), max), Fit(string.Join(' ', words[best..]), max)];
    }

    /// <summary>Zu lange Texte kürzen („Lautsprecher-Set“ → „Lautsprecher…“).</summary>
    public static string Fit(string s, int max) => s.Length <= max ? s : s[..(max - 1)].TrimEnd() + "…";
}
