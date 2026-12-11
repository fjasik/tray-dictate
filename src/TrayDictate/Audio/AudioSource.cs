using NAudio.Wave;

namespace TrayDictate.Audio;

/// <summary>16 kHz, 16-bit mono PCM in ~100 ms chunks.</summary>
interface IAudioSource : IDisposable
{
    event Action<byte[]>? Chunk;
    event Action<string>? Failed;
    void Start();
    void Stop();
}

sealed class MicrophoneSource : IAudioSource
{
    readonly WaveInEvent _wave;

    public event Action<byte[]>? Chunk;
    public event Action<string>? Failed;

    public MicrophoneSource(string nameFilter)
    {
        if (WaveInEvent.DeviceCount == 0) throw new InvalidOperationException("No microphone found. Plug one in, or check Windows sound settings.");
        _wave = new WaveInEvent
        {
            WaveFormat = new WaveFormat(Stt.ScribeRealtimeClient.SampleRate, 16, 1),
            BufferMilliseconds = 100,
            DeviceNumber = FindDevice(nameFilter),
        };
        _wave.DataAvailable += (_, e) => Chunk?.Invoke(e.Buffer.AsSpan(0, e.BytesRecorded).ToArray());
        _wave.RecordingStopped += (_, e) => { if (e.Exception != null) Failed?.Invoke($"Microphone stopped: {e.Exception.Message}"); };
    }

    public static IReadOnlyList<string> DeviceNames() =>
        Enumerable.Range(0, WaveInEvent.DeviceCount).Select(i => WaveInEvent.GetCapabilities(i).ProductName).ToList();

    /// <summary>-1 is the Windows default input device. WaveIn truncates names to 31 characters, so match by substring.</summary>
    static int FindDevice(string filter)
    {
        if (filter.Length == 0) return -1;
        var names = DeviceNames();
        for (var i = 0; i < names.Count; i++)
            if (names[i].Contains(filter, StringComparison.OrdinalIgnoreCase) || filter.Contains(names[i], StringComparison.OrdinalIgnoreCase)) return i;
        throw new InvalidOperationException($"No microphone matching \"{filter}\". Available: {string.Join(", ", names)}");
    }

    public void Start()
    {
        try { _wave.StartRecording(); }
        catch (NAudio.MmException e)
        {
            // Typically: the device was unplugged, is exclusively in use, or microphone access is off in Windows privacy settings.
            throw new InvalidOperationException($"Can't open the microphone ({e.Result}). Check it's plugged in and that microphone access is on in Windows Settings > Privacy.");
        }
    }

    public void Stop()
    {
        try { _wave.StopRecording(); }
        catch (NAudio.MmException) { }
    }

    public void Dispose() => _wave.Dispose();
}

/// <summary>Plays a 16 kHz mono WAV in real time instead of the mic: lets the whole pipeline run unattended in tests.</summary>
sealed class WavFileSource(string path) : IAudioSource
{
    CancellationTokenSource? _cts;

    public event Action<byte[]>? Chunk;
    public event Action<string>? Failed;

    public void Start()
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        Task.Run(async () =>
        {
            try
            {
                using var reader = new WaveFileReader(path);
                if (reader.WaveFormat.SampleRate != 16000 || reader.WaveFormat.Channels != 1 || reader.WaveFormat.BitsPerSample != 16)
                    throw new InvalidOperationException("test audio must be 16 kHz 16-bit mono");
                var buffer = new byte[3200];
                int read;
                while (!token.IsCancellationRequested && (read = reader.Read(buffer, 0, buffer.Length)) > 0)
                {
                    Chunk?.Invoke(buffer.AsSpan(0, read).ToArray());
                    await Task.Delay(100, token);
                }
                // Trailing silence so the server's pause detection can close the last phrase.
                var silence = new byte[3200];
                while (!token.IsCancellationRequested)
                {
                    Chunk?.Invoke(silence);
                    await Task.Delay(100, token);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { Failed?.Invoke(e.Message); }
        });
    }

    public void Stop() => _cts?.Cancel();
    public void Dispose() => _cts?.Dispose();
}
