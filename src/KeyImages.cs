using System.Globalization;
using System.Security;
using System.Text;

namespace SoundControl;

/// <summary>Tastenbilder als SVG (144×144): Beschriftung oben, Symbol, Wert und – bei Lautstärken – ein Pegelbalken.</summary>
public static class KeyImages
{
    const string Fg = "#FFFFFF", Muted = "#9AA0A8", Accent = "#56B4E9", Red = "#E5484D", Track = "#34373D";

    /// <summary>Symbole im 24er-Raster (Linien, 2 px).</summary>
    static string Icon(string name, string color) => name switch
    {
        "speaker" => $"<path d='M3 9.5v5h4l5 4.5v-14L7 9.5z' fill='{color}'/><path d='M15.5 8.5a5 5 0 0 1 0 7M18.5 5.5a9 9 0 0 1 0 13' fill='none' stroke='{color}' stroke-width='2' stroke-linecap='round'/>",
        "speaker-off" => $"<path d='M3 9.5v5h4l5 4.5v-14L7 9.5z' fill='{color}'/><path d='M16 9.5l5 5M21 9.5l-5 5' fill='none' stroke='{color}' stroke-width='2' stroke-linecap='round'/>",
        "mic" => $"<rect x='9' y='2.5' width='6' height='11.5' rx='3' fill='{color}'/><path d='M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5v3.5M8.5 21h7' fill='none' stroke='{color}' stroke-width='2' stroke-linecap='round'/>",
        "mic-off" => $"<rect x='9' y='2.5' width='6' height='11.5' rx='3' fill='{color}'/><path d='M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5v3.5M8.5 21h7' fill='none' stroke='{color}' stroke-width='2' stroke-linecap='round'/><path d='M3.5 3.5l17 17' stroke='#000000' stroke-width='4.5' stroke-linecap='round'/><path d='M3.5 3.5l17 17' stroke='{color}' stroke-width='2' stroke-linecap='round'/>",
        "headphones" => $"<path d='M4 15v-3a8 8 0 0 1 16 0v3' fill='none' stroke='{color}' stroke-width='2' stroke-linecap='round'/><rect x='3' y='14' width='4.5' height='7' rx='1.5' fill='{color}'/><rect x='16.5' y='14' width='4.5' height='7' rx='1.5' fill='{color}'/>",
        "mixer" => $"<path d='M6 3v18M12 3v18M18 3v18' stroke='{color}' stroke-width='2' stroke-linecap='round' opacity='.55'/><rect x='3' y='12' width='6' height='3.5' rx='1.2' fill='{color}'/><rect x='9' y='6' width='6' height='3.5' rx='1.2' fill='{color}'/><rect x='15' y='15' width='6' height='3.5' rx='1.2' fill='{color}'/>",
        _ => "",
    };

    public static string Svg(KeyView v)
    {
        string iconColor = !v.Active ? Muted : v.Muted ? Red : v.Action == SoundAction.Output && v.Value == "aktiv" ? Accent : Fg;
        var sb = new StringBuilder();
        sb.Append("<svg xmlns='http://www.w3.org/2000/svg' width='144' height='144' viewBox='0 0 144 144'>");
        sb.Append("<rect width='144' height='144' fill='#000000'/>");
        // Beschriftung oben
        sb.Append(Text(Fit(v.Caption, 14), 72, 25, 19, Muted, "600"));
        // Symbol
        sb.Append("<g transform='translate(45.6 31) scale(2.2)'>").Append(Icon(v.Icon, iconColor)).Append("</g>");
        // Wert
        if (v.Value.Length > 0)
        {
            var value = Fit(v.Value, 11);
            float size = value.Length <= 6 ? 30 : value.Length <= 9 ? 24 : 20;
            sb.Append(Text(value, 72, v.Level.HasValue ? 112 : 120, size, !v.Active ? Muted : v.Muted ? Red : Fg, "700"));
        }
        // Pegel
        if (v.Level is { } lv)
        {
            float w = 112 * Math.Clamp(lv, 0, 1);
            sb.Append("<rect x='16' y='124' width='112' height='7' rx='3.5' fill='").Append(Track).Append("'/>");
            if (w > 0.5f) sb.Append("<rect x='16' y='124' width='").Append(F(Math.Max(w, 7))).Append("' height='7' rx='3.5' fill='").Append(v.Muted ? Muted : Accent).Append("'/>");
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    public static string DataUrl(KeyView v) => "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(Svg(v)));

    static string Text(string s, float x, float y, float size, string color, string weight) =>
        $"<text x='{F(x)}' y='{F(y)}' font-family='Segoe UI, Arial, sans-serif' font-size='{F(size)}' font-weight='{weight}' fill='{color}' text-anchor='middle'>{SecurityElement.Escape(s)}</text>";

    static string F(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Zu lange Texte kürzen („Lautsprecher-Set“ → „Lautsprecher…“).</summary>
    public static string Fit(string s, int max) => s.Length <= max ? s : s[..(max - 1)].TrimEnd() + "…";
}
