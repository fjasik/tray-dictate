using System.Globalization;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace TrayDictate.Stt;

sealed record Word(string Text, double Start, double End);

/// <summary>One finished phrase, sent by the server when the speaker pauses (or we force a commit).</summary>
sealed record Phrase(string Text, IReadOnlyList<Word> Words);

sealed record ScribeOptions(string Model, string Language, string SecondaryLanguage, TimeSpan PhrasePause, IReadOnlyList<string> Keyterms, bool RemoveFillers);

sealed class ScribeException(string kind, string message) : Exception(message)
{
    public string Kind { get; } = kind;
}

/// <summary>ElevenLabs Scribe realtime over a WebSocket: 16 kHz mono PCM in, committed phrases with word timings out.</summary>
sealed class ScribeRealtimeClient : IAsyncDisposable
{
    public const int SampleRate = 16000;
    const string Endpoint = "wss://api.elevenlabs.io/v1/speech-to-text/realtime";

    readonly ClientWebSocket _ws = new();
    readonly SemaphoreSlim _send = new(1, 1);
    readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly CancellationTokenSource _cts = new();
    TaskCompletionSource? _commitWaiter;
    Task? _receiveLoop;

    public event Action<string>? Partial;
    public event Action<Phrase>? Committed;
    /// <summary>The session failed or was closed by the server; no more phrases will arrive.</summary>
    public event Action<ScribeException>? Failed;

    public bool IsOpen => _ws.State == WebSocketState.Open;

    public static string BuildQuery(ScribeOptions o)
    {
        var q = new List<string>
        {
            "model_id=" + Uri.EscapeDataString(o.Model),
            "audio_format=pcm_16000",
            "commit_strategy=vad",
            "vad_silence_threshold_secs=" + o.PhrasePause.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture),
            "include_timestamps=true",
            "no_verbatim=" + (o.RemoveFillers ? "true" : "false"),
        };
        if (!o.Language.Equals("auto", StringComparison.OrdinalIgnoreCase) && o.Language.Length > 0)
            q.Add("language_code=" + Uri.EscapeDataString(o.Language));
        if (o.SecondaryLanguage.Length > 0)
            q.Add("secondary_languages=" + Uri.EscapeDataString(o.SecondaryLanguage));
        q.AddRange(o.Keyterms.Select(k => "keyterms=" + Uri.EscapeDataString(k)));
        return string.Join('&', q);
    }

    public async Task ConnectAsync(string apiKey, ScribeOptions options, CancellationToken ct)
    {
        _ws.Options.SetRequestHeader("xi-api-key", apiKey);
        _ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(10);
        try
        {
            await _ws.ConnectAsync(new Uri($"{Endpoint}?{BuildQuery(options)}"), ct);
        }
        catch (WebSocketException e)
        {
            var status = (int)_ws.HttpStatusCode;
            throw status switch
            {
                401 or 403 => new ScribeException("auth_error", "ElevenLabs rejected the API key (or it lacks Speech-to-Text permission)."),
                0 => new ScribeException("network", $"Can't reach ElevenLabs: {e.Message}"),
                _ => new ScribeException("http", $"ElevenLabs refused the connection (HTTP {status})."),
            };
        }
        _receiveLoop = Task.Run(ReceiveLoop);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        await _started.Task.WaitAsync(timeout.Token);
    }

    public async Task SendAudioAsync(ReadOnlyMemory<byte> pcm, bool commit = false)
    {
        var json = JsonSerializer.Serialize(new
        {
            message_type = "input_audio_chunk",
            audio_base_64 = Convert.ToBase64String(pcm.Span),
            commit,
            sample_rate = SampleRate,
        });
        await _send.WaitAsync();
        try
        {
            if (IsOpen) await _ws.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, _cts.Token);
        }
        finally { _send.Release(); }
    }

    /// <summary>Forces the server to finish the current phrase now.</summary>
    public Task CommitAsync() => SendAudioAsync(ReadOnlyMemory<byte>.Empty, commit: true);

    /// <summary>Commits what's left and waits (bounded) for the last phrase before closing.</summary>
    public async Task FinishAsync(TimeSpan wait)
    {
        if (!IsOpen) return;
        var waiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _commitWaiter = waiter;
        await CommitAsync();
        await Task.WhenAny(waiter.Task, Task.Delay(wait));
        await CloseQuietlyAsync("done");
    }

    /// <summary>ElevenLabs sometimes drops the socket instead of finishing the close handshake; that's fine.</summary>
    async Task CloseQuietlyAsync(string reason)
    {
        try
        {
            if (IsOpen) await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, reason, CancellationToken.None);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException) { }
    }

    async Task ReceiveLoop()
    {
        var buffer = new byte[1 << 16];
        var message = new MemoryStream();
        try
        {
            while (_ws.State == WebSocketState.Open)
            {
                var r = await _ws.ReceiveAsync(buffer, _cts.Token);
                if (r.MessageType == WebSocketMessageType.Close)
                {
                    if (r.CloseStatus != WebSocketCloseStatus.NormalClosure)
                        Fail(new ScribeException("closed", $"ElevenLabs closed the session: {r.CloseStatusDescription ?? r.CloseStatus?.ToString()}"));
                    break;
                }
                message.Write(buffer, 0, r.Count);
                if (!r.EndOfMessage) continue;
                Handle(message.ToArray());
                message.SetLength(0);
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException e) { Fail(new ScribeException("network", $"Connection to ElevenLabs dropped: {e.Message}")); }
    }

    void Handle(byte[] json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var type = root.TryGetProperty("message_type", out var t) ? t.GetString() ?? "" : "";
        switch (type)
        {
            case "session_started":
                _started.TrySetResult();
                break;
            case "partial_transcript":
                var partial = root.GetProperty("text").GetString() ?? "";
                if (partial.Length > 0) Partial?.Invoke(partial);
                break;
            case "committed_transcript_with_timestamps":
                Committed?.Invoke(ParsePhrase(root));
                _commitWaiter?.TrySetResult();
                break;
            case "committed_transcript":
                break;
            case "warning":
                break;
            default:
                if (root.TryGetProperty("error", out var err) || type.Contains("error") || type.EndsWith("exceeded") || type.EndsWith("limited"))
                    Fail(new ScribeException(type, Describe(type, err.ValueKind == JsonValueKind.String ? err.GetString() : null)));
                break;
        }
    }

    internal static Phrase ParsePhrase(JsonElement root)
    {
        var words = new List<Word>();
        if (root.TryGetProperty("words", out var ws) && ws.ValueKind == JsonValueKind.Array)
        {
            foreach (var w in ws.EnumerateArray())
            {
                if (w.TryGetProperty("type", out var wt) && wt.GetString() != "word") continue;
                words.Add(new Word(w.GetProperty("text").GetString() ?? "", w.GetProperty("start").GetDouble(), w.GetProperty("end").GetDouble()));
            }
        }
        return new Phrase(root.GetProperty("text").GetString() ?? "", words);
    }

    static string Describe(string type, string? detail) => type switch
    {
        "auth_error" => "ElevenLabs rejected the API key.",
        "quota_exceeded" => "Your ElevenLabs quota is used up.",
        "rate_limited" => "ElevenLabs is rate-limiting requests; try again in a moment.",
        "session_time_limit_exceeded" => "The ElevenLabs session hit its time limit.",
        "unaccepted_terms" => "Accept the ElevenLabs terms of service in your account first.",
        _ => $"ElevenLabs error ({type}){(detail != null ? ": " + detail : "")}",
    };

    void Fail(ScribeException e)
    {
        _started.TrySetException(e);
        _commitWaiter?.TrySetResult();
        Failed?.Invoke(e);
    }

    /// <summary>Checks a key by opening a session and closing it before any audio is sent.</summary>
    public static async Task<string?> ValidateKeyAsync(string apiKey, CancellationToken ct)
    {
        await using var client = new ScribeRealtimeClient();
        try
        {
            await client.ConnectAsync(apiKey, new ScribeOptions("scribe_v2_realtime", "en", "", TimeSpan.FromSeconds(0.6), [], true), ct);
            await client.CloseQuietlyAsync("key check");
            return null;
        }
        catch (ScribeException e) { return e.Message; }
        catch (OperationCanceledException) { return "ElevenLabs didn't answer within 10 seconds."; }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        if (_receiveLoop != null) { try { await _receiveLoop; } catch { } }
        _ws.Dispose();
        _cts.Dispose();
        _send.Dispose();
    }
}
