using System.Threading.Channels;
using TrayDictate.Audio;
using TrayDictate.Config;
using TrayDictate.Delivery;
using TrayDictate.Stt;
using TrayDictate.Text;

namespace TrayDictate.App;

/// <summary>
/// One dictation, from hotkey to hotkey: mic → ElevenLabs → text processor → target.
/// Owns the safety limits (hard duration cap, silence auto-stop), the forced phrase cut-off,
/// and reconnecting when the connection drops (audio keeps queueing meanwhile, so nothing said is lost).
/// </summary>
sealed class DictationSession
{
    const int MaxReconnects = 3;
    static readonly HashSet<string> Fatal = ["auth_error", "quota_exceeded", "unaccepted_terms", "http"];

    readonly Settings _settings;
    readonly string _apiKey;
    readonly IAudioSource _audio;
    readonly TextProcessor _text;
    readonly SynchronizationContext _ui;
    readonly ScribeOptions _options;
    readonly Channel<byte[]> _chunks = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true });
    readonly DateTime _started = DateTime.UtcNow;
    readonly CancellationTokenSource _stop = new();
    ScribeRealtimeClient _client = new();
    TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    DateTime _lastSpeech = DateTime.UtcNow;
    DateTime _lastCommit = DateTime.UtcNow;
    volatile bool _pendingPartial;
    int _reconnects;
    System.Threading.Timer? _watchdog;
    Task? _pump;
    Task? _start;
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
        _options = new ScribeOptions(settings.Model, settings.Language, settings.SecondaryLanguage, settings.PhrasePause, settings.Keyterms, settings.Fillers == "remove");
    }

    public Task StartAsync() => _start = StartCoreAsync();

    async Task StartCoreAsync()
    {
        _audio.Chunk += chunk => _chunks.Writer.TryWrite(chunk);
        _audio.Failed += message => _ui.Post(_ => _ = EndAsync(message, error: true), null);
        // Record from the first moment: what's said while the connection opens is queued, not lost.
        _audio.Start();

        await ConnectAsync(_client);
        _pump = Task.Run(PumpAsync);
        _watchdog = new System.Threading.Timer(_ => Watchdog(), null, 250, 250);
    }

    async Task ConnectAsync(ScribeRealtimeClient client)
    {
        client.Partial += text =>
        {
            _lastSpeech = DateTime.UtcNow;
            _pendingPartial = true;
            _ui.Post(_ => Partial?.Invoke(text), null);
        };
        client.Committed += phrase =>
        {
            _lastCommit = DateTime.UtcNow;
            _pendingPartial = false;
            if (phrase.Text.Trim().Length > 0) _lastSpeech = DateTime.UtcNow;
            Log.Transcript(phrase.Text);
            _ui.Post(_ => Text?.Invoke(_text.Process(phrase)), null);
        };
        client.Failed += e => _ = OnClientFailedAsync(client, e);
        await client.ConnectAsync(_apiKey, _options, _stop.Token);
        _connected.TrySetResult();
    }

    async Task OnClientFailedAsync(ScribeRealtimeClient failed, ScribeException e)
    {
        if (failed != _client || _stopping == 1) return;
        if (Fatal.Contains(e.Kind) || _reconnects >= MaxReconnects)
        {
            _ui.Post(_ => _ = EndAsync(_reconnects >= MaxReconnects ? $"{e.Message} (gave up after {MaxReconnects} reconnects)" : e.Message, error: true), null);
            return;
        }

        _reconnects++;
        Log.Warn($"{e.Message}; reconnecting ({_reconnects}/{MaxReconnects})");
        _connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await failed.DisposeAsync();
        await Task.Delay(TimeSpan.FromSeconds(_reconnects));
        if (_stopping == 1) return;
        _client = new ScribeRealtimeClient();
        try { await ConnectAsync(_client); }
        catch (Exception ex) when (ex is ScribeException or OperationCanceledException)
        {
            await OnClientFailedAsync(_client, ex as ScribeException ?? new ScribeException("network", "ElevenLabs didn't answer in time."));
        }
    }

    async Task PumpAsync()
    {
        await foreach (var chunk in _chunks.Reader.ReadAllAsync())
        {
            // While reconnecting, wait here: later chunks keep queueing in the channel.
            while (true)
            {
                try { await _connected.Task.WaitAsync(_stop.Token); }
                catch (OperationCanceledException) { return; }
                var client = _client;
                if (!client.IsOpen) { await Task.Delay(50); continue; }
                await client.SendAudioAsync(chunk);
                break;
            }
        }
    }

    void Watchdog()
    {
        var now = DateTime.UtcNow;
        if (_settings.MaxDuration > TimeSpan.Zero && now - _started > _settings.MaxDuration)
            _ui.Post(_ => _ = EndAsync($"Stopped after {Describe(_settings.MaxDuration)} (recording.max_duration).", error: false), null);
        else if (_settings.AutoStopAfterSilence > TimeSpan.Zero && now - _lastSpeech > _settings.AutoStopAfterSilence)
            _ui.Post(_ => _ = EndAsync($"Stopped after {Describe(_settings.AutoStopAfterSilence)} without speech.", error: false), null);
        else if (_pendingPartial && now - _lastCommit > _settings.MaxPhrase && _client.IsOpen)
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

    /// <summary>Stops recording, lets the last phrase arrive, closes. Safe to call more than once, and before start finished.</summary>
    public Task StopAsync() => StopCoreAsync();

    async Task<bool> StopCoreAsync()
    {
        if (Interlocked.Exchange(ref _stopping, 1) == 1) return false;
        _watchdog?.Dispose();
        _audio.Stop();
        // Let a connect that's still in flight finish (or fail) before tearing it down.
        if (_start != null) { try { await _start; } catch (Exception e) when (e is ScribeException or OperationCanceledException) { } }
        _watchdog?.Dispose();
        _chunks.Writer.TryComplete();
        if (_pump != null)
        {
            // Flush queued audio, but don't hang on a dead connection.
            await Task.WhenAny(_pump, Task.Delay(TimeSpan.FromSeconds(3)));
        }
        _stop.Cancel();
        await _client.FinishAsync(TimeSpan.FromSeconds(3));
        await _client.DisposeAsync();
        _audio.Dispose();
        _stop.Dispose();
        return true;
    }
}
