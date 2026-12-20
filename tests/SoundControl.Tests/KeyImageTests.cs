using System.Xml.Linq;
using Xunit;

namespace SoundControl.Tests;

public class KeyImageTests
{
    [Fact]
    public void Svg_is_valid_xml_with_value_and_level()
    {
        var svg = KeyImages.Svg(new KeyView(SoundAction.Volume, "speaker", "Lautstärke", "45 %", 0.45f, false, true));
        var x = XElement.Parse(svg);
        Assert.Equal("svg", x.Name.LocalName);
        Assert.Contains("45 %", svg);
        Assert.Contains("width='50.4'", svg);   // 112 × 0,45
    }

    [Fact]
    public void Text_is_escaped()
    {
        var svg = KeyImages.Svg(new KeyView(SoundAction.AppVolume, "mixer", "A&B <C>", "1 %", null, false, true));
        XElement.Parse(svg);
        Assert.Contains("A&amp;B &lt;C&gt;", svg);
    }

    [Fact]
    public void Long_text_is_shortened()
    {
        Assert.Equal("Lautsprecher-…", KeyImages.Fit("Lautsprecher-Anlage", 14));
        Assert.Equal("kurz", KeyImages.Fit("kurz", 14));
    }

    [Fact]
    public void Muted_volume_is_not_red()
    {
        var svg = KeyImages.Svg(new KeyView(SoundAction.Volume, "speaker-off", "Lautstärke", "Stumm", 0.3f, true, true));
        Assert.DoesNotContain("#E5484D", svg);
        Assert.Contains("fill='#FFFFFF'", svg);
    }

    [Fact]
    public void Mic_on_is_red_and_muted_mic_is_green()
    {
        var on = KeyImages.Svg(new KeyView(SoundAction.Mic, "mic", "Mikrofon", "An", null, false, true));
        Assert.Contains("<rect width='144' height='144' fill='#C62828'", on);
        var off = KeyImages.Svg(new KeyView(SoundAction.Mic, "mic-off", "Mikrofon", "Stumm", null, true, true));
        Assert.DoesNotContain("#C62828", off);
        Assert.DoesNotContain("#E5484D", off);
        Assert.Contains("<rect width='144' height='144' fill='#1E8E3E'", off);
        Assert.Contains("fill='#FFFFFF'", off);
    }
}
