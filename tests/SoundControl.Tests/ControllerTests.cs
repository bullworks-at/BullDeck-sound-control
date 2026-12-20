using System.Text.Json.Nodes;
using Xunit;

namespace SoundControl.Tests;

public class ControllerTests
{
    static ActionSettings S(string json) => ActionSettings.Parse(JsonNode.Parse(json) as JsonObject);

    [Theory]
    [InlineData(47, 5, true, 50)]
    [InlineData(50, 5, true, 55)]
    [InlineData(47, 5, false, 45)]
    [InlineData(50, 5, false, 45)]
    [InlineData(98, 5, true, 100)]
    [InlineData(2, 5, false, 0)]
    [InlineData(0, 10, false, 0)]
    [InlineData(100, 10, true, 100)]
    public void Steps_snap_to_grid(int cur, int step, bool up, int expected) =>
        Assert.Equal(expected, SoundController.StepPercent(cur, step, up));

    [Fact]
    public void Volume_up_unmutes()
    {
        var a = new FakeAudio().Out("o1", "Lautsprecher", true);
        a.Get("o1").Volume = 0.47f; a.Get("o1").Muted = true;
        Assert.True(new SoundController(a).Press(SoundAction.Volume, S("{\"mode\":\"up\",\"step\":5}")));
        Assert.Equal(0.50f, a.Get("o1").Volume, 3);
        Assert.False(a.Get("o1").Muted);
    }

    [Fact]
    public void Volume_mute_toggles_and_set_value()
    {
        var a = new FakeAudio().Out("o1", "Lautsprecher", true);
        var c = new SoundController(a);
        c.Press(SoundAction.Volume, S("{\"mode\":\"mute\"}"));
        Assert.True(a.Get("o1").Muted);
        c.Press(SoundAction.Volume, S("{\"mode\":\"mute\"}"));
        Assert.False(a.Get("o1").Muted);
        c.Press(SoundAction.Volume, S("{\"mode\":\"set\",\"value\":\"30\"}"));
        Assert.Equal(0.30f, a.Get("o1").Volume, 3);
    }

    [Fact]
    public void App_volume_changes_only_that_app()
    {
        var a = new FakeAudio().Out("o1", "Lautsprecher", true).App("spotify", "Spotify", 0.6f).App("msedge", "Edge", 0.6f);
        var c = new SoundController(a);
        Assert.True(c.Press(SoundAction.AppVolume, S("{\"app\":\"Spotify.exe\",\"mode\":\"down\",\"step\":10}")));
        Assert.Equal(0.5f, a.AppList["spotify"].Volume, 3);
        Assert.Equal(0.6f, a.AppList["msedge"].Volume, 3);
        Assert.Equal(0.5f, a.Get("o1").Volume, 3);   // Gesamtlautstärke unverändert
    }

    [Fact]
    public void App_not_running_fails_and_shows_off()
    {
        var a = new FakeAudio().Out("o1", "Lautsprecher", true);
        var c = new SoundController(a);
        var s = S("{\"app\":\"spotify\",\"mode\":\"up\"}");
        Assert.False(c.Press(SoundAction.AppVolume, s));
        var v = c.View(SoundAction.AppVolume, s);
        Assert.False(v.Active);
        Assert.Equal("aus", v.Value);
        Assert.Equal("Spotify", v.Caption);
    }

    [Fact]
    public void Mic_toggle_and_push_to_talk()
    {
        var a = new FakeAudio().In("i1", "Mikrofon", true);
        var c = new SoundController(a);
        c.Press(SoundAction.Mic, S("{}"));
        Assert.True(a.Get("i1").Muted);
        Assert.Equal("Stumm", c.View(SoundAction.Mic, S("{}")).Value);

        var ptt = S("{\"mode\":\"ptt\"}");
        c.Press(SoundAction.Mic, ptt);
        Assert.False(a.Get("i1").Muted);
        c.Release(SoundAction.Mic, ptt);
        Assert.True(a.Get("i1").Muted);
    }

    [Fact]
    public void Mic_shows_off_when_no_program_uses_it()
    {
        var a = new FakeAudio().In("i1", "Mikrofon", true);
        var c = new SoundController(a);
        a.MicBusy = false;
        var v = c.View(SoundAction.Mic, S("{}"));
        Assert.Equal("Aus", v.Value);
        Assert.False(v.Active);   // kein roter Hintergrund
        a.MicBusy = true;
        v = c.View(SoundAction.Mic, S("{}"));
        Assert.Equal("An", v.Value);
        Assert.True(v.Active);
    }

    [Fact]
    public void Mic_without_device_fails()
    {
        var c = new SoundController(new FakeAudio());
        Assert.False(c.Press(SoundAction.Mic, S("{}")));
        Assert.False(c.View(SoundAction.Mic, S("{}")).Active);
    }

    [Fact]
    public void Output_cycles_through_chosen_devices_and_skips_missing()
    {
        var a = new FakeAudio().Out("o1", "Lautsprecher (Realtek(R) Audio)", true).Out("o2", "Kopfhörer (WH-1000XM4)").Out("o3", "Monitor");
        var c = new SoundController(a);
        var s = S("{\"mode\":\"cycle\",\"devices\":[\"o1\",\"gone\",\"o2\"]}");
        c.Press(SoundAction.Output, s);
        Assert.Equal("o2", a.DefaultOut);
        c.Press(SoundAction.Output, s);
        Assert.Equal("o1", a.DefaultOut);
        Assert.Equal("Lautsprecher", c.View(SoundAction.Output, s).Caption);
    }

    [Fact]
    public void Output_cycle_without_choice_uses_all()
    {
        var a = new FakeAudio().Out("o1", "A", true).Out("o2", "B").Out("o3", "C");
        var c = new SoundController(a);
        foreach (var expected in new[] { "o2", "o3", "o1" })
        {
            c.Press(SoundAction.Output, S("{}"));
            Assert.Equal(expected, a.DefaultOut);
        }
    }

    [Fact]
    public void Output_set_marks_active_device()
    {
        var a = new FakeAudio().Out("o1", "Lautsprecher", true).Out("o2", "Kopfhörer (WH-1000XM4)");
        var c = new SoundController(a);
        var s = S("{\"mode\":\"set\",\"device\":\"o2\"}");
        Assert.False(c.View(SoundAction.Output, s).Active);
        c.Press(SoundAction.Output, s);
        var v = c.View(SoundAction.Output, s);
        Assert.True(v.Active);
        Assert.Equal("WH-1000XM4", v.Caption);
        Assert.True(v.Current);
        Assert.False(c.Press(SoundAction.Output, S("{\"mode\":\"set\",\"device\":\"weg\"}")));
    }

    [Theory]
    [InlineData("up", "speaker-up")]
    [InlineData("down", "speaker-down")]
    [InlineData("set", "speaker")]
    public void Up_and_down_have_own_icons(string mode, string icon)
    {
        var a = new FakeAudio().Out("o1", "Lautsprecher", true).App("spotify", "Spotify");
        var c = new SoundController(a);
        Assert.Equal(icon, c.View(SoundAction.Volume, S($"{{\"mode\":\"{mode}\"}}")).Icon);
        var appIcon = c.View(SoundAction.AppVolume, S($"{{\"mode\":\"{mode}\",\"app\":\"spotify\"}}")).Icon;
        Assert.Equal(mode == "set" ? "mixer" : icon, appIcon);
    }

    [Fact]
    public void Repeat_only_for_up_and_down()
    {
        Assert.True(SoundController.Repeats(SoundAction.Volume, S("{\"mode\":\"up\"}")));
        Assert.True(SoundController.Repeats(SoundAction.AppVolume, S("{\"mode\":\"down\"}")));
        Assert.False(SoundController.Repeats(SoundAction.Volume, S("{\"mode\":\"mute\"}")));
        Assert.False(SoundController.Repeats(SoundAction.Mic, S("{\"mode\":\"up\"}")));
    }

    [Fact]
    public void Settings_defaults_and_limits()
    {
        var s = ActionSettings.Parse(null);
        Assert.Equal(5, s.Step);
        Assert.Equal(50, s.Value);
        var t = S("{\"step\":999,\"value\":-4,\"devices\":[\"a\",null,\"\"]}");
        Assert.Equal(50, t.Step);
        Assert.Equal(0, t.Value);
        Assert.Equal(new[] { "a" }, t.Devices);
    }

    [Theory]
    [InlineData("Lautsprecher (Realtek(R) Audio)", "Lautsprecher")]
    [InlineData("Kopfhörer (WH-1000XM4)", "WH-1000XM4")]
    [InlineData("DELL U2720Q (NVIDIA High Definition Audio)", "DELL U2720Q")]
    [InlineData("Monitor", "Monitor")]
    public void Short_device_names(string name, string expected) => Assert.Equal(expected, SoundController.ShortName(name));

    [Theory]
    [InlineData("com.github.bullworks-at.soundcontrol.volume", SoundAction.Volume)]
    [InlineData("com.github.bullworks-at.soundcontrol.output", SoundAction.Output)]
    public void Action_ids(string uuid, SoundAction expected) => Assert.Equal(expected, SoundController.ActionOf(uuid));
}

public class AppSelectTests
{
    static ActionSettings S(string json) => ActionSettings.Parse(System.Text.Json.Nodes.JsonNode.Parse(json) as System.Text.Json.Nodes.JsonObject);
    static readonly ActionSettings Spotify = S("{\"app\":\"spotify\"}"), Teams = S("{\"app\":\"ms-teams\"}");
    static readonly ActionSettings Up = S("{\"mode\":\"up\",\"step\":10}"), Mute = S("{\"mode\":\"mute\"}");

    static FakeAudio Audio() => new FakeAudio().Out("o1", "Lautsprecher", true).In("i1", "Mikrofon", true)
        .App("spotify", "Spotify", 0.4f).App("ms-teams", "Microsoft Teams", 0.4f).MicApp("ms-teams", "Microsoft Teams");

    [Fact]
    public void Selecting_switches_and_pressing_again_deselects()
    {
        var c = new SoundController(Audio());
        c.Press(SoundAction.AppSelect, Spotify);
        Assert.Equal("spotify", c.ActiveApp);
        Assert.True(c.View(SoundAction.AppSelect, Spotify).Selected);
        Assert.False(c.View(SoundAction.AppSelect, Teams).Selected);

        c.Press(SoundAction.AppSelect, Teams);
        Assert.Equal("ms-teams", c.ActiveApp);
        Assert.False(c.View(SoundAction.AppSelect, Spotify).Selected);
        Assert.True(c.View(SoundAction.AppSelect, Teams).Selected);

        c.Press(SoundAction.AppSelect, Teams);
        Assert.Null(c.ActiveApp);
        Assert.False(c.View(SoundAction.AppSelect, Teams).Selected);
    }

    [Fact]
    public void Volume_keys_act_on_selected_app_only()
    {
        var a = Audio();
        var c = new SoundController(a);
        c.Press(SoundAction.AppSelect, Spotify);
        c.Press(SoundAction.Volume, Up);
        Assert.Equal(0.5f, a.AppList["spotify"].Volume, 3);
        Assert.Equal(0.4f, a.AppList["ms-teams"].Volume, 3);
        Assert.Equal(0.5f, a.Get("o1").Volume, 3);       // Gesamtlautstärke unverändert (Startwert 0,5)
        c.Press(SoundAction.Volume, Mute);
        Assert.True(a.AppList["spotify"].Muted);
        Assert.False(a.Get("o1").Muted);
        var v = c.View(SoundAction.Volume, Up);
        Assert.Equal("Spotify", v.Caption);
        Assert.Equal("Stumm", v.Value);

        c.Press(SoundAction.AppSelect, Spotify);           // abwählen → wieder Gesamtlautstärke
        c.Press(SoundAction.Volume, Up);
        Assert.Equal(0.6f, a.Get("o1").Volume, 3);
        Assert.Equal("Lautstärke", c.View(SoundAction.Volume, Up).Caption);
    }

    [Fact]
    public void Mic_key_acts_on_selected_app()
    {
        var a = Audio();
        var c = new SoundController(a);
        c.Press(SoundAction.AppSelect, Teams);
        c.Press(SoundAction.Mic, S("{}"));
        Assert.True(a.MicList["ms-teams"].Muted);
        Assert.False(a.Get("i1").Muted);                   // Mikrofon selbst bleibt an
        Assert.Equal("Stumm", c.View(SoundAction.Mic, S("{}")).Value);

        var ptt = S("{\"mode\":\"ptt\"}");
        c.Press(SoundAction.Mic, ptt);
        Assert.False(a.MicList["ms-teams"].Muted);
        c.Release(SoundAction.Mic, ptt);
        Assert.True(a.MicList["ms-teams"].Muted);
    }

    [Fact]
    public void Selected_app_without_sound_or_mic_fails()
    {
        var a = Audio();
        var c = new SoundController(a);
        c.Press(SoundAction.AppSelect, Spotify);
        Assert.False(c.Press(SoundAction.Mic, S("{}")));   // Spotify nimmt nichts auf
        Assert.Equal("kein Mikro", c.View(SoundAction.Mic, S("{}")).Value);
        a.AppList.Remove("spotify");
        Assert.False(c.Press(SoundAction.Volume, Up));
        Assert.Equal("aus", c.View(SoundAction.Volume, Up).Value);
        Assert.Equal("gewählt", c.View(SoundAction.AppSelect, Spotify).Value);
    }

    [Fact]
    public void Selected_key_is_green()
    {
        var svg = KeyImages.Svg(new KeyView(SoundAction.AppSelect, "app", "Spotify", "40 %", 0.4f, false, true, Selected: true));
        Assert.Contains("#1E8E3E", svg);
        Assert.DoesNotContain("fill='#000000'", svg);
    }
}

public class AppKeyTextTests
{
    [Theory]
    [InlineData("Spotify", new[] { "Spotify" })]
    [InlineData("Microsoft Teams", new[] { "Microsoft", "Teams" })]
    [InlineData("Google Chrome", new[] { "Google", "Chrome" })]
    [InlineData("Superlangername", new[] { "Superlanger…" })]
    public void App_names_wrap_to_two_lines(string name, string[] expected) => Assert.Equal(expected, KeyImages.Wrap(name, 12));

    [Fact]
    public void App_key_shows_name_instead_of_icon_and_keeps_value_and_bar()
    {
        var svg = KeyImages.Svg(new KeyView(SoundAction.AppSelect, "app", "Spotify", "40 %", 0.4f, false, true, true));
        Assert.DoesNotContain("<g transform", svg);       // kein Symbol
        Assert.Contains("font-size='28'", svg);           // Name groß (sonst 19)
        Assert.Contains("40 %", svg);
        Assert.Contains("y='124'", svg);                  // Balken an gleicher Stelle
    }
}

public class AppKeyTitleTests
{
    static ActionSettings S(string json) => ActionSettings.Parse(System.Text.Json.Nodes.JsonNode.Parse(json) as System.Text.Json.Nodes.JsonObject);

    [Fact]
    public void Display_text_replaces_app_name_and_empty_falls_back()
    {
        var c = new SoundController(new FakeAudio().Out("o1", "Lautsprecher", true).App("spotify", "Spotify"));
        var s = S("{\"app\":\"spotify\"}");
        Assert.Equal("Spotify", c.View(SoundAction.AppSelect, s).Caption);
        Assert.Equal("Musik", c.View(SoundAction.AppSelect, s with { Title = "Musik" }).Caption);
        Assert.Equal("Spotify", c.View(SoundAction.AppSelect, s with { Title = "  " }).Caption);
    }

    [Fact]
    public void Display_text_line_breaks_are_kept()
    {
        Assert.Equal(new[] { "Mein", "Spotify" }, KeyImages.Wrap("Mein\r\nSpotify", 12));
        Assert.Equal(new[] { "A", "B" }, KeyImages.Wrap("A\nB\nC", 12));
    }
}

public class BackgroundTests
{
    [Fact]
    public void Unselected_keys_are_transparent()
    {
        var svg = KeyImages.Svg(new KeyView(SoundAction.Volume, "speaker-up", "Lautstärke", "45 %", 0.45f, false, true));
        Assert.DoesNotContain("<rect width='144'", svg);   // keine Hintergrundfläche → Tastenfarbe aus BullDeck bleibt
    }
}

public class OutputKeyTests
{
    [Fact]
    public void Output_shows_device_title_and_icon()
    {
        var a = new FakeAudio().Out("o1", "Lautsprecher (Realtek(R) Audio)", true).Out("o2", "Kopfhörer (WH-1000XM4)");
        var c = new SoundController(a);
        var s = S("{\"mode\":\"set\",\"device\":\"o2\",\"icon\":\"nest\"}");
        var v = c.View(SoundAction.Output, s);
        Assert.Equal("WH-1000XM4", v.Caption);
        Assert.Equal("nest", v.Icon);
        Assert.Equal("", v.Value);
        // Anzeigetext geht vor
        Assert.Equal("Wohnzimmer", c.View(SoundAction.Output, s with { Title = "Wohnzimmer" }).Caption);
        // Durchschalten zeigt das aktive Gerät
        Assert.Equal("Lautsprecher", c.View(SoundAction.Output, S("{}")).Caption);
    }

    [Theory]
    [InlineData("Kopfhörer (WH-1000XM4)", "headphones")]
    [InlineData("Headset (Jabra Evolve2)", "headset")]
    [InlineData("Lautsprecher (Realtek(R) Audio)", "speakers")]
    [InlineData("Echo Dot-ABC (Bluetooth)", "echo")]
    [InlineData("Wohnzimmer (Google Nest Audio)", "nest")]
    [InlineData("AVR (NVIDIA High Definition Audio)", "headphones")]
    public void Auto_icon_from_name(string name, string icon) =>
        Assert.Equal(icon, SoundController.OutputIcon(S("{}"), name));

    [Fact]
    public void All_output_icons_render()
    {
        foreach (var i in SoundController.OutputIcons)
        {
            var svg = KeyImages.Svg(new KeyView(SoundAction.Output, i, "Kopfhörer Sony", "", null, false, true) { Current = true });
            System.Xml.Linq.XElement.Parse(svg);
            Assert.Contains("Kopfhörer", svg);
        }
    }

    static ActionSettings S(string json) => ActionSettings.Parse(System.Text.Json.Nodes.JsonNode.Parse(json) as System.Text.Json.Nodes.JsonObject);
}
