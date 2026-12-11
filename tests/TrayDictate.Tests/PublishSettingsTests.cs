using Xunit;

namespace TrayDictate.Tests;

public class PublishSettingsTests
{
    static string Csproj()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "README.md"))) dir = dir.Parent;
        return File.ReadAllText(Path.Combine(dir!.FullName, "src", "TrayDictate", "TrayDictate.csproj"));
    }

    // Trimming isn't supported for WinForms; when tried, the exe started fine but never transcribed.
    [Fact]
    public void Release_exe_is_not_trimmed() => Assert.DoesNotContain("<PublishTrimmed>true", Csproj());

    // A compressed single file inflates every assembly into private memory: 72 MB vs 16 MB after dictating.
    [Fact]
    public void Release_exe_is_not_compressed() => Assert.Contains("<EnableCompressionInSingleFile>false", Csproj());
}
