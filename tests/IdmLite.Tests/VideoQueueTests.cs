using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using IdmLite.App;
using IdmLite.Browser;
using IdmLite.Core;
using IdmLite.Video;
using Xunit;

namespace IdmLite.Tests;

public sealed class VideoQueueTests : IDisposable
{
    private const string Url = "https://www.youtube.com/watch?v=aBCdeFG12_-";
    private readonly string _root = Directory.CreateTempSubdirectory("idmLite-video-").FullName;
    private readonly string _pipe = "queue-" + Guid.NewGuid().ToString("N");
    private AppSettings Settings => new() { DownloadDirectory = _root, GlobalLimitKBps = 256 };
    private static BrowserMessage Request => new()
    {
        Type = "queueVideo", Url = Url, Height = 2160, SuggestedFilename = "Bir video", RequestId = "q"
    };
    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData("https://youtu.be/aBCdeFG12_-?si=temp", Url)]
    [InlineData("https://m.youtube.com/watch?t=10&v=aBCdeFG12_-#clip", Url)]
    [InlineData("https://youtube.com/shorts/aBCdeFG12_-?list=shorts", Url)]
    [InlineData("https://instagram.com/reels/Short_Id/?igsh=example", "https://www.instagram.com/reel/Short_Id/")]
    [InlineData("https://twitter.com/i/web/status/123?s=20", "https://x.com/i/status/123")]
    [InlineData("https://m.tiktok.com/@demo/video/1234?lang=en", "https://www.tiktok.com/@demo/video/1234")]
    public void ManualShareLinksAreNormalizedBeforeChoosingTools(string original, string expected)
    {
        Assert.Equal(expected, VideoShareLink.Normalize(original));
        Assert.False(BrowserProtocol.TryParse(JsonSerializer.SerializeToUtf8Bytes(new {type="queueVideo", url=original}), out _, out _));
        Assert.True(BrowserProtocol.TryParse(JsonSerializer.SerializeToUtf8Bytes(new {type="queueVideo", url=expected}), out _, out _));
    }

    [Theory]
    [InlineData("https://youtube.com@example.org/watch?v=aBCdeFG12_-")]
    [InlineData("https://instagram.com/other/../reel/abc")]
    [InlineData("https://x.com/one/status/123/video/2")]
    [InlineData("https://youtu.be/aBCdeFG12_-/../aBCdeFG12_-")]
    [InlineData("https://youtube.com/watch?v=aBCdeFG12_-&v=ignored")]
    public void AmbiguousOrUnrelatedLinksRemainOutsideTheQueue(string url) =>
        Assert.Equal(url, VideoShareLink.Normalize(url));

    [Fact]
    public async Task ScopedListFindsOlderVideoWithoutDisclosingOtherJobs()
    {
        await using var manager = new DownloadManager(_root, Settings, new Fixture());
        var service = new BrowserTransfers(manager);
        var first = (await service.HandleAsync(Request)).Id!.Value;
        await DownloadTests.WaitForAsync(manager, first, DownloadStatus.Downloading, 3);
        for (int i = 0; i < 51; ++i) await service.HandleAsync(Request);
        var listing = new BrowserMessage { Type = "list" };
        var rows = (await service.HandleAsync(listing)).Downloads!;
        Assert.Equal(50, rows.Count);
        Assert.DoesNotContain(rows, r => r.Id == first);
        var query = listing with { Id = first };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(query, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.True(BrowserProtocol.TryParse(bytes, out _, out _));
        var row = Assert.Single((await service.HandleAsync(query)).Downloads!);
        Assert.True(row.IsVideo);
        Assert.Equal(first, row.Id);
        Assert.Empty((await service.HandleAsync(listing with { Id = Guid.NewGuid() })).Downloads!);
    }

    [Fact]
    public void NativeWindowMessagesRoundTripWithTheDefaultCamelCaseSerializer()
    {
        var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        foreach (var request in new[] { new BrowserMessage { Type = "ping" }, new BrowserMessage { Type = "list" },
            new BrowserMessage { Type = "addDownload", Url = "https://example.org/a.zip" }, Request })
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(request, json);
            Assert.True(BrowserProtocol.TryParse(bytes, out var parsed, out _));
            Assert.Equal(request, parsed);
        }
    }

    [Theory]
    [InlineData(Url, true)]
    [InlineData("https://x.com/name/status/123456", true)]
    [InlineData("https://www.instagram.com/reel/abc-_123/", true)]
    [InlineData("https://www.tiktok.com/@ta.01/video/123", true)]
    [InlineData("https://www.youtube.com/watch?v=abc", false)]
    [InlineData(Url + "&list=foo", false)]
    [InlineData(Url + "#secret", false)]
    [InlineData("https://user:pass@x.com/name/status/1", false)]
    [InlineData("https://x.com/../name/status/1", false)]
    [InlineData("https://x.com.evil/name/status/1", false)]
    [InlineData("https://www.instagram.com/reel/ab%2Fcd/", false)]
    [InlineData("https://127.0.0.1/post/1", false)]
    public void QueueAcceptsOnlyOneCanonicalPost(string url, bool valid)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { type = "queueVideo", url });
        Assert.Equal(valid, BrowserProtocol.TryParse(bytes, out _, out _));
    }

    [Theory]
    [InlineData("\"cookieHeader\":\"secret\"")]
    [InlineData("\"cookieHeader\":null")]
    [InlineData("\"cookieTruncated\":false")]
    [InlineData("\"referrer\":\"https://example.test/\"")]
    [InlineData("\"finalUrl\":\"https://example.test/\"")]
    [InlineData("\"height\":0")]
    [InlineData("\"height\":16385")]
    [InlineData("\"height\":1080.5")]
    [InlineData("\"directory\":\"c:/tmp\"")]
    [InlineData("\"suggestedFilename\":\"bad\\nline\"")]
    public void QueueRejectsHeaderAndControlFields(string extra)
    {
        var json = "{\"type\":\"queueVideo\",\"url\":\"" + Url + "\"," + extra + "}";
        Assert.False(BrowserProtocol.TryParse(System.Text.Encoding.UTF8.GetBytes(json), out _, out _));
    }

    [Fact]
    public async Task ColdNativeRequestUsesRealQueueTracksProgressAndPersistsVerifiedOutput()
    {
        var provider = new Fixture();
        Guid id;
        await using (var manager = new DownloadManager(_root, Settings, provider))
        {
            var service = new BrowserTransfers(manager);
            await using var server = new PipeServer(_pipe, service.HandleAsync);
            string appPath = Path.Combine(_root, "idmLite.exe");
            File.WriteAllBytes(appPath, []);
            File.WriteAllText(Path.Combine(_root, "app.json"), JsonSerializer.Serialize(new { appPath }));
            var host = new NativeBridge(_root, _pipe, _ => server.Start());
            var bytes = JsonSerializer.SerializeToUtf8Bytes(Request, new JsonSerializerOptions(JsonSerializerDefaults.Web)
                { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
            using var input = new MemoryStream();
            input.Write(BitConverter.GetBytes(bytes.Length));
            input.Write(bytes);
            input.Position = 0;
            using var output = new MemoryStream();
            await host.RunAsync(input, output);
            byte[] reply = output.ToArray();
            Assert.Equal(reply.Length - 4, BinaryPrimitives.ReadInt32LittleEndian(reply));
            using var doc = JsonDocument.Parse(reply.AsMemory(4));
            var ack = doc.RootElement;
            Assert.True(ack.GetProperty("ok").GetBoolean());
            Assert.True(ack.GetProperty("appRunning").GetBoolean());
            Assert.Equal("q", ack.GetProperty("requestId").GetString());
            id = ack.GetProperty("id").GetGuid();
            Task<BrowserReply> List() => PipeClient.RequestAsync(_pipe, new BrowserMessage { Type = "list" });
            await DownloadTests.WaitForAsync(manager, id, DownloadStatus.Downloading, 3);
            var active = Assert.Single((await List()).Downloads!);
            Assert.Equal(50, active.Progress);
            Assert.Equal(3, active.DownloadedBytes);
            Assert.Equal(2048, active.Speed);
            Assert.Equal(1, active.EtaSeconds);
            Assert.NotNull(active.ElapsedSeconds);
            provider.Finish.SetResult();
            var item = await DownloadTests.WaitForAsync(manager, id, DownloadStatus.Completed);
            var row = Assert.Single((await List()).Downloads!);
            Assert.Equal("completed", row.State);
            Assert.Equal("Bir_video.mp4", row.Filename);
            Assert.Equal(3840, row.Width);
            Assert.Equal(2160, row.Height);
            Assert.Equal("vp9", row.Video);
            Assert.Equal("opus", row.Audio);
            Assert.Equal(2, row.Channels);
            Assert.Equal(12.25, row.Duration);
            Assert.True(row.ElapsedSeconds > 0);
            Assert.Equal(6, row.DownloadedBytes);
            Assert.Equal(Convert.ToHexString(SHA256.HashData("sample"u8)), row.Sha256);
            Assert.Equal("sample", await File.ReadAllTextAsync(item.TargetPath));
            Assert.True(item.IsInHistory);
            Assert.False(Directory.Exists(Path.Combine(_root, ".idmLite", id.ToString("N"))));
            if (OperatingSystem.IsWindows() && new DriveInfo(Path.GetPathRoot(_root)!).DriveFormat == "NTFS")
                Assert.Contains("ZoneId=3", await File.ReadAllTextAsync(FileLayout.Long(item.TargetPath) + ":Zone.Identifier"));
            Assert.DoesNotContain("youtube.com", JsonSerializer.Serialize(row));
        }
        await using var reopened = new DownloadManager(_root, Settings, provider);
        var persisted = Assert.Single(reopened.GetAll());
        Assert.Equal(id, persisted.Id);
        Assert.Equal(2160, persisted.Media!.Height);
        Assert.Equal(DownloadStatus.Completed, persisted.Status);
    }

    [Fact]
    public async Task QueueCanPauseRestartAndCancelWithoutLeavingFragments()
    {
        var provider = new Fixture();
        await using var manager = new DownloadManager(_root, Settings, provider);
        await using var server = new PipeServer(_pipe, new BrowserTransfers(manager).HandleAsync);
        server.Start();
        var id = (await PipeClient.RequestAsync(_pipe, Request)).Id!.Value;
        string scratch = Path.Combine(_root, ".idmLite", id.ToString("N"));
        Task<bool> Act(string action) => PipeClient.SendAsync(_pipe, new BrowserMessage
            { Type = "action", Action = action, Id = id });
        await DownloadTests.WaitForAsync(manager, id, DownloadStatus.Downloading, 3);
        Assert.True(await Act("pause"));
        Assert.Equal(DownloadStatus.Paused, Assert.Single(manager.GetAll()).Status);
        Assert.False(Directory.Exists(scratch));
        Assert.True(await Act("resume"));
        await DownloadTests.WaitForAsync(manager, id, DownloadStatus.Downloading, 3);
        Assert.Equal(2, provider.Calls);
        Assert.True(await Act("cancel"));
        Assert.Equal(DownloadStatus.Cancelled, Assert.Single(manager.GetAll()).Status);
        Assert.False(Directory.Exists(scratch));
    }

    [Fact]
    public async Task MissingHelperIsAnExplicitRejectionWithoutAddingAJob()
    {
        await using var manager = new DownloadManager(_root, Settings, new PortableVideoProvider(_root));
        await using var server = new PipeServer(_pipe, new BrowserTransfers(manager).HandleAsync);
        server.Start();
        var result = await PipeClient.RequestAsync(_pipe, Request);
        Assert.False(result.Ok);
        Assert.Equal("unsupported", result.Error);
        Assert.Null(result.Id);
        Assert.Empty(manager.GetAll());
    }

    [Fact]
    public async Task InsufficientQualityFailsWithoutPublishingTheOutput()
    {
        var provider = new Fixture { Height = 720 };
        provider.Finish.SetResult();
        await using var manager = new DownloadManager(_root, Settings, provider);
        var service = new BrowserTransfers(manager);
        var id = (await service.HandleAsync(Request)).Id!.Value;
        var failed = await DownloadTests.WaitForAsync(manager, id, DownloadStatus.Failed);
        Assert.True(failed.IsInHistory);
        Assert.Contains("kalitede", failed.BrowserError);
        Assert.Null(failed.Sha256);
        Assert.Empty(Directory.EnumerateFiles(_root, "*.mp4", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task FailedSetupAndStalePackagesCannotLaunchTheHelper()
    {
        var provider = new PortableVideoProvider(_root);
        foreach (var path in new[] { "runtime/python.exe", "yerel/video_job.py", "tools/ffmpeg.exe",
            "tools/ffprobe.exe", "files.json" })
        {
            string file = Path.Combine(_root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllTextAsync(file, "{}");
        }
        var version = typeof(PortableVideoProvider).Assembly.GetName().Version!.ToString(3);
        string receipt = Path.Combine(_root, "setup.json");
        Assert.False(provider.CanQueue(Url, 2160));
        await File.WriteAllTextAsync(receipt, JsonSerializer.Serialize(new { version, videoReady = false }));
        Assert.False(provider.CanQueue(Url, 2160));
        await File.WriteAllTextAsync(receipt, JsonSerializer.Serialize(new { version = "0.0.1", videoReady = true }));
        Assert.False(provider.CanQueue(Url, 2160));
        await File.WriteAllTextAsync(receipt, JsonSerializer.Serialize(new { version, videoReady = true }));
        Assert.True(provider.CanQueue(Url, 2160));
        Assert.False(provider.CanQueue("https://www.example.org/file", null));
        await Assert.ThrowsAsync<VideoQueueException>(() => provider.VerifyAsync(CancellationToken.None));
    }

    [Fact]
    public void HelperCommandReceivesOnlyFixedArgumentsAndValidatedOutput()
    {
        var start = new PortableVideoProvider(_root).Command(_root);
        Assert.False(start.UseShellExecute);
        Assert.True(start.CreateNoWindow);
        Assert.Equal(Path.Combine(_root, "runtime", "python.exe"), start.FileName);
        Assert.Equal(new[] { "-I", "-B", "-X", "utf8", Path.Combine(_root, "yerel", "video_job.py") }, start.ArgumentList);
        var samples = new List<VideoProgress>();
        var response = new PortableVideoProvider.Response(samples.Add);
        response.Read("""{"bytes":3,"total":6,"speed":2048,"eta":1}""");
        Assert.Equal(new VideoProgress(3, 6, 2048, 1), Assert.Single(samples));
        response.Read("""{"fileName":"media.mkv","title":"Örnek","width":3840,"height":2160,"audio":"aac","video":"h264","duration":10.25,"channels":2}""");
        var result = response.Finish(0);
        Assert.Equal("Örnek", result.Title);
        Assert.Equal("media.mkv", result.FileName);
        Assert.Throws<VideoQueueException>(() => response.Finish(1));
        Assert.Throws<VideoQueueException>(() => response.Read("""{"bytes":10}"""));
    }

    [Fact]
    public void NoRawHelperErrorsOrUnsafeOutputPathsLeakToTheBrowser()
    {
        var response = new PortableVideoProvider.Response(_ => { });
        response.Read("""{"error":"Invalid URL https://example.org/?token=abc"}""");
        Assert.DoesNotContain("token", Assert.Throws<VideoQueueException>(() => response.Finish(1)).Message);
        var unsafeOutput = new PortableVideoProvider.Response(_ => { });
        Assert.Throws<VideoQueueException>(() => unsafeOutput.Read(
            """{"fileName":"../media.mp4","width":1280,"height":720,"audio":"aac","video":"h264","duration":1,"channels":2}"""));
    }

    private sealed class Fixture : IQueuedVideoProvider
    {
        public TaskCompletionSource Finish { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Height { get; init; } = 2160;
        public int Calls { get; private set; }
        public bool Installed => false;
        public bool CanQueue(string url, int? minimumHeight) => url == Url && minimumHeight == 2160;
        public Task InstallAsync(IProgress<int> progress, CancellationToken token) => throw new NotSupportedException();
        public Task<VideoResult> FetchAsync(string url, string directory, int limitKBps,
            Action<long, long?> progress, CancellationToken token) => throw new NotSupportedException();

        public async Task<VideoResult> FetchQueuedAsync(string url, int? minimumHeight, string directory,
            int limitKBps, Action<VideoProgress> progress, CancellationToken token)
        {
            Calls++;
            Assert.True(CanQueue(url, minimumHeight));
            Assert.Equal(256, limitKBps);
            var scratch = Directory.CreateDirectory(Path.Combine(directory, "transfer-0"));
            await File.WriteAllTextAsync(Path.Combine(scratch.FullName, "media.f1.mp4.part"), "sam", token);
            progress(new(3, 6, 2048, 1));
            await Finish.Task.WaitAsync(token);
            await File.WriteAllTextAsync(Path.Combine(directory, "media.mp4"), "sample", token);
            return new VideoResult("media.mp4", "Bir/video", new(3840, Height, "opus", "vp9", 12.25, 2));
        }
    }
}
