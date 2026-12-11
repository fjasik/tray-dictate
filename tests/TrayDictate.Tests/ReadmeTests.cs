using TrayDictate.Config;
using Xunit;

namespace TrayDictate.Tests;

public class ReadmeTests
{
    [Fact]
    public void Readme_configuration_section_matches_the_generated_default_config()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "README.md"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var readme = File.ReadAllText(Path.Combine(dir!.FullName, "README.md")).Replace("\r\n", "\n");
        var start = readme.IndexOf("<!-- default-config:start -->\n```ini\n", StringComparison.Ordinal);
        var end = readme.IndexOf("```\n<!-- default-config:end -->", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "README is missing the default-config block");
        var block = readme[(start + "<!-- default-config:start -->\n```ini\n".Length)..end];
        Assert.Equal(ConfigWriter.DefaultFile().Replace("\r\n", "\n"), block);
    }
}
