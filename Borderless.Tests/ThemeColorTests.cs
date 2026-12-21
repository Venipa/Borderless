using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Borderless.Tests;

public class ThemeColorTests
{
    private static readonly string App = Path.GetFullPath(Path.Combine(Here(), "..", "Borderless.App"));

    private static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    [Fact]
    public void EveryColorTokenHasALightValue()
    {
        var css = File.ReadAllText(Path.Combine(App, "Styles", "app.css"));
        var blocks = Regex.Matches(css, @":root:root\[data-aw-fluent\](?:\[data-theme=""light""\])? \{(.*?)\}", RegexOptions.Singleline);
        Assert.Equal(2, blocks.Count);
        Assert.Equal(ColorTokens(blocks[0].Value), ColorTokens(blocks[1].Value));
    }

    [Fact]
    public void NoWhiteOutsideTheTokens()
    {
        foreach (var file in Directory.GetFiles(Path.Combine(App, "Views"), "*.css"))
        {
            Assert.DoesNotContain("rgba(255, 255, 255", File.ReadAllText(file));
        }
    }

    private static List<string> ColorTokens(string block) =>
        [.. Regex.Matches(block, @"(--[\w-]+): (#|rgba|transparent)").Select(m => m.Groups[1].Value).Order()];
}
