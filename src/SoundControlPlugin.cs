using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;

namespace SoundControl;

/// <summary>
/// Plugin im Stream-Deck/OpenDeck-Format für BullDeck: Gesamtlautstärke, Lautstärke pro App, Mikrofon, Ausgabegerät.
/// Die Tasten zeigen den aktuellen Zustand und werden laufend aktualisiert (auch wenn sich etwas in Windows ändert).
///
/// Start: SoundControl.exe -port P -pluginUUID U -registerEvent registerPlugin -info {...}
///        SoundControl.exe list   → zeigt Geräte und Apps mit Ton (Diagnose)
/// </summary>
public static class SoundControlPlugin
{
    sealed class Ctx
    {
        public required SoundAction Action;
        public required string Uuid;
        public JsonObject Settings = new();
        /// <summary>Anzeigetext der Taste (titleParametersDidChange).</summary>
        public string Title = "";
        public string? Image;
        public CancellationTokenSource? Repeat;
    }

    static readonly Dictionary<string, Ctx> Contexts = new();
    static readonly object Lock = new();
    static readonly object AudioLock = new();     // Audio-Aufrufe nacheinander
    static ClientWebSocket? _ws;
    static readonly SemaphoreSlim SendLock = new(1, 1);
    static SoundController _sound = null!;
    static IAudioSystem _audio = null!;
    static Timer? _poll;

    public static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows()) { Console.Error.WriteLine("Nur unter Windows."); return 1; }
        var dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "bullworks-at", "SoundControl");
        Log.ToFile(Path.Combine(dataDir, "sound-control.log"));
        _audio = new CoreAudio();
        _sound = new SoundController(_audio);

        if (args.Length > 0 && args[0] == "list") return ListReport();

        string Arg(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : throw new ArgumentException($"{n} fehlt"); }
        var port = int.Parse(Arg("-port"));
        var uuid = Arg("-pluginUUID");
        var reg = Arg("-registerEvent");

        _ws = new ClientWebSocket();
        _ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}"), default).GetAwaiter().GetResult();
        Send(new JsonObject { ["event"] = reg, ["uuid"] = uuid });
        Log.Info("Sound-Control-Plugin verbunden");

        // Anzeige laufend abgleichen: Lautstärke kann sich auch über Windows, Tastatur oder Apps ändern
        _poll = new Timer(_ => UpdateAll(), null, 500, 500);

        var buf = new byte[1 << 16];
        while (_ws.State == WebSocketState.Open)
        {
            var ms = new MemoryStream();
            WebSocketReceiveResult r;
            try
            {
                do { r = _ws.ReceiveAsync(buf, default).GetAwaiter().GetResult(); ms.Write(buf, 0, r.Count); }
                while (!r.EndOfMessage && r.MessageType != WebSocketMessageType.Close);
            }
            catch (WebSocketException) { break; }
            if (r.MessageType == WebSocketMessageType.Close) break;
            try { Handle(JsonNode.Parse(Encoding.UTF8.GetString(ms.ToArray()))!.AsObject()); }
            catch (Exception e) { Log.Error("Nachricht: " + e.Message); }
        }
        _poll.Dispose();
        return 0;
    }

    static void Send(JsonObject m)
    {
        var ws = _ws;
        if (ws?.State != WebSocketState.Open) return;
        SendLock.Wait();
        try { ws.SendAsync(Encoding.UTF8.GetBytes(m.ToJsonString()), WebSocketMessageType.Text, true, default).GetAwaiter().GetResult(); }
        catch (Exception) { }
        finally { SendLock.Release(); }
    }

    static void Handle(JsonObject m)
    {
        var ev = (string?)m["event"]; var ctx = (string?)m["context"]; var action = (string?)m["action"];
        var settings = m["payload"]?["settings"] as JsonObject;
        switch (ev)
        {
            case "willAppear":
                if (SoundController.ActionOf(action) is not { } a) return;
                lock (Lock) Contexts[ctx!] = new Ctx { Action = a, Uuid = action!, Settings = (JsonObject?)settings?.DeepClone() ?? new JsonObject() };
                UpdateKey(ctx!);
                break;
            case "willDisappear":
                lock (Lock) { if (Contexts.Remove(ctx!, out var gone)) gone.Repeat?.Cancel(); }
                break;
            case "didReceiveSettings":
                lock (Lock) if (Contexts.TryGetValue(ctx!, out var c)) c.Settings = (JsonObject?)settings?.DeepClone() ?? new JsonObject();
                UpdateKey(ctx!);
                break;
            case "titleParametersDidChange":
                lock (Lock) if (Contexts.TryGetValue(ctx!, out var tc)) tc.Title = (string?)m["payload"]?["title"] ?? "";
                UpdateKey(ctx!);
                break;
            case "keyDown":
                KeyDown(ctx!);
                break;
            case "keyUp":
                KeyUp(ctx!);
                break;
            case "sendToPlugin":
                if (m["payload"] is JsonObject p && (string?)p["cmd"] == "lists") Task.Run(() => SendLists(ctx!, action));
                break;
        }
    }

    // ------------------------------------------------------------------ Tasten

    static bool Snapshot(string ctx, out SoundAction a, out ActionSettings s)
    {
        lock (Lock)
        {
            if (!Contexts.TryGetValue(ctx, out var c)) { a = default; s = ActionSettings.Parse(null); return false; }
            a = c.Action; s = ActionSettings.Parse(c.Settings) with { Title = c.Title };
            return true;
        }
    }

    static void KeyDown(string ctx)
    {
        if (!Snapshot(ctx, out var a, out var s)) return;
        if (!DoPress(ctx, a, s)) return;
        if (!SoundController.Repeats(a, s)) return;
        // Gedrückt halten: nach kurzer Pause wiederholen, bis die Taste losgelassen wird
        var cts = new CancellationTokenSource();
        lock (Lock) { if (Contexts.TryGetValue(ctx, out var c)) { c.Repeat?.Cancel(); c.Repeat = cts; } }
        Task.Run(async () =>
        {
            try
            {
                await Task.Delay(450, cts.Token);
                while (!cts.IsCancellationRequested)
                {
                    DoPress(ctx, a, s);
                    await Task.Delay(140, cts.Token);
                }
            }
            catch (TaskCanceledException) { }
        });
    }

    static void KeyUp(string ctx)
    {
        lock (Lock) { if (Contexts.TryGetValue(ctx, out var c)) { c.Repeat?.Cancel(); c.Repeat = null; } }
        if (!Snapshot(ctx, out var a, out var s)) return;
        try { lock (AudioLock) _sound.Release(a, s); }
        catch (Exception e) { Log.Error("Loslassen: " + e.Message); }
        UpdateAll();
    }

    static bool DoPress(string ctx, SoundAction a, ActionSettings s)
    {
        bool ok;
        try { lock (AudioLock) ok = _sound.Press(a, s); }
        catch (Exception e) { Log.Error($"{a}: {e.Message}"); ok = false; }
        if (!ok) Send(new JsonObject { ["event"] = "showAlert", ["context"] = ctx });
        UpdateAll();
        return ok;
    }

    /// <summary>Bild nur senden, wenn es sich geändert hat.</summary>
    static void UpdateKey(string ctx)
    {
        if (!Snapshot(ctx, out var a, out var s)) return;
        string img;
        try { lock (AudioLock) img = KeyImages.DataUrl(_sound.View(a, s)); }
        catch (Exception e) { Log.Debug($"Anzeige {a}: {e.Message}"); return; }
        lock (Lock) { if (!Contexts.TryGetValue(ctx, out var c) || c.Image == img) return; c.Image = img; }
        Send(new JsonObject { ["event"] = "setImage", ["context"] = ctx, ["payload"] = new JsonObject { ["image"] = img, ["target"] = 0 } });
    }

    static int _updating;
    static void UpdateAll()
    {
        if (Interlocked.Exchange(ref _updating, 1) == 1) return;
        try
        {
            List<string> all;
            lock (Lock) all = Contexts.Keys.ToList();
            foreach (var c in all) UpdateKey(c);
        }
        finally { Volatile.Write(ref _updating, 0); }
    }

    // ------------------------------------------------------------------ Einstellungsseite

    static void SendLists(string ctx, string? action)
    {
        JsonObject payload;
        try
        {
            lock (AudioLock)
            {
                JsonArray Devs(Flow f) => new(_audio.Devices(f).Select(d => (JsonNode)new JsonObject { ["id"] = d.Id, ["name"] = d.Name, ["default"] = d.IsDefault }).ToArray());
                payload = new JsonObject
                {
                    ["type"] = "lists",
                    ["outputs"] = Devs(Flow.Output),
                    ["inputs"] = Devs(Flow.Input),
                    ["apps"] = new JsonArray(_audio.Apps().Select(a => (JsonNode)new JsonObject { ["app"] = a.App, ["name"] = a.Name }).ToArray()),
                };
            }
        }
        catch (Exception e) { payload = new JsonObject { ["type"] = "lists", ["error"] = e.Message }; }
        Send(new JsonObject { ["event"] = "sendToPropertyInspector", ["context"] = ctx, ["action"] = action, ["payload"] = payload });
    }

    // ------------------------------------------------------------------ Diagnose

    static int ListReport()
    {
        foreach (var f in new[] { Flow.Output, Flow.Input })
        {
            Console.WriteLine(f == Flow.Output ? "Ausgabegeräte:" : "Eingabegeräte:");
            foreach (var d in _audio.Devices(f))
                Console.WriteLine($"  {(d.IsDefault ? "*" : " ")} {d.Name}  [{d.Id}]  {Math.Round(_audio.GetVolume(f, d.Id) * 100)} %{(_audio.GetMute(f, d.Id) ? " stumm" : "")}");
        }
        Console.WriteLine("Apps mit Ton:");
        foreach (var a in _audio.Apps())
            Console.WriteLine($"    {a.Name} ({a.App})  {Math.Round(a.Volume * 100)} %{(a.Muted ? " stumm" : "")}");
        return 0;
    }
}
