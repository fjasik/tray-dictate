using System.Threading.Channels;
using TrayDictate.Audio;
using TrayDictate.Config;
using TrayDictate.Delivery;
using TrayDictate.Stt;
using TrayDictate.Text;

namespace TrayDictate.App;

/// <summary>
/// One dictation, from hotkey to hotkey: mic → ElevenLabs → text processor → target.
/// Owns the safety limits (hard duration cap, silence auto-stop) and the forced phrase cut-off.
/// </summary>
sealed class DictationSession
{
    readonly Settings _settings;
    readonly string _apiKey;
    readonly IAudioSource _audio;
    readonly TextProcessor _text;
    readonly SynchronizationContext _ui;
    readonly Channel<byte[]> _chunks = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true });
    readonly ScribeRealtimeClient _client = new();
    readonly DateTime _started = DateTime.UtcNow;
    DateTime _lastSpeech = DateTime.UtcNow;
    DateTime _lastCommit = DateTime.UtcNow;
    volatile bool _pendingPartial;
    System.Threading.Timer? _watchdog;
    Task? _pump;
    int _stopping;

    public ITarget Target { get; }

    /// <summary>All events are raised on the UI thread.</summary>
    public event Action<string>? Partial;
    public event Action<IReadOnlyList<Output>>? Text;
    /// <summary>The session ended by itself (limit reached or error); the string explains why.</summary>
    public event Action<string, bool>? EndedBySelf;

    public DictationSession(Settings settings, string apiKey, IAudioSource audio, ITarget target, TextProcessor text, SynchronizationContext ui)
    {
        _settings = settings;
        _apiKey = apiKey;
        _audio = audio;
        Target = target;
        _text = text;
        _ui = ui;
    }

    public async Task StartAsync()
    {
        _audio.Chunk += chunk => _chunks.Writer.TryWrite(chunk);
        _audio.Failed += message => _ui.Post(_ => _ = EndAsync(message, error: true), null);
        // Record from the first moment: what's said while the connection opens is queued, not lost.
        _audio.Start();

        _client.Partial += text =>
        {
            _lastSpeech = DateTime.UtcNow;
            _pendingPartial = true;
            _ui.Post(_ => Partial?.Invoke(text), null);
        };
        _client.Committed += phrase =>
        {
            _lastCommit = DateTime.UtcNow;
            _pendingPartial = false;
            if (phrase.Text.Trim().Length > 0) _lastSpeech = DateTime.UtcNow;
            Log.Transcript(phrase.Text);
            _ui.Post(_ => Text?.Invoke(_text.Process(phrase)), null);
        };
        _client.Failed += e => _ui.Post(_ => _ = EndAsync(e.Message, error: true), null);

        var options = new ScribeOptions(_settings.Model, _settings.Language, _settings.SecondaryLanguage, _settings.PhrasePause, _settings.Keyterms, _settings.Fillers == "remove");
        await _client.ConnectAsync(_apiKey, options, CancellationToken.None);
        _pump = Task.Run(PumpAsync);
        _watchdog = new System.Threading.Timer(_ => Watchdog(), null, 250, 250);
    }

    async Task PumpAsync()
    {
        await foreach (var chunk in _chunks.Reader.ReadAllAsync())
            await _client.SendAudioAsync(chunk);
    }

    void Watchdog()
    {
        var now = DateTime.UtcNow;
        if (_settings.MaxDuration > TimeSpan.Zero && now - _started > _settings.MaxDuration)
            _ui.Post(_ => _ = EndAsync($"Stopped after {Describe(_settings.MaxDuration)} (recording.max_duration).", error: false), null);
        else if (_settings.AutoStopAfterSilence > TimeSpan.Zero && now - _lastSpeech > _settings.AutoStopAfterSilence)
            _ui.Post(_ => _ = EndAsync($"Stopped after {Describe(_settings.AutoStopAfterSilence)} without speech.", error: false), null);
        else if (_pendingPartial && now - _lastCommit > _settings.MaxPhrase)
        {
            // Continuous sound (music, a TV) never gives the server a pause; cut the phrase ourselves.
            _lastCommit = now;
            _ = _client.CommitAsync();
        }
    }

    static string Describe(TimeSpan t) => t.TotalMinutes >= 1 && t.Seconds == 0 ? $"{t.TotalMinutes:0} min" : $"{t.TotalSeconds:0} s";

    async Task EndAsync(string reason, bool error)
    {
        if (await StopCoreAsync()) EndedBySelf?.Invoke(reason, error);
    }

    /// <summary>Stops recording, lets the last phrase arrive, closes. Safe to call more than once.</summary>
    public Task StopAsync() => StopCoreAsync();

    async Task<bool> StopCoreAsync()
    {
        if (Interlocked.Exchange(ref _stopping, 1) == 1) return false;
        _watchdog?.Dispose();
        _audio.Stop();
        _chunks.Writer.TryComplete();
        if (_pump != null) { try { await _pump; } catch (Exception e) { Log.Warn($"audio pump: {e.Message}"); } }
        await _client.FinishAsync(TimeSpan.FromSeconds(3));
        await _client.DisposeAsync();
        _audio.Dispose();
        return true;
    }
}
