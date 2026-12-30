using System.Net;
using System.Text.Json;
using IdmLite.App;
using IdmLite.Core;
using Xunit;

namespace IdmLite.Tests;

public sealed class DesktopPreferencesTests
{
    [Fact]
    public void SetupOnlyOpensOnExplicitRequest()
    {
        Assert.Equal(SetupPrompt.Hint, SetupInvitation.Select(requested: false, empty: true, pingReceived: false));
        Assert.Equal(SetupPrompt.None, SetupInvitation.Select(requested: false, empty: true, pingReceived: true));
        Assert.Equal(SetupPrompt.None, SetupInvitation.Select(requested: false, empty: false, pingReceived: false));
        Assert.Equal(SetupPrompt.Window, SetupInvitation.Select(requested: true, empty: false, pingReceived: true));
    }

    [Fact]
    public void WindowsStartupIsOptInAndAnotherInstallationCannotBeChanged()
    {
        string exe = Path.Combine(Path.GetTempPath(), "portable folder", "idmLite.exe");
        var expected = WindowsStartup.MakeCommand(exe);
        Assert.Equal($"\"{exe}\" --tray", expected);
        Assert.False(WindowsStartup.OwnedState(null, expected));
        Assert.True(WindowsStartup.OwnedState(expected, expected));
        Assert.Null(WindowsStartup.OwnedState(WindowsStartup.MakeCommand("other.exe"), expected));
        Assert.Null(WindowsStartup.OwnedState(expected + " --other", expected));
    }

    [Fact]
    public async Task UpdateCheckIsReadOnlyAndUsesThePinnedSite()
    {
        string sha = new('a', 64);
        var json = JsonSerializer.Serialize(new { version = "0.12.0", sha256 = sha, url = "https://example.invalid" });
        using var http = new HttpClient(new Response(json));
        var release = await PublishedVersion.FetchAsync(http);
        Assert.Equal(new Version(0, 12, 0), release.Version);
        Assert.Equal(sha, release.Sha256);
        Assert.Equal("https://godbutdemi.github.io/idm-lite/", PublishedVersion.Site);
    }

    [Theory]
    [InlineData("0.12.0.0", "a")]
    [InlineData("1.2", "a")]
    [InlineData("0.12.0", "x")]
    [InlineData("0.12.0", "")]
    public async Task UpdateCheckRejectsInvalidReleaseDetails(string version, string digit)
    {
        var json = JsonSerializer.Serialize(new { version, sha256 = string.Concat(Enumerable.Repeat(digit, 64)) });
        using var http = new HttpClient(new Response(json));
        await Assert.ThrowsAsync<InvalidDataException>(() => PublishedVersion.FetchAsync(http));
    }

    [Fact]
    public async Task MixedBundleDoesNotPromptForAnAlreadyCurrentDesktop()
    {
        var doc = new { version = "0.13.4", desktopVersion = "0.13.1", extensionVersion = "0.13.4", sha256 = new string('a', 64) };
        using var client = new HttpClient(new Response(JsonSerializer.Serialize(doc)));
        var release = await PublishedVersion.FetchAsync(client);
        Assert.False(release.NeedsDesktop(new Version(0,13,1)));
        Assert.True(release.NeedsDesktop(new Version(0,13,0)));
        Assert.True(release.NeedsExtension(new Version(0,13,3)));
        Assert.False(release.NeedsExtension(new Version(0,13,4)));
        Assert.False(release.NeedsExtension(null));
    }

    [Theory]
    [InlineData("desktopVersion")]
    [InlineData("extensionVersion")]
    public async Task ExplicitComponentVersionsMustBeValid(string field)
    {
        var doc = new Dictionary<string,string> { ["version"] = "0.14.0", ["sha256"] = new string('e', 64), [field] = "not a version" };
        using var client = new HttpClient(new Response(JsonSerializer.Serialize(doc)));
        await Assert.ThrowsAsync<InvalidDataException>(() => PublishedVersion.FetchAsync(client));
    }

    [Fact]
    public void UpdatePreferencePersistsAndOldConfigsStillLoad()
    {
        var old = JsonSerializer.Deserialize<AppSettings>("{}")!;
        Assert.True(old.CheckForUpdates);
        var updated = JsonSerializer.Serialize(old with { CheckForUpdates = false });
        Assert.False(JsonSerializer.Deserialize<AppSettings>(updated)!.CheckForUpdates);
    }

    private sealed class Response(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("https://godbutdemi.github.io/idm-lite/version.json", request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }
}

public sealed class BrowserExtensionFileTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("idmLite-extension-");
    private readonly string _source;
    private readonly string _target;
    private readonly BrowserExtensionFiles _files;

    public BrowserExtensionFileTests()
    {
        _source = Path.Combine(_root.FullName, "unzipped", "extension");
        _target = Path.Combine(_root.FullName, "stable", "BrowserExtension");
        _files = new BrowserExtensionFiles(_source, _target);
        foreach (var name in new[] { "chrome", "firefox" })
        {
            var folder = Directory.CreateDirectory(Path.Combine(_source, name));
            File.WriteAllText(Path.Combine(folder.FullName, "manifest.json"), name);
            File.WriteAllText(Path.Combine(folder.FullName, "old.js"), "old");
        }
    }

    [Fact]
    public void StableFoldersSurviveZipMoveAndOnlyInstalledFilesAreRemoved()
    {
        Assert.True(_files.Sync());
        Assert.False(_files.Sync());
        string keep = Path.Combine(_files.Chrome, "unrelated.txt");
        File.WriteAllText(keep, "user data");
        var moved = Path.Combine(_root.FullName, "new folder");
        Directory.Move(_source, moved);
        var upgrade = new BrowserExtensionFiles(moved, _target);
        Assert.Equal("chrome", File.ReadAllText(Path.Combine(upgrade.Chrome, "manifest.json")));
        Assert.Equal("firefox", File.ReadAllText(Path.Combine(upgrade.Firefox, "manifest.json")));
        File.Delete(Path.Combine(moved, "chrome", "old.js"));
        File.WriteAllText(Path.Combine(moved, "firefox", "old.js"), "new");
        Assert.True(upgrade.Sync());
        Assert.False(File.Exists(Path.Combine(upgrade.Chrome, "old.js")));
        Assert.Equal("new", File.ReadAllText(Path.Combine(upgrade.Firefox, "old.js")));
        upgrade.Remove();
        Assert.False(Directory.Exists(upgrade.Firefox));
        Assert.False(File.Exists(Path.Combine(upgrade.Chrome, "manifest.json")));
        Assert.Equal("user data", File.ReadAllText(keep));
        Assert.True(File.Exists(Path.Combine(moved, "firefox", "manifest.json")));
    }

    [Fact]
    public void MissingFirefoxPayloadDoesNotLeavePartialInstall()
    {
        File.Delete(Path.Combine(_source, "firefox", "manifest.json"));
        Assert.Throws<FileNotFoundException>(() => _files.Sync());
        Assert.False(Directory.Exists(_target));
    }

    [Fact]
    public void UnrelatedBrowserFilesAreNeverOverwritten()
    {
        Directory.CreateDirectory(_files.Chrome);
        string manifest = Path.Combine(_files.Chrome, "manifest.json");
        File.WriteAllText(manifest, "someone else's extension");
        Assert.Throws<IOException>(() => _files.Sync());
        _files.Remove();
        Assert.Equal("someone else's extension", File.ReadAllText(manifest));
    }

    [Fact]
    public void TamperedInventoryCannotRemoveFilesOutsideExtensionRoot()
    {
        _files.Sync();
        string keep = Path.Combine(_root.FullName, "keep.txt");
        File.WriteAllText(keep, "user data");
        File.WriteAllText(Path.Combine(_target, "idmLite-files.json"), """["chrome/../../../keep.txt"]""");
        Assert.Throws<InvalidDataException>(_files.Remove);
        Assert.True(File.Exists(keep));
    }

    public void Dispose() => _root.Delete(recursive: true);
}
