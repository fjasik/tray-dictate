using System.Globalization;
using System.Text.Json;

namespace TrayDictate.Stt;

/// <summary>The account line in the tray menu: plan and credits, or null when the key can't read them.</summary>
static class ElevenLabsAccount
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public static async Task<string?> DescribeAsync(string apiKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.elevenlabs.io/v1/user/subscription");
        request.Headers.Add("xi-api-key", apiKey);
        try
        {
            using var response = await Http.SendAsync(request);
            // Keys limited to Speech to Text can't read the account (the README's recommended setup): show nothing.
            if (!response.IsSuccessStatusCode) return null;
            return Describe(JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }
    }

    internal static string Describe(JsonElement subscription)
    {
        var tier = subscription.TryGetProperty("tier", out var t) ? t.GetString() ?? "?" : "?";
        tier = tier.Length > 0 ? char.ToUpperInvariant(tier[0]) + tier[1..] : tier;
        if (!subscription.TryGetProperty("character_count", out var used) || !subscription.TryGetProperty("character_limit", out var limit))
            return $"Plan: {tier}";
        return string.Create(CultureInfo.InvariantCulture, $"Plan: {tier} · {used.GetInt64():N0} / {limit.GetInt64():N0} credits used");
    }
}
