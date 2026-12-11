using System.Media;

namespace TrayDictate.Ui;

/// <summary>Two-note cues for start (rising) and stop (falling), synthesised so there's no sound file to ship.</summary>
static class Chime
{
    static readonly SoundPlayer Start = new(Wav(660, 880));
    static readonly SoundPlayer Stop = new(Wav(880, 587));

    public static void PlayStart() => Start.Play();
    public static void PlayStop() => Stop.Play();

    static MemoryStream Wav(double first, double second)
    {
        const int rate = 22050;
        var samples = new List<short>();
        foreach (var freq in new[] { first, second })
        {
            var n = rate * 90 / 1000;
            for (var i = 0; i < n; i++)
            {
                // Short fades on both ends stop the speaker clicking.
                var envelope = Math.Min(1, Math.Min(i, n - i) / (rate * 0.008));
                samples.Add((short)(Math.Sin(2 * Math.PI * freq * i / rate) * envelope * 6000));
            }
        }

        var stream = new MemoryStream();
        var w = new BinaryWriter(stream);
        w.Write("RIFF"u8); w.Write(36 + samples.Count * 2); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(samples.Count * 2);
        foreach (var s in samples) w.Write(s);
        stream.Position = 0;
        return stream;
    }
}
