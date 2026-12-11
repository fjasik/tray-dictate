using TrayDictate.Audio;
using TrayDictate.Config;
using TrayDictate.Delivery;
using TrayDictate.Platform;
using TrayDictate.Text;
using TrayDictate.Ui;

namespace TrayDictate.App;

enum DictationState { Idle, Starting, Recording, Finishing }

/// <summary>The dictation state machine. Runs on the UI thread; never more than one session at a time.</summary>
sealed class Controller
{
    readonly TrayUi _tray;
    readonly Func<Settings> _settings;
    readonly SynchronizationContext _ui;
    readonly TargetResolver _targets;
    DictationSession? _session;
    // Where the previous dictation into each target ended, so the next one continues the spacing ("so. Hello").
    readonly Dictionary<string, Tail> _tails = [];
    DateTime? _streamingSince;

    public DictationState State { get; private set; } = DictationState.Idle;
    public event Action? ApiKeyNeeded;

    public Controller(TrayUi tray, Func<Settings> settings, SynchronizationContext ui, TargetResolver targets)
    {
        _tray = tray;
        _settings = settings;
        _ui = ui;
        _targets = targets;
    }

    public void DictateKeyDown()
    {
        if (_settings().HoldMode) { if (State == DictationState.Idle) _ = StartAsync(); }
        else if (State == DictationState.Idle) _ = StartAsync();
        else if (State is DictationState.Recording or DictationState.Starting) _ = StopAsync();
    }

    public void DictateKeyUp()
    {
        if (_settings().HoldMode && State is DictationState.Recording or DictationState.Starting) _ = StopAsync();
    }

    async Task StartAsync()
    {
        var settings = _settings();
        var (key, _) = CredentialStore.Lookup();
        if (key == null)
        {
            ApiKeyNeeded?.Invoke();
            return;
        }

        var target = _targets.Resolve(settings);
        State = DictationState.Starting;
        _tray.SetState(TrayState.Recording, "connecting…");
        _tray.SetTargetLabel(target.Label);

        DictationSession session;
        try
        {
            var audioFile = Environment.GetEnvironmentVariable("TRAYDICTATE_TEST_AUDIO");
            IAudioSource audio = audioFile != null ? new WavFileSource(audioFile) : new MicrophoneSource(settings.Microphone);
            var text = new TextProcessor(settings, _tails.GetValueOrDefault(target.Label));
            session = new DictationSession(settings, key, audio, target, text, _ui);
            session.Text += _ => _tails[target.Label] = text.End;
        }
        catch (InvalidOperationException e)
        {
            Fail(e.Message);
            return;
        }

        _session = session;
        session.Partial += text => _tray.SetLiveText(text);
        session.Text += outputs => Deliver(session.Target, outputs);
        session.EndedBySelf += (reason, error) =>
        {
            if (_session != session) return;
            Finish(session);
            if (error) Fail(reason);
            else _tray.Balloon(reason);
        };

        try
        {
            Log.Info($"dictation started → {target.Label}");
            _streamingSince = DateTime.Now;
            await session.StartAsync();
            if (_session == session && State == DictationState.Starting)
            {
                State = DictationState.Recording;
                _tray.SetState(TrayState.Recording);
                if (settings.Sounds) Chime.PlayStart();
            }
        }
        catch (Exception e) when (e is Stt.ScribeException or OperationCanceledException or InvalidOperationException)
        {
            await session.StopAsync();
            if (_session != session) return;
            Finish(session);
            Fail(e switch
            {
                Stt.ScribeException se => se.Message,
                InvalidOperationException ie => ie.Message,
                _ => "ElevenLabs didn't answer in time.",
            });
        }
    }

    /// <summary>Stops any running dictation, e.g. before the PC sleeps.</summary>
    public Task StopIfRunningAsync() => State == DictationState.Idle ? Task.CompletedTask : StopAsync();

    async Task StopAsync()
    {
        var session = _session;
        if (session == null) return;
        State = DictationState.Finishing;
        _tray.SetState(TrayState.Finishing);
        await session.StopAsync();
        if (_session == session) Finish(session);
    }

    void Finish(DictationSession session)
    {
        _session = null;
        if (State == DictationState.Recording || State == DictationState.Finishing)
            if (_settings().Sounds) Chime.PlayStop();
        if (_streamingSince is { } since) Usage.Add(DateTime.Now - since);
        _streamingSince = null;
        State = DictationState.Idle;
        _tray.SetState(TrayState.Idle);
        _tray.SetTargetLabel(_targets.Describe());
        Log.Info("dictation stopped");
        // Audio buffers and socket frames are garbage now and the app idles until the next F7: return the memory.
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }

    void Deliver(ITarget target, IReadOnlyList<Output> outputs)
    {
        if (outputs.Count == 0) return;
        if (target.Deliver(outputs)) return;
        _targets.Fallback(target, outputs);
    }

    void Fail(string message)
    {
        Log.Warn(message);
        State = DictationState.Idle;
        _tray.SetState(TrayState.Error, message);
        _tray.Balloon(message, error: true);
    }
}
