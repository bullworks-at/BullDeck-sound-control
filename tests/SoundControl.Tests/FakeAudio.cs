namespace SoundControl.Tests;

/// <summary>Nachgebautes Windows-Audio für die Tests.</summary>
public sealed class FakeAudio : IAudioSystem
{
    public sealed class Dev { public required string Id, Name; public Flow Flow; public float Volume = 0.5f; public bool Muted; }
    public readonly List<Dev> Devs = [];
    public string? DefaultOut, DefaultIn;
    public readonly Dictionary<string, AudioApp> AppList = new();
    public readonly Dictionary<string, AudioApp> MicList = new();
    public readonly List<string> Calls = [];

    public FakeAudio Out(string id, string name, bool isDefault = false) { Devs.Add(new Dev { Id = id, Name = name, Flow = Flow.Output }); if (isDefault) DefaultOut = id; return this; }
    public FakeAudio In(string id, string name, bool isDefault = false) { Devs.Add(new Dev { Id = id, Name = name, Flow = Flow.Input }); if (isDefault) DefaultIn = id; return this; }
    public FakeAudio App(string app, string name, float vol = 0.5f, bool muted = false) { AppList[app] = new AudioApp(app, name, vol, muted); return this; }
    public FakeAudio MicApp(string app, string name, bool muted = false) { MicList[app] = new AudioApp(app, name, 1f, muted); return this; }
    Dictionary<string, AudioApp> L(Flow f) => f == Flow.Output ? AppList : MicList;

    Dev? D(Flow f, string? id) => Devs.FirstOrDefault(d => d.Flow == f && d.Id == (id ?? (f == Flow.Output ? DefaultOut : DefaultIn)));
    public Dev Get(string id) => Devs.Single(d => d.Id == id);

    public IReadOnlyList<AudioDevice> Devices(Flow flow) =>
        Devs.Where(d => d.Flow == flow).Select(d => new AudioDevice(d.Id, d.Name, flow, d.Id == (flow == Flow.Output ? DefaultOut : DefaultIn))).ToList();
    public AudioDevice? Default(Flow flow) => Devices(flow).FirstOrDefault(d => d.IsDefault);
    public float GetVolume(Flow flow, string? id = null) => D(flow, id)?.Volume ?? 0;
    public void SetVolume(float v, Flow flow, string? id = null) { if (D(flow, id) is { } d) d.Volume = v; Calls.Add($"vol {flow} {v:0.00}"); }
    public bool GetMute(Flow flow, string? id = null) => D(flow, id)?.Muted ?? false;
    public void SetMute(bool m, Flow flow, string? id = null) { if (D(flow, id) is { } d) d.Muted = m; Calls.Add($"mute {flow} {m}"); }
    /// <summary>Benutzt ein Programm das Mikrofon? (Standard: ja)</summary>
    public bool MicBusy = true;
    public bool MicInUse() => MicBusy;

    public IReadOnlyList<AudioApp> Apps(Flow flow = Flow.Output) => L(flow).Values.ToList();
    public bool SetAppVolume(string app, float v, Flow flow = Flow.Output)
    {
        if (!L(flow).TryGetValue(app, out var a)) return false;
        L(flow)[app] = a with { Volume = v }; return true;
    }
    public bool SetAppMute(string app, bool m, Flow flow = Flow.Output)
    {
        if (!L(flow).TryGetValue(app, out var a)) return false;
        L(flow)[app] = a with { Muted = m }; return true;
    }
    public void SetDefault(string id) { DefaultOut = id; Calls.Add("default " + id); }
}
