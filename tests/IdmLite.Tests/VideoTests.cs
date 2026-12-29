using System.Text;
using IdmLite.Browser;
using IdmLite.Core;
using IdmLite.Video;
using IdmLite.App;
using Xunit;

namespace IdmLite.Tests;

public sealed class VideoTests
{
    [Fact]
    public void HttpCoreHasNoReferenceToTheOptionalMediaAssembly()
    {
        Assert.DoesNotContain(typeof(DownloadManager).Assembly.GetReferencedAssemblies(),
            reference => reference.Name == "IdmLite.Video");
    }

    [Fact]
    public void PolicyDenialIsNotMistakenForMissingVideoFiles()
    {
        var denial = new IOException("policy", unchecked((int)0x800711C7));
        var nested = new TypeInitializationException("IdmLite.Video.VideoTools", denial);
        Assert.Contains("engelledi", VideoLoadError.Reason(nested));
        Assert.Contains("eksik", VideoLoadError.Reason(new FileNotFoundException()));
    }

    [Fact]
    public void AllDownloadAndExecutablePinsAreValidSha256()
    {
        Assert.NotEmpty(VideoTools.PinnedHashes);
        Assert.All(VideoTools.PinnedHashes, hash => Assert.Matches("^[A-F0-9]{64}$", hash));
    }

    [Fact]
    public void VideoRequestUsesOneExplicitUrl()
    {
        Assert.True(BrowserProtocol.TryParse("""{"type":"addDownload","video":true,"url":"https://example.org/clip","finalUrl":"https://example.org/clip","suggestedFilename":"Klip"}"""u8.ToArray(),
            out var message, out _));
        Assert.True(message.Video);
        Assert.Equal("Klip", message.SuggestedFilename);
    }

    [Theory]
    [InlineData("""{"type":"list","video":true}""")]
    [InlineData("""{"type":"ping","video":true}""")]
    [InlineData("""{"type":"addDownload","video":true,"url":"https://example.org","finalUrl":"https://example.net"}""")]
    [InlineData("""{"type":"addDownload","video":true,"url":"https://example.org","cookieHeader":"k=v"}""")]
    [InlineData("""{"type":"addDownload","video":true,"url":"file:///a"}""")]
    public void RejectsInvalidVideoRequests(string json) =>
        Assert.False(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(json), out _, out _));

    [Fact]
    public void OnlyOneVideoAndNoCredentialsOrShell()
    {
        const string url = "https://example.org/watch?v=111&list=222";
        var start = VideoTools.Default.Command(Path.GetTempPath(), url, 256);
        Assert.False(start.UseShellExecute);
        Assert.True(Path.IsPathFullyQualified(start.FileName));
        Assert.Contains("--no-playlist", start.ArgumentList);
        Assert.Contains("--ignore-config", start.ArgumentList);
        Assert.Contains("--no-plugin-dirs", start.ArgumentList);
        Assert.Contains("--no-remote-components", start.ArgumentList);
        Assert.Contains("bv*+ba/b", start.ArgumentList);
        Assert.Contains("res,fps,br", start.ArgumentList);
        Assert.Contains("262144", start.ArgumentList);
        Assert.DoesNotContain(start.ArgumentList, s => s.Contains("cookie", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("--", start.ArgumentList[^2]);
        Assert.Equal(url, start.ArgumentList[^1]);
    }

    [Theory]
    [InlineData("media.mp4", true)]
    [InlineData("media.mkv", true)]
    [InlineData("media.webm.part", false)]
    [InlineData("media.f251.webm", false)]
    [InlineData("media.exe", false)]
    [InlineData("media.html", false)]
    public void OnlyFinalVideoContainersQualify(string file, bool allowed) =>
        Assert.Equal(allowed, VideoResult.IsVideoFile(file));

    [Fact]
    public async Task TamperedHelperFailsBeforeExecution()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var tools = new VideoTools(dir.FullName);
            await File.WriteAllTextAsync(tools.FilePath("yt-dlp.exe"), "invalid");
            await Assert.ThrowsAsync<IOException>(() => tools.VerifyAsync(CancellationToken.None));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task MissingToolsLeaveAnActionablePausedVideoAndManualManagerAvailable()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            await using var manager = new DownloadManager(dir.FullName, new AppSettings { DownloadDirectory = dir.FullName },
                new VideoTools(dir.FullName));
            Assert.Throws<ArgumentException>(() => manager.AddVideo("file:///tmp/movie"));
            Assert.Throws<ArgumentException>(() => manager.AddVideo("https://user:secret@example.org"));
            var id = manager.AddVideo("https://example.invalid/clip", "a/b");
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            DownloadSnapshot snapshot;
            while ((snapshot = manager.GetAll().Single(x => x.Id == id)).Status != DownloadStatus.Paused)
                await Task.Delay(50, stop.Token);
            Assert.Equal(Category.Video, snapshot.Category);
            Assert.Contains("Video", snapshot.Error);
            Assert.Equal("a_b", snapshot.FileName);
            Assert.False(File.Exists(snapshot.TargetPath));
        }
        finally { dir.Delete(true); }
    }
}
