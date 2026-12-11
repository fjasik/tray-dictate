using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using NAudio.Wave;

namespace Spikes;

static class Scribe
{
    public static async Task Run(int seconds, string[] keyterms)
    {
        var key = Environment.GetEnvironmentVariable("ELEVENLABS_API_KEY")
                  ?? ReadCredential("TrayDictate/ElevenLabs")
                  ?? throw new InvalidOperationException("No key: set ELEVENLABS_API_KEY or the TrayDictate/ElevenLabs credential");

        var query = "model_id=scribe_v2_realtime&audio_format=pcm_16000&commit_strategy=vad"
                  + "&vad_silence_threshold_secs=0.6&include_timestamps=true&language_code=en"
                  + string.Concat(keyterms.Select(k => "&keyterms=" + Uri.EscapeDataString(k)));
        using var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader("xi-api-key", key);
        await ws.ConnectAsync(new Uri("wss://api.elevenlabs.io/v1/speech-to-text/realtime?" + query), CancellationToken.None);
        Console.WriteLine("connected — talk now");

        var receive = Task.Run(() => Receive(ws));
        var sendLock = new SemaphoreSlim(1);
        using var wave = new WaveInEvent { WaveFormat = new WaveFormat(16000, 16, 1), BufferMilliseconds = 200 };
        wave.DataAvailable += async (_, e) =>
        {
            var msg = JsonSerializer.Serialize(new
            {
                message_type = "input_audio_chunk",
                audio_base_64 = Convert.ToBase64String(e.Buffer, 0, e.BytesRecorded),
                commit = false,
                sample_rate = 16000,
            });
            await sendLock.WaitAsync();
            try { await ws.SendAsync(Encoding.UTF8.GetBytes(msg), WebSocketMessageType.Text, true, CancellationToken.None); }
            finally { sendLock.Release(); }
        };
        wave.StartRecording();
        await Task.Delay(TimeSpan.FromSeconds(seconds));
        wave.StopRecording();

        await sendLock.WaitAsync();
        var flush = JsonSerializer.Serialize(new { message_type = "input_audio_chunk", audio_base_64 = "", commit = true, sample_rate = 16000 });
        await ws.SendAsync(Encoding.UTF8.GetBytes(flush), WebSocketMessageType.Text, true, CancellationToken.None);
        await Task.WhenAny(receive, Task.Delay(3000));
        Console.WriteLine("done");
    }

    [System.Runtime.InteropServices.DllImport("advapi32", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    static extern bool CredReadW(string target, int type, int flags, out IntPtr cred);
    [System.Runtime.InteropServices.DllImport("advapi32")] static extern void CredFree(IntPtr cred);

    // Generic credential: the secret blob is the UTF-16 key, as cmdkey and CredWrite store it.
    static string? ReadCredential(string target)
    {
        if (!CredReadW(target, 1, 0, out var p)) return null;
        try
        {
            var size = System.Runtime.InteropServices.Marshal.ReadInt32(p, 32);
            var blob = System.Runtime.InteropServices.Marshal.ReadIntPtr(p, 40);
            return System.Runtime.InteropServices.Marshal.PtrToStringUni(blob, size / 2);
        }
        finally { CredFree(p); }
    }

    static async Task Receive(ClientWebSocket ws)
    {
        var buf = new byte[1 << 16];
        var sb = new StringBuilder();
        while (ws.State == WebSocketState.Open)
        {
            var r = await ws.ReceiveAsync(buf, CancellationToken.None);
            if (r.MessageType == WebSocketMessageType.Close) { Console.WriteLine($"closed: {r.CloseStatus} {r.CloseStatusDescription}"); return; }
            sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count));
            if (!r.EndOfMessage) continue;
            var json = sb.ToString(); sb.Clear();
            using var doc = JsonDocument.Parse(json);
            var type = doc.RootElement.GetProperty("message_type").GetString();
            switch (type)
            {
                case "partial_transcript":
                    break;
                case "committed_transcript_with_timestamps":
                    Console.WriteLine($"\nCOMMIT: {doc.RootElement.GetProperty("text").GetString()}");
                    if (doc.RootElement.TryGetProperty("words", out var words) && words.ValueKind == JsonValueKind.Array)
                        foreach (var w in words.EnumerateArray().Where(w => w.GetProperty("type").GetString() == "word"))
                            Console.WriteLine($"   {w.GetProperty("start").GetDouble(),6:F2}-{w.GetProperty("end").GetDouble(),6:F2}  {w.GetProperty("text").GetString()}");
                    break;
                case "committed_transcript":
                    break;
                default:
                    Console.WriteLine($"[{type}] {json}");
                    break;
            }
        }
    }
}
