namespace SoundControl;

public enum Flow { Output, Input }

/// <summary>Ein Audiogerät (Lautsprecher, Headset, Mikrofon …).</summary>
public sealed record AudioDevice(string Id, string Name, Flow Flow, bool IsDefault);

/// <summary>
/// Eine Anwendung mit Ton (alle ihre Audiositzungen zusammengefasst, wie im Lautstärkemixer).
/// <paramref name="App"/> ist der Prozessname in Kleinbuchstaben ohne „.exe“, z. B. „spotify“; Systemklänge = „system“.
/// </summary>
public sealed record AudioApp(string App, string Name, float Volume, bool Muted);

/// <summary>
/// Zugriff auf die Windows-Audiogeräte. Lautstärken sind 0..1 (wie im Windows-Lautstärkeregler).
/// Methoden mit Geräte-ID: null = Standardgerät.
/// </summary>
public interface IAudioSystem
{
    IReadOnlyList<AudioDevice> Devices(Flow flow);
    AudioDevice? Default(Flow flow);

    float GetVolume(Flow flow, string? deviceId = null);
    void SetVolume(float value, Flow flow, string? deviceId = null);
    bool GetMute(Flow flow, string? deviceId = null);
    void SetMute(bool mute, Flow flow, string? deviceId = null);

    /// <summary>
    /// Anwendungen mit Audiositzung auf allen aktiven Geräten: Ausgabe = Ton, Eingabe = Mikrofon
    /// (z. B. Teams während eines Anrufs).
    /// </summary>
    IReadOnlyList<AudioApp> Apps(Flow flow = Flow.Output);
    /// <summary>Lautstärke einer Anwendung setzen; false, wenn sie gerade keine Audiositzung hat.</summary>
    bool SetAppVolume(string app, float value, Flow flow = Flow.Output);
    bool SetAppMute(string app, bool mute, Flow flow = Flow.Output);

    /// <summary>
    /// Benutzt gerade irgendein Programm ein Mikrofon? (Gleiche Quelle wie das Mikrofon-Symbol von Windows im Infobereich.)
    /// </summary>
    bool MicInUse();

    /// <summary>Standardgerät für alle Zwecke (Konsole, Multimedia, Kommunikation) setzen.</summary>
    void SetDefault(string deviceId);
}
