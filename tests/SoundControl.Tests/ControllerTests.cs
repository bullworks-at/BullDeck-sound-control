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
        Assert.Equal("Lautsprecher", c.View(SoundAction.Output, s).Value);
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
        Assert.False(c.Press(SoundAction.Output, S("{\"mode\":\"set\",\"device\":\"weg\"}")));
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
