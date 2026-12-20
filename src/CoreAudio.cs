using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SoundControl;

/// <summary>
/// Windows-Audio über die Core-Audio-Schnittstellen (dieselben, die der Windows-Lautstärkemixer verwendet).
/// Das Standardgerät wird wie beim Plugin „Audio Switcher“ über IPolicyConfig gesetzt (nicht offiziell dokumentiert,
/// aber seit Windows 7 unverändert).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class CoreAudio : IAudioSystem
{
    readonly IMMDeviceEnumerator _enum = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
    static Guid _ctx = Guid.Empty;
    const int DEVICE_STATE_ACTIVE = 1, CLSCTX_ALL = 23;

    static EDataFlow Df(Flow f) => f == Flow.Output ? EDataFlow.eRender : EDataFlow.eCapture;

    public IReadOnlyList<AudioDevice> Devices(Flow flow)
    {
        var def = DefaultId(flow, ERole.eConsole);
        var list = new List<AudioDevice>();
        _enum.EnumAudioEndpoints(Df(flow), DEVICE_STATE_ACTIVE, out var col);
        col.GetCount(out var n);
        for (uint i = 0; i < n; i++)
        {
            col.Item(i, out var dev);
            dev.GetId(out var id);
            list.Add(new AudioDevice(id, FriendlyName(dev), flow, id == def));
        }
        return list;
    }

    public AudioDevice? Default(Flow flow)
    {
        var dev = DefaultDevice(flow, ERole.eConsole);
        if (dev == null) return null;
        dev.GetId(out var id);
        return new AudioDevice(id, FriendlyName(dev), flow, true);
    }

    string? DefaultId(Flow flow, ERole role)
    {
        var d = DefaultDevice(flow, role);
        if (d == null) return null;
        d.GetId(out var id);
        return id;
    }

    IMMDevice? DefaultDevice(Flow flow, ERole role)
    {
        int hr = _enum.GetDefaultAudioEndpoint(Df(flow), role, out var dev);
        return hr == 0 ? dev : null;   // 0x80070490: kein Gerät vorhanden
    }

    IMMDevice? Device(Flow flow, string? id)
    {
        if (string.IsNullOrEmpty(id)) return DefaultDevice(flow, ERole.eConsole);
        return _enum.GetDevice(id, out var dev) == 0 ? dev : null;
    }

    static IAudioEndpointVolume Endpoint(IMMDevice dev)
    {
        var iid = typeof(IAudioEndpointVolume).GUID;
        dev.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out var o);
        return (IAudioEndpointVolume)o;
    }

    /// <summary>Für „Standard-Mikrofon“: Standard- und Kommunikationsgerät (falls verschieden), damit auch Teams &amp; Co. stumm sind.</summary>
    IEnumerable<IMMDevice> Targets(Flow flow, string? id)
    {
        if (!string.IsNullOrEmpty(id)) { if (Device(flow, id) is { } d) yield return d; yield break; }
        var a = DefaultDevice(flow, ERole.eConsole);
        if (a != null) yield return a;
        if (flow == Flow.Input && DefaultDevice(flow, ERole.eCommunications) is { } c)
        {
            c.GetId(out var cid);
            if (cid != DefaultId(flow, ERole.eConsole)) yield return c;
        }
    }

    public float GetVolume(Flow flow, string? deviceId = null)
    {
        var d = Device(flow, deviceId);
        if (d == null) return 0;
        Endpoint(d).GetMasterVolumeLevelScalar(out var v);
        return v;
    }

    public void SetVolume(float value, Flow flow, string? deviceId = null)
    {
        foreach (var d in Targets(flow, deviceId)) Endpoint(d).SetMasterVolumeLevelScalar(Math.Clamp(value, 0, 1), ref _ctx);
    }

    public bool GetMute(Flow flow, string? deviceId = null)
    {
        var d = Device(flow, deviceId);
        if (d == null) return false;
        Endpoint(d).GetMute(out var m);
        return m;
    }

    public void SetMute(bool mute, Flow flow, string? deviceId = null)
    {
        foreach (var d in Targets(flow, deviceId)) Endpoint(d).SetMute(mute, ref _ctx);
    }

    // ------------------------------------------------------------------ Anwendungen

    sealed record Session(string App, string Name, ISimpleAudioVolume Volume);

    List<Session> Sessions(Flow flow)
    {
        var result = new List<Session>();
        _enum.EnumAudioEndpoints(Df(flow), DEVICE_STATE_ACTIVE, out var col);
        col.GetCount(out var n);
        for (uint i = 0; i < n; i++)
        {
            col.Item(i, out var dev);
            var iid = typeof(IAudioSessionManager2).GUID;
            if (dev.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out var o) != 0) continue;
            var mgr = (IAudioSessionManager2)o;
            if (mgr.GetSessionEnumerator(out var en) != 0) continue;
            en.GetCount(out var count);
            for (int k = 0; k < count; k++)
            {
                if (en.GetSession(k, out var ctl) != 0) continue;
                var c2 = (IAudioSessionControl2)ctl;
                c2.GetState(out var state);
                if (state == 2) continue;   // AudioSessionStateExpired
                string app, name;
                if (c2.IsSystemSoundsSession() == 0) { app = "system"; name = "Systemklänge"; }
                else
                {
                    c2.GetProcessId(out var pid);
                    (app, name) = ProcessName((int)pid);
                    if (app.Length == 0) continue;
                }
                result.Add(new Session(app, name, (ISimpleAudioVolume)ctl));
            }
        }
        return result;
    }

    readonly Dictionary<int, (string app, string name)> _procCache = new();

    /// <summary>Prozessname und Anzeigename (Dateibeschreibung, z. B. „Spotify“); wird je Prozess-ID gemerkt.</summary>
    (string app, string name) ProcessName(int pid)
    {
        lock (_procCache)
            if (_procCache.TryGetValue(pid, out var cached)) return cached;
        (string, string) r;
        try
        {
            using var p = Process.GetProcessById(pid);
            var app = p.ProcessName.ToLowerInvariant();
            string? desc = null;
            try { desc = p.MainModule?.FileVersionInfo.FileDescription; } catch (Exception) { }   // fremde/geschützte Prozesse
            r = (app, !string.IsNullOrWhiteSpace(desc) ? desc.Trim() : char.ToUpperInvariant(app[0]) + app[1..]);
        }
        catch (Exception) { return ("", ""); }
        lock (_procCache) { if (_procCache.Count > 500) _procCache.Clear(); _procCache[pid] = r; }
        return r;
    }

    /// <summary>
    /// Datenschutz-Protokoll von Windows: unter …\CapabilityAccessManager\ConsentStore\microphone steht je Programm
    /// LastUsedTimeStart/LastUsedTimeStop; Stop = 0 heißt „benutzt das Mikrofon gerade“. Nur lesen.
    /// </summary>
    public bool MicInUse()
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            using var root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone");
            return root != null && InUse(root);
        }
        catch (Exception e) { Log.Debug("Mikrofon-Nutzung nicht lesbar: " + e.Message); return false; }

        static bool InUse(Microsoft.Win32.RegistryKey key)
        {
            foreach (var name in key.GetSubKeyNames())
            {
                using var sub = key.OpenSubKey(name);
                if (sub == null) continue;
                if (sub.GetValue("LastUsedTimeStart") is long start && start != 0 && sub.GetValue("LastUsedTimeStop") is long stop && stop == 0) return true;
                // Desktop-Programme (z. B. das neue Teams als .exe) liegen eine Ebene tiefer unter „NonPackaged“
                if (name == "NonPackaged" && InUse(sub)) return true;
            }
            return false;
        }
    }

    public IReadOnlyList<AudioApp> Apps(Flow flow = Flow.Output) =>
        Sessions(flow).GroupBy(s => s.App).Select(g =>
        {
            var first = g.First();
            first.Volume.GetMasterVolume(out var v);
            first.Volume.GetMute(out var m);
            return new AudioApp(g.Key, first.Name, v, m);
        }).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    public bool SetAppVolume(string app, float value, Flow flow = Flow.Output)
    {
        bool any = false;
        foreach (var s in Sessions(flow).Where(s => s.App == SoundController.NormalizeApp(app)))
        {
            s.Volume.SetMasterVolume(Math.Clamp(value, 0, 1), ref _ctx);
            any = true;
        }
        return any;
    }

    public bool SetAppMute(string app, bool mute, Flow flow = Flow.Output)
    {
        bool any = false;
        foreach (var s in Sessions(flow).Where(s => s.App == SoundController.NormalizeApp(app)))
        {
            s.Volume.SetMute(mute, ref _ctx);
            any = true;
        }
        return any;
    }

    // ------------------------------------------------------------------ Standardgerät

    public void SetDefault(string deviceId)
    {
        var pc = (IPolicyConfig)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9"))!)!;
        foreach (var role in new[] { ERole.eConsole, ERole.eMultimedia, ERole.eCommunications })
            Marshal.ThrowExceptionForHR(pc.SetDefaultEndpoint(deviceId, role));
    }

    // ------------------------------------------------------------------ Gerätename

    static PROPERTYKEY FriendlyNameKey = new() { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };

    static string FriendlyName(IMMDevice dev)
    {
        try
        {
            if (dev.OpenPropertyStore(0 /* STGM_READ */, out var store) != 0) return "?";
            var key = FriendlyNameKey;
            store.GetValue(ref key, out var pv);
            try { return pv.vt == 31 /* VT_LPWSTR */ ? Marshal.PtrToStringUni(pv.p) ?? "?" : "?"; }
            finally { PropVariantClear(ref pv); }
        }
        catch (COMException) { return "?"; }
    }

    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pv);

    // ------------------------------------------------------------------ COM-Schnittstellen (Reihenfolge = vtable!)

    enum EDataFlow { eRender, eCapture, eAll }
    enum ERole { eConsole, eMultimedia, eCommunications }

    [StructLayout(LayoutKind.Sequential)]
    struct PROPERTYKEY { public Guid fmtid; public int pid; }

    [StructLayout(LayoutKind.Sequential)]
    struct PROPVARIANT { public ushort vt, r1, r2, r3; public IntPtr p; public IntPtr p2; }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(EDataFlow dataFlow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PROPERTYKEY key);
        [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
        [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
        [PreserveSig] int Commit();
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        [PreserveSig] int GetVolumeStepInfo(out uint step, out uint stepCount);
        [PreserveSig] int VolumeStepUp(ref Guid ctx);
        [PreserveSig] int VolumeStepDown(ref Guid ctx);
        [PreserveSig] int QueryHardwareSupport(out uint mask);
        [PreserveSig] int GetVolumeRange(out float min, out float max, out float increment);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr sessionGuid, uint flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr sessionGuid, uint flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
        [PreserveSig] int RegisterSessionNotification(IntPtr notify);
        [PreserveSig] int UnregisterSessionNotification(IntPtr notify);
        [PreserveSig] int RegisterDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr notify);
        [PreserveSig] int UnregisterDuckNotification(IntPtr notify);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        // IAudioSessionControl
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid ctx);
        [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid ctx);
        [PreserveSig] int GetGroupingParam(out Guid grouping);
        [PreserveSig] int SetGroupingParam(ref Guid grouping, ref Guid ctx);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr notify);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr notify);
        // IAudioSessionControl2
        [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetProcessId(out uint pid);
        [PreserveSig] int IsSystemSoundsSession();   // S_OK (0) = ja, S_FALSE (1) = nein
        [PreserveSig] int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr format);
        [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, int def, IntPtr format);
        [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr endpointFormat, IntPtr mixFormat);
        [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string id, int def, IntPtr defaultPeriod, IntPtr minPeriod);
        [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr period);
        [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr mode);
        [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr mode);
        [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int store, IntPtr key, IntPtr value);
        [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int store, IntPtr key, IntPtr value);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, ERole role);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.Bool)] bool visible);
    }
}
