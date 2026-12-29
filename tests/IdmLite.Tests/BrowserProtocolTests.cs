using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using IdmLite.Browser;
using IdmLite.Core;
using Xunit;

namespace IdmLite.Tests;

public sealed class BrowserProtocolTests : IDisposable
{
    private const string Ping = """{"type":"ping","requestId":"p"}""";
    private const string Setup = """{"type":"ping","openSetup":true,"requestId":"setup"}""";
    private const string ListRequest = """{"type":"list","protocolVersion":2,"requestId":"items"}""";
    private const string Download = """
        {
          "type":"addDownload","requestId":"file","protocolVersion":2,
          "url":"https://example.test/start","finalUrl":"https://example.test/file",
          "referrer":"https://example.test/indir","cookieHeader":"sample=demo",
          "userAgent":"Test/1","suggestedFilename":"Örnek.zip",
          "contentType":"application/zip","totalBytes":128
        }
        """;

    private readonly string _directory = Directory.CreateTempSubdirectory("idmLite-protocol-").FullName;
    private readonly string _pipe = $"idmLite-test-{Guid.NewGuid():N}";

    [Fact]
    public void ParsesUtf8AndDefaultsToV2()
    {
        Assert.True(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(Ping), out var ping, out var id));
        Assert.Equal(2, ping.ProtocolVersion);
        Assert.Equal("p", id);
        Assert.False(ping.OpenSetup);
        Assert.True(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(Download), out var file, out id));
        Assert.Equal("file", id);
        Assert.Equal("Örnek.zip", file.SuggestedFilename);
        Assert.Equal(128L, file.TotalBytes);
        Assert.DoesNotContain("sample=demo", file.ToString());
    }

    [Theory]
    [InlineData("""{"type":"execute"}""")]
    [InlineData("""{"type":"ping","protocolVersion":1}""")]
    [InlineData("""{"type":"ping","type":"addDownload"}""")]
    [InlineData("""{"type":"ping","command":"launch"}""")]
    [InlineData("""{"type":"ping","cookieTruncated":false}""")]
    [InlineData("""{"type":"list","cookieTruncated":true}""")]
    [InlineData("""{"type":"action","action":"pause","id":"fc69941c-e73b-4713-9145-475e86616b40","cookieTruncated":false}""")]
    [InlineData("""{"type":"addDownload","url":"https://a.test","cookieTruncated":true}""")]
    [InlineData("""{"type":"addDownload","url":"https://a.test","cookieHeader":"","cookieTruncated":"false"}""")]
    [InlineData("""{"type":"addDownload","url":"https://a.test","video":true,"cookieHeader":"","cookieTruncated":false}""")]
    [InlineData("""{"type":"addDownload"}""")]
    [InlineData("""{"type":"addDownload","url":"blob:https://example.test/id"}""")]
    [InlineData("""{"type":"addDownload","url":"data:text/plain,X"}""")]
    [InlineData("""{"type":"addDownload","url":"file:///sample.zip"}""")]
    [InlineData("""{"type":"addDownload","url":"https://a.test","finalUrl":"ftp://a.test"}""")]
    [InlineData("""{"type":"addDownload","url":"https://a.test","referrer":"javascript:void(0)"}""")]
    [InlineData("""{"type":"addDownload","url":"https://a.test","cookieHeader":"x=y\r\nX: y"}""")]
    [InlineData("""{"type":"addDownload","url":"https://a.test","userAgent":"X\nY"}""")]
    public void RejectsUnsupportedAndUnsafeMessages(string json)
    {
        Assert.False(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(json), out _, out _));
    }

    [Theory]
    [InlineData("""{"type":"list","openSetup":true}""")]
    [InlineData("""{"type":"list","url":"https://a.test"}""")]
    [InlineData("""{"type":"ping","action":"pause"}""")]
    [InlineData("""{"type":"action","action":"remove"}""")]
    [InlineData("""{"type":"action","action":"pause","id":"unknown"}""")]
    [InlineData("""{"type":"action","action":"remove","id":"00000000-0000-0000-0000-000000000000"}""")]
    [InlineData("""{"type":"action","action":"deleteFile","id":"fc69941c-e73b-4713-9145-475e86616b40"}""")]
    [InlineData("""{"type":"action","action":"resume","id":"fc69941c-e73b-4713-9145-475e86616b40","url":"https://a.test"}""")]
    public void RejectsAmbiguousListsAndInvalidActions(string json)
    {
        Assert.False(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(json), out _, out _));
    }

    [Theory]
    [InlineData("pause")]
    [InlineData("resume")]
    [InlineData("cancel")]
    [InlineData("remove")]
    public async Task ActionForwardsGuidAndRequiresKnownRecord(string action)
    {
        WriteConfig();
        var record = Guid.NewGuid();
        ConcurrentBag<string> mutations = [];
        await using var server = new PipeServer(_pipe, request =>
        {
            bool known = request.Type == "action" && request.Id == record;
            if (known) mutations.Add(request.Action!);
            return Task.FromResult(new BrowserReply(known, true, request.RequestId));
        });
        var host = new NativeBridge(_directory, _pipe, _ => server.Start());
        string Command(Guid id, string requestId) =>
            JsonSerializer.Serialize(new { type = "action", protocolVersion = 2, action, id, requestId });
        var replies = await ExchangeAsync(host, Frames(Command(record, "ok"), Command(Guid.NewGuid(), "missing")));
        Assert.Equal(action, Assert.Single(mutations));
        Assert.Collection(replies,
            reply => Assert.Equal(new BrowserReply(true, true, "ok"), reply),
            reply => Assert.Equal(new BrowserReply(false, true, "missing"), reply));
    }

    [Fact]
    public async Task PassiveListDoesNotStartClosedApp()
    {
        WriteConfig();
        var host = new NativeBridge(_directory, _pipe, _ => Assert.Fail("Unexpected launch."));
        var reply = Assert.Single(await ExchangeAsync(host, Frames(ListRequest)));
        Assert.True(reply.Ok);
        Assert.False(reply.AppRunning);
        Assert.Equal("items", reply.RequestId);
        Assert.Empty(reply.Downloads!);
    }

    [Fact]
    public async Task LargeListKeepsCompleteRecordsWithinResponseLimitAndOnlyListCanReturnRows()
    {
        WriteConfig();
        var rows = Enumerable.Range(0, 2000).Select(index =>
            new BrowserDownload(Guid.NewGuid(), $"Örnek-{index:D4}.zip", "Downloading", 23.5, 1024, 1234567))
            .ToArray();
        await using var server = new PipeServer(_pipe, request =>
            Task.FromResult(new BrowserReply(true, true, request.RequestId, rows)));
        server.Start();
        var host = new NativeBridge(_directory, _pipe, _ => Assert.Fail("Unexpected launch."));
        var replies = await ExchangeAsync(host, Frames(ListRequest, Ping));
        var list = replies[0];
        Assert.True(list.Ok);
        Assert.Equal("items", list.RequestId);
        var downloads = Assert.IsAssignableFrom<IReadOnlyList<BrowserDownload>>(list.Downloads);
        Assert.InRange(downloads.Count, 100, rows.Length - 1);
        Assert.Equal(rows[0] with { State = "downloading" }, downloads[0]);
        Assert.Equal(rows[downloads.Count - 1].Id, downloads[^1].Id);
        Assert.Null(replies[1].Downloads);
    }

    [Fact]
    public void ProductionPipeRequiresExplicitTrustedImagePaths()
    {
        Assert.Throws<ArgumentNullException>(() => new PipeServer("IDMLITE", _ => Task.FromResult(true)));
        Assert.Throws<ArgumentNullException>(() => new PipeServer(BrowserProtocol.PipeName, Accept));
        Assert.Throws<ArgumentException>(() => new PipeServer(BrowserProtocol.PipeName, Accept,
            "relative.exe", "reference.exe"));
        var exe = Path.Combine(_directory, "IdmLite.NativeHost.exe");
        Assert.Throws<ArgumentException>(() => new PipeServer(BrowserProtocol.PipeName, Accept, exe, exe));
    }

    private static Task<BrowserReply> Accept(BrowserMessage message) =>
        Task.FromResult(new BrowserReply(true, true, message.RequestId));

    [Theory]
    [InlineData("match")]
    [InlineData("wrong-path")]
    [InlineData("wrong-bytes")]
    public async Task WindowsPipeChecksActualClientProcessAndReferenceImage(string scenario)
    {
        string current = Environment.ProcessPath!;
        string reference = Path.Combine(_directory, "reference.bin");
        if (scenario == "wrong-bytes") File.WriteAllBytes(reference, [1, 2, 3]);
        else File.Copy(current, reference);
        string expected = scenario == "wrong-path" ? reference : current;
        int calls = 0;
        await using var server = new PipeServer(_pipe, request =>
        {
            Interlocked.Increment(ref calls);
            return Accept(request);
        }, expected, reference);
        server.Start();
        bool authorized = OperatingSystem.IsWindows() && scenario == "match";
        for (int i = 0; i < 2; i++)
        {
            var reply = await PipeClient.RequestAsync(_pipe, new BrowserMessage { Type = "list" });
            Assert.Equal(authorized, reply.Ok);
        }
        Assert.Equal(authorized ? 2 : 0, calls);
    }

    [Fact]
    public void BrowserCookieBudgetIncludesEnvelopeAndPreservesLegacyV2()
    {
        Assert.True(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(Download), out var legacy, out _));
        Assert.Null(legacy.CookieTruncated);
        var tiny = """{"type":"addDownload","url":"https://a.test","cookieHeader":"#","cookieTruncated":false}""";
        var header = "x=" + new string('x', 7998);
        var maximum = tiny.Replace("#", header, StringComparison.Ordinal);
        Assert.True(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(maximum), out var file, out _));
        Assert.Equal(header, file.CookieHeader);
        Assert.False(file.CookieTruncated);
        Assert.False(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(tiny.Replace("#", header + "a",
            StringComparison.Ordinal)), out _, out _));
        Assert.False(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(Download.Replace("sample=demo", header,
            StringComparison.Ordinal)), out _, out _));
    }

    [Theory]
    [InlineData("oturum=ABC123", false)]
    [InlineData("", false)]
    [InlineData("", true)]
    public async Task CookieHandoffThroughNativeFrameAndPipeDownloadsExpectedFile(string marker, bool truncated)
    {
        WriteConfig();
        await using var http = new LocalServer(0);
        var url = new Uri(new Uri(http.Url), "/echo-cookie").AbsoluteUri;
        BrowserMessage? received = null;
        await using var server = new PipeServer(_pipe, request =>
        {
            received = request;
            return Task.FromResult(request.Type == "addDownload" && request.FinalUrl == url);
        });
        server.Start();
        var host = new NativeBridge(_directory, _pipe, _ => Assert.Fail("Unexpected launch."));
        var json = JsonSerializer.Serialize(new {
            type = "addDownload", protocolVersion = 2, requestId = "capture",
            url = "https://example.invalid/redirect", finalUrl = url,
            cookieHeader = marker, cookieTruncated = truncated, suggestedFilename = "fixture.txt"
        });
        var reply = Assert.Single(await ExchangeAsync(host, Frames(json)));
        Assert.Equal(new BrowserReply(true, true, "capture"), reply);
        Assert.NotNull(received);
        Assert.Equal(truncated, received.CookieTruncated);
        Assert.Equal(marker, received.CookieHeader);
        Assert.DoesNotContain("ABC123", received.ToString());
        Assert.Empty(http.Requests);
        // Simulate confirmation only after the same final URL has been accepted by both parsers.
        var request = new DownloadRequest(received.FinalUrl!, received.CookieHeader) { BrowserCookie = true };
        Assert.DoesNotContain("ABC123", request.ToString());
        await using var manager = new DownloadManager(_directory, new AppSettings { DownloadDirectory = _directory });
        var item = await DownloadTests.WaitForAsync(manager, manager.Add(request), DownloadStatus.Completed);
        Assert.Equal(new[] { "HEAD", "GET" }, http.Requests.Select(r => r.Method));
        Assert.All(http.Requests, r => Assert.Equal(marker, r.Cookie ?? ""));
        Assert.Equal(marker, await File.ReadAllTextAsync(item.TargetPath));
    }

    [Fact]
    public void BoundsCookieAndUtf8MessageSizesIndependently()
    {
        var cookie = new string('a', BrowserProtocol.MaxCookieLength + 1);
        var json = Download.Replace("sample=demo", cookie, StringComparison.Ordinal);
        Assert.False(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(json), out _, out _));
        var remaining = BrowserProtocol.MaxBytes - Encoding.UTF8.GetByteCount(Download);
        var exact = Download + new string(' ', remaining);
        Assert.True(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(exact), out _, out _));
        Assert.False(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(exact + " "), out _, out _));
    }

    [Theory]
    [InlineData("00000000")] // Empty.
    [InlineData("01200000")] // 8193 bytes.
    [InlineData("FFFFFFFF")] // Length must not wrap to a negative signed integer.
    [InlineData("0100")] // Truncated length.
    [InlineData("040000007B7D")] // Truncated JSON payload.
    public async Task NativePortRejectsBadFraming(string hex)
    {
        var replies = await ExchangeAsync(new NativeBridge(_directory, _pipe), Convert.FromHexString(hex));
        Assert.False(Assert.Single(replies).Ok);
    }

    [Fact]
    public async Task MissingAppJsonReturnsFailureEvenForPassivePing()
    {
        var host = new NativeBridge(_directory, _pipe, _ => Assert.Fail("Unexpected launch."));
        var replies = await ExchangeAsync(host, Frames(Ping, Download));
        Assert.Collection(replies,
            reply => Assert.Equal(new BrowserReply(false, false, "p"), reply),
            reply => Assert.Equal(new BrowserReply(false, false, "file"), reply));
    }

    [Fact]
    public async Task PassivePingDoesNotStartClosedApp()
    {
        WriteConfig();
        var host = new NativeBridge(_directory, _pipe, _ => Assert.Fail("Unexpected launch."));
        var replies = await ExchangeAsync(host, Frames(Ping));
        Assert.Equal(new BrowserReply(true, false, "p"), Assert.Single(replies));
    }

    [Theory]
    [InlineData(Setup)]
    [InlineData(Download)]
    public async Task ActiveRequestStartsClosedAppThenUsesSamePortForAnotherPing(string json)
    {
        var path = WriteConfig();
        ConcurrentBag<BrowserMessage> received = [];
        await using var server = new PipeServer(_pipe, message =>
        {
            received.Add(message);
            return Task.FromResult(true);
        });
        var host = new NativeBridge(_directory, _pipe, appPath =>
        {
            Assert.Equal(path, appPath);
            server.Start();
        });
        var replies = await ExchangeAsync(host, Frames(json, Ping));
        Assert.True(BrowserProtocol.TryParse(Encoding.UTF8.GetBytes(json), out var request, out var id));
        Assert.Collection(replies,
            reply => Assert.Equal(new BrowserReply(true, true, id), reply),
            reply => Assert.Equal(new BrowserReply(true, true, "p"), reply));
        Assert.Contains(request, received);
        Assert.Contains(received, message => message.RequestId == "p" && message.Type == "ping");
    }

    [Fact]
    public async Task ColdBurstLaunchesOnceAndCanReceiveAnOverlappingUiAcknowledgement()
    {
        WriteConfig();
        int launches = 0;
        TaskCompletionSource<bool> setupAccepted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var server = new PipeServer(_pipe, message =>
        {
            if (message.OpenSetup) setupAccepted.TrySetResult(true);
            return setupAccepted.Task;
        });
        var host = new NativeBridge(_directory, _pipe, _ =>
        {
            Interlocked.Increment(ref launches);
            server.Start();
        });
        var replies = await ExchangeAsync(host, Frames(Download, Setup));
        Assert.Equal(1, launches);
        Assert.Collection(replies,
            reply => Assert.Equal(new BrowserReply(true, true, "file"), reply),
            reply => Assert.Equal(new BrowserReply(true, true, "setup"), reply));
    }

    [Fact]
    public async Task RejectedRequestsDoNotRestartAppOrBreakPort()
    {
        WriteConfig();
        await using var server = new PipeServer(_pipe, m => Task.FromResult(m.Type == "ping"));
        server.Start();
        var host = new NativeBridge(_directory, _pipe, _ => Assert.Fail("Unexpected launch."));
        var replies = await ExchangeAsync(host, Frames("""{"type":"unknown","requestId":"bad"}""", Download, Ping));
        Assert.Collection(replies,
            reply => Assert.Equal(new BrowserReply(false, false, "bad"), reply),
            reply => Assert.Equal(new BrowserReply(false, true, "file"), reply),
            reply => Assert.Equal(new BrowserReply(true, true, "p"), reply));
    }

    [Fact]
    public async Task DirectPipeClientOnlyGetsAcknowledgedAfterUiAccepts()
    {
        TaskCompletionSource<bool> arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> accepted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var server = new PipeServer(_pipe, _ =>
        {
            arrived.SetResult(true);
            return accepted.Task;
        });
        server.Start();
        var pending = PipeClient.SendAsync(_pipe, new BrowserMessage { Type = "ping", OpenSetup = true });
        await arrived.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(pending.IsCompleted);
        accepted.SetResult(true);
        Assert.True(await pending);
    }

    [Fact]
    public async Task PipeValidatesRequestsEvenWhenTheyBypassNativeHost()
    {
        int calls = 0;
        await using var server = new PipeServer(_pipe, _ =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult(true);
        });
        server.Start();
        using var pipe = new NamedPipeClientStream(".", _pipe, PipeDirection.InOut,
            PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await pipe.ConnectAsync(timeout.Token);
        await pipe.WriteAsync("{\"type\":\"unknown\"}\r\n"u8.ToArray(), timeout.Token);
        using var reader = new StreamReader(pipe);
        var reply = await reader.ReadLineAsync(timeout.Token);
        using var doc = JsonDocument.Parse(Assert.IsType<string>(reply));
        Assert.False(doc.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal(0, calls);
    }

    private string WriteConfig()
    {
        string appPath = Path.Combine(_directory, "idmLite.exe");
        File.WriteAllBytes(appPath, []);
        File.WriteAllText(Path.Combine(_directory, "app.json"), JsonSerializer.Serialize(new { appPath }));
        return appPath;
    }

    private static byte[] Frames(params string[] messages)
    {
        using var stream = new MemoryStream();
        var header = new byte[4];
        foreach (var message in messages)
        {
            var bytes = Encoding.UTF8.GetBytes(message);
            BinaryPrimitives.WriteInt32LittleEndian(header, bytes.Length);
            stream.Write(header);
            stream.Write(bytes);
        }
        return stream.ToArray();
    }

    private static async Task<List<BrowserReply>> ExchangeAsync(NativeBridge bridge, byte[] frames)
    {
        using var input = new MemoryStream(frames);
        using var output = new MemoryStream();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        await bridge.RunAsync(input, output, timeout.Token);
        output.Position = 0;
        List<BrowserReply> replies = [];
        var header = new byte[4];
        while (output.Position < output.Length)
        {
            output.ReadExactly(header);
            int size = BinaryPrimitives.ReadInt32LittleEndian(header);
            Assert.InRange(size, 1, BrowserProtocol.MaxReplyBytes);
            var payload = new byte[size];
            output.ReadExactly(payload);
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;
            Assert.Equal(2, root.GetProperty("protocolVersion").GetInt32());
            replies.Add(new BrowserReply(root.GetProperty("ok").GetBoolean(), root.GetProperty("appRunning").GetBoolean(),
                root.TryGetProperty("requestId", out var id) ? id.GetString() : null,
                root.TryGetProperty("downloads", out var rows)
                    ? rows.Deserialize<BrowserDownload[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web)) : null));
        }
        return replies;
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
