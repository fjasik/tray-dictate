using System.Text.Json;
using TrayDictate.App;
using TrayDictate.Stt;
using Xunit;

namespace TrayDictate.Tests;

public class UsageTests
{
    static readonly DateTime Now = new(2026, 12, 11, 14, 0, 0);

    [Fact]
    public void Shows_today_and_month_totals() =>
        Assert.Equal("Dictated: 5 min today · 1.5 h this month",
            Usage.Summary(new() { ["2026-12-11"] = 300, ["2026-12-01"] = 5100, ["2026-11-30"] = 9999 }, Now));

    [Fact]
    public void Shows_nothing_before_anything_is_dictated_this_month() =>
        Assert.Null(Usage.Summary(new() { ["2026-11-30"] = 600 }, Now));

    [Fact]
    public void Describes_plan_and_credits() =>
        Assert.Equal("Plan: Creator · 12,345 / 100,000 credits used",
            ElevenLabsAccount.Describe(JsonDocument.Parse("""{"tier":"creator","character_count":12345,"character_limit":100000}""").RootElement));
}
