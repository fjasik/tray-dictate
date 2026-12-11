using TrayDictate.Platform;
using TrayDictate.Stt;
using Xunit;

namespace TrayDictate.Tests;

/// <summary>Talks to the real ElevenLabs API; runs only with TRAYDICTATE_LIVE=1 and a stored key.</summary>
public class LiveTests
{
    static bool Enabled => Environment.GetEnvironmentVariable("TRAYDICTATE_LIVE") == "1";

    [Fact]
    public async Task Stored_key_is_accepted()
    {
        if (!Enabled) return;
        var key = CredentialStore.Lookup().Key;
        Assert.NotNull(key);
        var error = await ScribeRealtimeClient.ValidateKeyAsync(key!, CancellationToken.None);
        Assert.True(error == null, $"{error} (key {CredentialStore.Mask(key!)}, length {key!.Length})");
    }

    [Fact]
    public async Task Bogus_key_is_rejected_with_a_readable_message()
    {
        if (!Enabled) return;
        var error = await ScribeRealtimeClient.ValidateKeyAsync("sk_not_a_real_key_0000", CancellationToken.None);
        Assert.NotNull(error);
        Assert.Contains("ElevenLabs", error);
    }
}
