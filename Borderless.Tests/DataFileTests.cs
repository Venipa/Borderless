using Borderless.App.Models;
using Borderless.App.Services;

namespace Borderless.Tests;

public sealed class DataFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("borderless-tests-").FullName;

    private string Rules => Path.Combine(_folder, "rules.json");

    public void Dispose() => Directory.Delete(_folder, true);

    [Theory]
    [InlineData("[{\"windowTitle\": \"A\", \"customX\": \"oops\"}]")]
    [InlineData("null")]
    [InlineData("")]
    public void BrokenFileIsKeptBeforeItIsOverwritten(string broken)
    {
        File.WriteAllText(Rules, broken);
        var store = new RuleStore(_folder);
        Assert.Empty(store.Load());
        Assert.Equal(Rules, store.UnreadablePath);
        Assert.Equal(broken, File.ReadAllText(Rules));

        store.Save([new ProcessRule { WindowTitle = "B" }]);
        Assert.Equal(broken, File.ReadAllText(Rules + ".bak"));
        Assert.Null(store.UnreadablePath);

        // Only the unreadable file is kept, not every later save.
        store.Save([]);
        Assert.Equal(broken, File.ReadAllText(Rules + ".bak"));
    }

    [Fact]
    public void LockedFileIsNotOverwritten()
    {
        new RuleStore(_folder).Save([new ProcessRule { WindowTitle = "A" }]);
        var store = new RuleStore(_folder);
        using (new FileStream(Rules, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Empty(store.Load());
            Assert.ThrowsAny<IOException>(() => store.Save([]));
        }

        store.Save([]);
        File.Move(Rules + ".bak", Rules, overwrite: true);
        Assert.Equal("A", Assert.Single(new RuleStore(_folder).Load()).WindowTitle);
    }

    [Fact]
    public void FirstStartIsNotAnError()
    {
        var store = new RuleStore(_folder);
        Assert.Empty(store.Load());
        Assert.Null(store.UnreadablePath);
    }

    [Fact]
    public void NullsInAFileDoNotCrash()
    {
        File.WriteAllText(Rules, """[null, {"windowTitle": null, "executableName": "a.exe"}]""");
        Assert.Equal("", Assert.Single(new RuleStore(_folder).Load()).WindowTitle);

        File.WriteAllText(Path.Combine(_folder, "settings.json"), """{"defaults": null}""");
        Assert.NotNull(new SettingsStore(_folder).Load().Defaults);
    }
}
