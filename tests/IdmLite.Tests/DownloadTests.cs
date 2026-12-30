using System.Diagnostics;
using System.Security.Cryptography;
using IdmLite.Core;
using Xunit;
using static IdmLite.Tests.LocalServer;

namespace IdmLite.Tests;

public sealed class DownloadTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("idmLite-").FullName;
    private string State => Path.Combine(_root, "state");
    private string Downloads => Path.Combine(_root, "downloads");
    private AppSettings Settings => new() { DownloadDirectory = Downloads };
    private string[] Parts => Directory.GetFiles(_root, "*.part", new EnumerationOptions
        { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false });

    [Fact]
    public async Task HttpStillWorksWhenVideoProviderIsUnavailable()
    {
        await using var server = new LocalServer(128 * 1024);
        await using var manager = new DownloadManager(State, Settings, video: null);
        Assert.Throws<InvalidOperationException>(() => manager.AddVideo(server.Url));
        Assert.Empty(manager.GetAll());
        Assert.Empty(server.Requests);
        var id = manager.Add(new DownloadRequest(server.Url));
        await VerifyAsync(server, await WaitForAsync(manager, id, DownloadStatus.Completed));
    }

    [Fact]
    public async Task EightSimultaneousConnectionsReconstruct100MiB()
    {
        const int length = 100 * MiB;
        await using var server = new LocalServer(length) { WaitForConnections = 8 };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);

        Assert.Equal("HEAD", server.Requests.First().Method);
        Assert.Equal(8, item.SegmentCount);
        var actual = server.Gets.Select(r => r.Range).Order().ToArray();
        var expected = Enumerable.Range(0, 8)
            .Select(i => $"bytes={i * (length / 8)}-{(i + 1) * (length / 8) - 1}").Order().ToArray();
        Assert.Equal(expected, actual);
        Assert.Equal(8, server.Gets.Select(r => r.ClientPort).Distinct().Count());
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task ServerWithoutRangesReceivesOneFullGet()
    {
        await using var server = new LocalServer(5 * MiB + 7919) { SupportsRanges = false };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);

        Assert.Equal(1, item.SegmentCount);
        Assert.Null(Assert.Single(server.Gets).Range);
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task ProcessExitAtFortyPercentResumesFromDisk()
    {
        const int length = 32 * MiB;
        // Seven streams can deliver at most 7 * 44 / 8 = 38.5% of the file.
        // At the 40% checkpoint every segment therefore has data on disk.
        await using var server = new LocalServer(length) { HoldAtPercent = 44 };
        var assembly = typeof(DownloadTests).Assembly.Location;
        var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH")
            ?? Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "",
                OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
        var start = new ProcessStartInfo(host)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            ArgumentList =
            {
                "exec", "--runtimeconfig", Path.ChangeExtension(assembly, ".runtimeconfig.json"),
                "--depsfile", Path.ChangeExtension(assembly, ".deps.json"),
                Path.Combine(AppContext.BaseDirectory, "CrashWorker.dll"), State, Downloads, server.Url
            }
        };
        using var worker = Process.Start(start)!;
        var stderr = worker.StandardError.ReadToEndAsync();
        var stdout = worker.StandardOutput.ReadToEndAsync();
        try
        {
            await worker.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(45));
        }
        finally
        {
            if (!worker.HasExited)
            {
                worker.Kill();
                await worker.WaitForExitAsync();
            }
        }
        Assert.True(worker.ExitCode == 42, await stderr);
        Assert.InRange(long.Parse(await stdout), length * 40L / 100, length * 44L / 100);
        Assert.Equal(length, new FileInfo(Assert.Single(Parts)).Length);
        // The process may exit between a write and its flush. Recovery must resume
        // from the durable SQL offsets, never from the preallocated file length.
        long[] saved;
        using (var store = new StateStore(State))
        {
            var persisted = Assert.Single(store.Load());
            Assert.Equal(8, persisted.Parts.Length);
            Assert.Contains(persisted.Parts, p => p.Offset > 0);
            saved = persisted.Parts.Select(p => p.Offset).ToArray();
            Assert.All(saved, offset => Assert.InRange(offset, 0, length * 44L / 800));
        }
        int before = server.Gets.Length;
        server.Release();

        await using var manager = new DownloadManager(State, Settings);
        var interrupted = Assert.Single(manager.GetAll());
        Assert.Equal(DownloadStatus.Paused, interrupted.Status);
        Assert.Equal(saved.Sum(), interrupted.DownloadedBytes);
        manager.Resume(interrupted.Id);
        var item = await WaitForAsync(manager, interrupted.Id, DownloadStatus.Completed);

        var expected = saved.Select((offset, i) =>
            $"bytes={i * (length / 8) + offset}-{(i + 1) * (length / 8) - 1}");
        Assert.Equal(expected.Order(), server.Gets.Skip(before).Select(r => r.Range).Order());
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task EightRangesShareOneFileAndResumeAcrossAnUnevenTail()
    {
        const int length = 8 * MiB + 127;
        const int stride = length / 8;
        const int held = 7 * (stride / 2) + (length - 7 * stride) / 2;
        await using var server = new LocalServer(length) { WaitForConnections = 8, HoldAtPercent = 50 };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        await WaitForAsync(manager, id, DownloadStatus.Downloading, held);
        await manager.PauseAsync(id);
        var path = Assert.Single(Parts);
        Assert.Equal("download.part", Path.GetFileName(path));
        Assert.Single(Directory.EnumerateFiles(Path.GetDirectoryName(path)!));
        var connections = manager.GetConnections(id);
        Assert.Equal(8, connections.Count);
        await using (var file = File.OpenRead(path))
        {
            Assert.Equal(length, file.Length);
            foreach (var connection in connections)
            {
                int start = (connection.Number - 1) * stride;
                var bytes = new byte[checked((int)connection.DownloadedBytes)];
                Assert.NotEmpty(bytes);
                file.Position = start;
                await file.ReadExactlyAsync(bytes);
                Assert.True(server.Content.Span.Slice(start, bytes.Length).SequenceEqual(bytes));
            }
        }
        server.Release();
        manager.Resume(id);
        await VerifyAsync(server, await WaitForAsync(manager, id, DownloadStatus.Completed));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LegacyUpgradeKeepsEveryValidByteEvenAfterAnInterruptedMigration(bool firstPartMigrated)
    {
        const int length = 3 * MiB;
        await using var server = new LocalServer(length);
        var info = new JobInfo(Guid.NewGuid(), server.Url, Downloads, Settings.UserAgent, null, 0,
            null, DateTimeOffset.UtcNow, "file.bin")
        {
            Status = DownloadStatus.Paused, Validator = "\"stable\"", TotalBytes = length, Ranges = true
        };
        var job = new Job(info, FileLayout.Plan(length, true, 3));
        Directory.CreateDirectory(job.PartDirectory);
        job.Parts[0].Offset = MiB;
        if (firstPartMigrated)
        {
            await using var output = File.Create(job.PayloadPath);
            output.SetLength(length);
            await output.WriteAsync(server.Content[..MiB]);
        }
        else
        {
            await File.WriteAllBytesAsync(job.LegacyPartPath(job.Parts[0]), server.Content[..MiB].ToArray());
            job.Parts[1].Offset = MiB / 4; // The old append-only file is ahead of its SQL checkpoint.
        }
        await File.WriteAllBytesAsync(job.LegacyPartPath(job.Parts[1]), server.Content.Slice(MiB, MiB / 2).ToArray());
        using (var store = new StateStore(State)) store.Save(job, true);

        await using var manager = new DownloadManager(State, Settings);
        manager.Resume(info.Id);
        await VerifyAsync(server, await WaitForAsync(manager, info.Id, DownloadStatus.Completed));
        Assert.Equal(new[] { $"bytes={MiB + MiB / 2}-{2 * MiB - 1}", $"bytes={2 * MiB}-{length - 1}" },
            server.Gets.Select(request => request.Range).Order());
    }

    [Fact]
    public void CheckpointsAreBoundedByTheSurvivingFileAndCannotAdvanceIntoHoles()
    {
        var info = new JobInfo(Guid.NewGuid(), "https://example.invalid/file", Downloads, Settings.UserAgent,
            null, 0, null, DateTimeOffset.UtcNow, "file.bin") { Ranges = true, TotalBytes = 3 * MiB };
        var job = new Job(info, FileLayout.Plan(info.TotalBytes, true, 3));
        Directory.CreateDirectory(job.PartDirectory);
        using (var output = File.Create(job.PayloadPath)) output.SetLength(MiB + MiB / 2);
        job.Parts[0].Offset = MiB / 4;
        job.Parts[1].Offset = job.Parts[2].Offset = MiB;
        FileLayout.Reconcile(job);
        Assert.Equal(new long[] { MiB / 4, MiB / 2, 0 }, job.Parts.Select(p => p.Offset));
        File.Delete(job.PayloadPath);
        FileLayout.Reconcile(job);
        Assert.Equal(0, job.Received);
    }

    [Fact]
    public async Task CompletedDownloadCarriesOnlyTheInternetZoneOnWindows()
    {
        await using var server = new LocalServer(4096);
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url, Referer: server.Url + "?private=1"));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);
        await VerifyAsync(server, item);
        string stream = FileLayout.Long(item.TargetPath) + ":Zone.Identifier";
        if (OperatingSystem.IsWindows() && new DriveInfo(Path.GetPathRoot(item.TargetPath)!).DriveFormat == "NTFS")
            Assert.Equal("[ZoneTransfer]\r\nZoneId=3\r\n", await File.ReadAllTextAsync(stream));
        else if (!OperatingSystem.IsWindows())
            Assert.False(File.Exists(stream));
    }

    [Fact]
    public async Task NonRangeRetryReplacesPartialDataWhenHeadIsUnavailable()
    {
        await using var server = new LocalServer(2 * MiB + 5)
        {
            SupportsRanges = false, DisconnectFirstGets = 1, Status = r => r.Method == "HEAD" ? 405 : 200
        };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        await VerifyAsync(server, await WaitForAsync(manager, id, DownloadStatus.Completed));
        Assert.Equal(2, server.Gets.Length);
        Assert.All(server.Gets, request => Assert.Null(request.Range));
    }

    [Fact]
    public async Task DroppedConnectionResumesFromTheLastReceivedByte()
    {
        await using var server = new LocalServer(4 * MiB) { DisconnectFirstGets = 1 };
        await using var manager = new DownloadManager(State, Settings with { Connections = 1 });
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);

        var gets = server.Gets;
        Assert.Equal(2, gets.Length);
        Assert.Equal($"bytes={MiB / 4}-{4 * MiB - 1}", gets[1].Range);
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task FourthDroppedConnectionPausesAndPreservesProgress()
    {
        await using var server = new LocalServer(4 * MiB) { DisconnectFirstGets = 4 };
        await using var manager = new DownloadManager(State, Settings with { Connections = 1 });
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Paused);

        Assert.Equal(4, server.Gets.Length);
        Assert.False(string.IsNullOrWhiteSpace(item.Error));
        Assert.NotEmpty(Parts);
        Assert.False(File.Exists(item.TargetPath));
        manager.Resume(id);
        await VerifyAsync(server, await WaitForAsync(manager, id, DownloadStatus.Completed));
    }

    [Fact]
    public async Task ServerAdvertisingRangesButSending200FallsBackToOneFullGet()
    {
        await using var server = new LocalServer(4 * MiB) { IgnoreRangeHeader = true };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);

        Assert.Contains(server.Gets, r => r.Range != null);
        Assert.Single(server.Gets, r => r.Range == null);
        Assert.Equal(1, item.SegmentCount);
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task NoValidatorRestartsInsteadOfCombiningEqualLengthVersions()
    {
        await using var server = new LocalServer(2 * MiB) { HoldAtPercent = 50, OmitValidator = true };
        await using var manager = new DownloadManager(State, Settings with { Connections = 1 });
        var id = manager.Add(new DownloadRequest(server.Url));
        await WaitForAsync(manager, id, DownloadStatus.Downloading, MiB);
        await manager.PauseAsync(id);
        server.ReplaceContent();
        server.Release();
        manager.Resume(id);
        await VerifyAsync(server, await WaitForAsync(manager, id, DownloadStatus.Completed));
        Assert.Equal($"bytes=0-{2 * MiB - 1}", server.Gets[^1].Range);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    public async Task AutomaticReconnectWithoutValidatorNeverCombinesEqualLengthVersions(int connections)
    {
        const int length = 8 * MiB;
        await using var server = new LocalServer(length)
        {
            OmitValidator = true, DisconnectFirstGets = 1, ReplaceOnDisconnect = true
        };
        await using var manager = new DownloadManager(State, Settings with { Connections = connections });
        var id = manager.Add(new DownloadRequest(server.Url));
        var result = await WaitForAsync(manager, id, DownloadStatus.Completed);
        Assert.Equal(1, result.SegmentCount);
        Assert.Equal(2, server.Gets.Length);
        Assert.All(server.Gets, r => Assert.Equal($"bytes=0-{length - 1}", r.Range));
        await VerifyAsync(server, result);
    }

    [Theory]
    [InlineData(401, "HEAD", false)]
    [InlineData(403, "GET", false)]
    [InlineData(403, "HEAD", true)]
    public async Task ExpiredSessionRetainsPartialUntilRevalidated(int denied, string phase, bool changed)
    {
        const int length = 4 * MiB;
        const string marker = "testSession=rotated";
        await using var server = new LocalServer(length) { HoldAtPercent = 50 };
        var settings = Settings with { Connections = 1 };
        Guid id;
        long offset;
        await using (var manager = new DownloadManager(State, settings))
        {
            id = manager.Add(new DownloadRequest(server.Url, "testSession=initial") { BrowserCookie = true });
            await WaitForAsync(manager, id, DownloadStatus.Downloading, MiB);
            await manager.PauseAsync(id);
            offset = manager.GetAll().Single().DownloadedBytes;
            Assert.InRange(offset, MiB, length / 2);
        }
        server.Release();
        server.Status = r => r.Method == phase && r.Cookie != marker ? denied : 200;
        await using (var manager = new DownloadManager(State, settings))
        {
            manager.Resume(id);
            var item = await WaitForAsync(manager, id, DownloadStatus.Paused);
            Assert.True(item.NeedsAuthorization);
            Assert.Contains(denied.ToString(), item.Error);
            Assert.Equal(offset, item.DownloadedBytes);
            Assert.Single(Parts);
        }
        if (changed) server.ReplaceContent();
        await using (var manager = new DownloadManager(State, settings))
        {
            Assert.True(Assert.Single(manager.GetAll()).NeedsAuthorization);
            Assert.False(manager.RenewSession(id, server.Url + "?different", marker));
            Assert.Throws<ArgumentException>(() => manager.RenewSession(id, server.Url, "x=bad\nvalue"));
            Assert.True(manager.RenewSession(id, server.Url, marker));
            Assert.False(manager.RenewSession(id, server.Url, marker));
            var item = await WaitForAsync(manager, id, DownloadStatus.Completed);
            Assert.False(item.NeedsAuthorization);
            Assert.Equal(marker, server.Gets[^1].Cookie);
            Assert.Equal($"bytes={(changed ? 0 : offset)}-{length - 1}", server.Gets[^1].Range);
            await VerifyAsync(server, item);
        }
        using (var saved = new StateStore(State))
            Assert.Null(Assert.Single(saved.Load()).Info.ProtectedCookie);
        Assert.DoesNotContain(marker, System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(State, "state.db"))));
    }

    [Fact]
    public async Task SaveAsKeepsExactFolderAndSanitizedNameThroughResumeAndDeletion()
    {
        string folder = Directory.CreateDirectory(Path.Combine(_root, "Yeni klasör")).FullName;
        string original = Path.Combine(folder, "özel_ad.txt");
        await File.WriteAllTextAsync(original, "keep");
        await using var server = new LocalServer(2 * MiB)
        {
            Disposition = "attachment; filename=head.bin",
            GetDisposition = "attachment; filename=get.bin",
            HoldAtPercent = 50
        };
        Guid id;
        await using (var manager = new DownloadManager(State, Settings))
        {
            Assert.Throws<ArgumentException>(() => manager.Add(new DownloadRequest(server.Url) { SaveDirectory = "relative" }));
            id = manager.Add(new DownloadRequest(server.Url) { SaveDirectory = folder, SaveName = "özel?ad.txt" });
            await WaitForAsync(manager, id, DownloadStatus.Downloading, MiB / 4);
            await manager.PauseAsync(id);
        }
        server.Release();
        await using var resumed = new DownloadManager(State, Settings);
        resumed.Resume(id);
        var item = await WaitForAsync(resumed, id, DownloadStatus.Completed);
        Assert.Equal(Category.Document, item.Category);
        Assert.Equal(Path.Combine(folder, "özel_ad (1).txt"), item.TargetPath);
        await VerifyAsync(server, item);
        await resumed.RemoveFromHistoryAsync([id], deleteFiles: true);
        Assert.False(File.Exists(item.TargetPath));
        Assert.Equal("keep", await File.ReadAllTextAsync(original));
    }

    [Fact]
    public async Task SaveNameAloneKeepsAutomaticCategoryAndCannotEscapeIt()
    {
        await using var server = new LocalServer(4096);
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url) { SaveName = "../folder\\file.pdf" });
        var result = await WaitForAsync(manager, id, DownloadStatus.Completed);
        Assert.Equal(Path.Combine(Downloads, "Belge", ".._folder_file.pdf"), result.TargetPath);
        await VerifyAsync(server, result);
    }

    [Fact]
    public async Task ChangedETagDiscardsOldOffsetsEvenWhenLengthIsIdentical()
    {
        await using var server = new LocalServer(4 * MiB) { HoldAtPercent = 50 };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        await WaitForAsync(manager, id, DownloadStatus.Downloading, MiB);
        await manager.PauseAsync(id);
        Assert.NotEmpty(Parts);
        int before = server.Gets.Length;
        server.ReplaceContent();
        server.Release();
        manager.Resume(id);
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);

        Assert.Contains(server.Gets.Skip(before), r =>
            r.Range == null || r.Range.StartsWith("bytes=0-", StringComparison.Ordinal));
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task ScheduledStartSurvivesRestartAndNeverDownloadsEarly()
    {
        await using var server = new LocalServer(MiB / 2);
        Guid id;
        long started;
        DateTimeOffset due;
        await using (var manager = new DownloadManager(State, Settings))
        {
            started = Stopwatch.GetTimestamp();
            due = DateTimeOffset.UtcNow.AddSeconds(2);
            id = manager.Add(new DownloadRequest(server.Url, StartAt: due));
            var scheduled = await WaitForAsync(manager, id, DownloadStatus.Scheduled);
            Assert.Equal(due, scheduled.StartAt);
            Assert.Empty(server.Gets);
        }
        await using var resumed = new DownloadManager(State, Settings);
        var item = await WaitForAsync(resumed, id, DownloadStatus.Completed);

        var get = Assert.Single(server.Gets);
        Assert.True(Stopwatch.GetElapsedTime(started, get.Timestamp) >= TimeSpan.FromMilliseconds(1975));
        await VerifyAsync(server, item);
    }

    [Theory]
    [InlineData(429)]
    [InlineData(503)]
    [InlineData(408)]
    public async Task TransientHttpStatusBacksOffBeforeRetrying(int status)
    {
        int attempts = 0;
        await using var server = new LocalServer(MiB / 2)
        {
            Status = r => r.Method == "GET" && Interlocked.Increment(ref attempts) == 1 ? status : 200
        };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);

        var gets = server.Gets;
        Assert.Equal(2, gets.Length);
        Assert.True(Stopwatch.GetElapsedTime(gets[0].Timestamp, gets[1].Timestamp) >=
                    TimeSpan.FromMilliseconds(950));
        await VerifyAsync(server, item);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(404)]
    public async Task PermanentHeadFailureStopsAfterAllowedAttemptsAndCreatesNoFiles(int status)
    {
        await using var server = new LocalServer(MiB) { Status = _ => status };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Failed);

        Assert.All(server.Requests, request => Assert.Equal("HEAD", request.Method));
        if (status == 404) Assert.Single(server.Requests);
        else
        {
            var origin = new Uri(server.Url).GetLeftPart(UriPartial.Authority) + "/";
            Assert.Equal(new string?[] { origin, origin, null }, server.Requests.Select(r => r.Referer));
            Assert.All(server.Requests, AssertBrowserHeaders);
        }
        Assert.Contains(status.ToString(), item.Error);
        Assert.Empty(Parts);
        Assert.False(File.Exists(item.TargetPath));
    }

    [Fact]
    public async Task RefererProtectedEndpointRejectsBareRequestAndUsesDispositionForDownload()
    {
        await using var server = new LocalServer(MiB / 2)
        {
            SupportsRanges = false,
            Disposition = "attachment; filename=\"archive.zip\""
        };
        var url = new Uri(new Uri(server.Url), "download.php?id=42");
        var source = new Uri(url, "/packages/app?version=2").AbsoluteUri;
        server.Status = request => request.Referer == source ? 200 : 403;
        using var bareClient = new HttpClient();
        using var denied = await bareClient.GetAsync(url);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, denied.StatusCode);

        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(url.AbsoluteUri, Referer: source));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);

        Assert.Collection(server.Requests,
            r => Assert.Null(r.Referer),
            r => { Assert.Equal("HEAD", r.Method); Assert.Equal(source, r.Referer); },
            r => { Assert.Equal("GET", r.Method); Assert.Equal(source, r.Referer); });
        Assert.Equal("archive.zip", item.FileName);
        Assert.Equal("archive.zip", Path.GetFileName(item.TargetPath));
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task HeadAndEverySegmentUseOriginBrowserHeadersAndServerCookies()
    {
        await using var server = new LocalServer(3 * MiB)
        {
            SetCookie = r => r.Method == "HEAD" ? "ticket=abc; Path=/; HttpOnly" : null,
            Status = r => r.Method == "HEAD" || r.Cookie == "ticket=abc" ? 200 : 403
        };
        var origin = new Uri(server.Url).GetLeftPart(UriPartial.Authority) + "/";
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);

        Assert.Single(server.Requests, r => r.Method == "HEAD");
        Assert.Equal(3, server.Gets.Length);
        Assert.All(server.Gets, r =>
        {
            Assert.NotNull(r.Range);
            Assert.Equal("ticket=abc", r.Cookie);
        });
        Assert.All(server.Requests, r =>
        {
            Assert.Equal(origin, r.Referer);
            AssertBrowserHeaders(r);
        });
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task ForbiddenHeadCanSetCookieForFirstRetryAndLaterRequests()
    {
        await using var server = new LocalServer(MiB / 2)
        {
            Status = r => r.Cookie == "ticket=retry" ? 200 : 403,
            SetCookie = r => r.Cookie == null ? "ticket=retry; Path=/" : null
        };
        var source = new Uri(new Uri(server.Url), "/landing").AbsoluteUri;
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url, Referer: source));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);

        Assert.Collection(server.Requests,
            r => { Assert.Equal("HEAD", r.Method); Assert.Null(r.Cookie); },
            r => { Assert.Equal("HEAD", r.Method); Assert.Equal("ticket=retry", r.Cookie); },
            r => { Assert.Equal("GET", r.Method); Assert.Equal("ticket=retry", r.Cookie); });
        Assert.All(server.Requests, r => Assert.Equal(source, r.Referer));
        await VerifyAsync(server, item);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task FinalRetryDropsOnlyRefererAndPreservesTheRequestedRange(int status)
    {
        await using var server = new LocalServer(2 * MiB)
        {
            Status = r => r.Method == "GET" && r.Referer != null ? status : 200
        };
        var source = new Uri(new Uri(server.Url), "/landing").AbsoluteUri;
        await using var manager = new DownloadManager(State, Settings with { Connections = 1 });
        var id = manager.Add(new DownloadRequest(server.Url, Referer: source));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);

        Assert.Equal(new string?[] { source, source, null }, server.Gets.Select(r => r.Referer));
        Assert.All(server.Gets, r =>
        {
            Assert.Equal($"bytes=0-{2 * MiB - 1}", r.Range);
            AssertBrowserHeaders(r);
        });
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task SourcePagePersistsAcrossPauseAndRestart()
    {
        await using var server = new LocalServer(2 * MiB) { HoldAtPercent = 50 };
        var source = new Uri(new Uri(server.Url), "/programs/special").AbsoluteUri;
        server.Status = r => r.Referer == source ? 200 : 403;
        Guid id;
        await using (var manager = new DownloadManager(State, Settings))
        {
            id = manager.Add(new DownloadRequest(server.Url, Referer: source));
            await WaitForAsync(manager, id, DownloadStatus.Downloading, MiB / 2);
            await manager.PauseAsync(id);
        }
        server.Release();
        await using var next = new DownloadManager(State, Settings);
        next.Resume(id);
        await VerifyAsync(server, await WaitForAsync(next, id, DownloadStatus.Completed));
        Assert.All(server.Requests, r => Assert.Equal(source, r.Referer));
    }

    [Fact]
    public async Task GetOnlyUnicodeDispositionOverridesScriptUrlAndPlainFilename()
    {
        await using var server = new LocalServer(2 * MiB)
        {
            GetDisposition = "attachment; filename=\"manual.pdf\"; filename*=UTF-8''k%C4%B1lavuz.pdf"
        };
        var url = new Uri(new Uri(server.Url), "indir.aspx?id=7");
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(url.AbsoluteUri));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);

        Assert.Equal("kılavuz.pdf", item.FileName);
        Assert.Equal(Category.Document, item.Category);
        Assert.Equal(item.FileName, Path.GetFileName(item.TargetPath));
        await VerifyAsync(server, item);
    }

    [Theory]
    [InlineData("gzip")]
    [InlineData("deflate")]
    [InlineData("br")]
    public async Task EncodedResponsesAreDecodedBeforeMeasuringAndHashing(string encoding)
    {
        await using var server = new LocalServer(MiB / 2)
        {
            SupportsRanges = false, ContentEncoding = encoding
        };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);
        Assert.Null(Assert.Single(server.Gets).Range);
        Assert.All(server.Requests, AssertBrowserHeaders);
        await VerifyAsync(server, item);
    }

    private static void AssertBrowserHeaders(Request request)
    {
        Assert.Contains("Chrome/", request.UserAgent);
        Assert.Contains("*/*", request.Accept);
        Assert.Equal("tr-TR,tr;q=0.9,en;q=0.8", request.AcceptLanguage?.Replace(" ", ""));
        Assert.Equal("gzip,deflate,br", request.AcceptEncoding?.Replace(" ", ""));
    }

    [Fact]
    public async Task EncodedRangeCannotBeAppendedToPlainParts()
    {
        await using var server = new LocalServer(2 * MiB)
        {
            ContentEncoding = "gzip", EncodeOnlyGet = true
        };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);
        Assert.Contains(server.Gets, r => r.Range != null);
        Assert.Single(server.Gets, r => r.Range == null);
        Assert.Equal(1, item.SegmentCount);
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task NewSessionCookieReplacesManualValueAndKeepsUnrelatedCookies()
    {
        await using var server = new LocalServer(4100)
        {
            SetCookie = r => r.Method == "HEAD" ? "ticket=new; Path=/" : null
        };
        await using var manager = new DownloadManager(State, Settings with { UserAgent = "idmLite/1.0" });
        var id = manager.Add(new DownloadRequest(server.Url, Cookie: "ticket=old; region=tr"));
        await VerifyAsync(server, await WaitForAsync(manager, id, DownloadStatus.Completed));
        Assert.All(server.Requests, AssertBrowserHeaders);
        var get = Assert.Single(server.Gets);
        Assert.Contains("region=tr", get.Cookie);
        Assert.Contains("ticket=new", get.Cookie);
        Assert.DoesNotContain("ticket=old", get.Cookie);
    }

    [Fact]
    public async Task RedirectKeepsSourceOriginButDoesNotExposeItsQueryOrFragment()
    {
        await using var cdn = new LocalServer(4100);
        await using var site = new LocalServer(4100) { RedirectUrl = cdn.Url };
        var download = new Uri(new Uri(site.Url), "/redirect");
        var source = new Uri(download, "/items/code?version=2");
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(download.AbsoluteUri, Referer: source.AbsoluteUri + "#private"));
        await VerifyAsync(cdn, await WaitForAsync(manager, id, DownloadStatus.Completed));
        Assert.All(site.Requests, r => Assert.Equal(source.AbsoluteUri, r.Referer));
        Assert.All(cdn.Requests, r => Assert.Equal(new Uri(source, "/").AbsoluteUri, r.Referer));
    }

    [Fact]
    public async Task TemporaryOutageDoesNotResetTheRefererRetryBudget()
    {
        int requests = 0;
        await using var server = new LocalServer(2 * MiB)
        {
            Status = r => r.Method == "HEAD" ? 200 : Interlocked.Increment(ref requests) switch
            {
                1 => 403,
                2 => 503,
                _ => r.Referer == null ? 200 : 401
            }
        };
        await using var manager = new DownloadManager(State, Settings with { Connections = 1 });
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);
        var origin = new Uri(new Uri(server.Url), "/").AbsoluteUri;
        Assert.Equal(new string?[] { origin, origin, origin, null }, server.Gets.Select(r => r.Referer));
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task RedirectSetCookieIsAvailableToBothHeadAndRangeAtDestination()
    {
        await using var server = new LocalServer(2 * MiB)
        {
            SetCookie = r => r.Path == "/redirect" ? "ticket=ok; Path=/file.bin; HttpOnly" : null,
            Status = r => r.Cookie == "ticket=ok" ? 200 : 403
        };
        var url = new Uri(new Uri(server.Url), "/redirect");
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(url.AbsoluteUri));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);
        Assert.Equal(server.Url, Assert.Single(item.Redirects));
        var finalRequests = server.Requests.Where(r => r.Path == "/file.bin").ToArray();
        Assert.Equal(3, finalRequests.Length);
        Assert.All(finalRequests, r => Assert.Equal("ticket=ok", r.Cookie));
        Assert.All(server.Requests.Where(r => r.Path == "/redirect"), r => Assert.Null(r.Cookie));
        await VerifyAsync(server, item);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task RepeatedRangeDenialStopsAfterTwoRetriesAndCleansUp(int status)
    {
        await using var server = new LocalServer(2 * MiB)
        {
            Status = r => r.Method == "HEAD" ? 200 : status
        };
        await using var manager = new DownloadManager(State, Settings with { Connections = 1 });
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Paused);
        string origin = new Uri(new Uri(server.Url), "/").AbsoluteUri;
        Assert.Equal(new string?[] { origin, origin, null }, server.Gets.Select(r => r.Referer));
        Assert.All(server.Gets, r => Assert.Equal($"bytes=0-{2 * MiB - 1}", r.Range));
        Assert.Contains(status.ToString(), item.Error);
        Assert.False(File.Exists(item.TargetPath));
        Assert.Empty(Parts);
    }

    [Fact]
    public async Task PermanentSegment404PausesJobAndClearsExistingParts()
    {
        int deleted = 0;
        await using var server = new LocalServer(4 * MiB)
        {
            HoldAtPercent = 50,
            Status = r => r.Method == "GET" && Volatile.Read(ref deleted) != 0 ? 404 : 200
        };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        await WaitForAsync(manager, id, DownloadStatus.Downloading, MiB);
        await manager.PauseAsync(id);
        Assert.NotEmpty(Parts);
        Volatile.Write(ref deleted, 1);
        server.Release();
        manager.Resume(id);
        var item = await WaitForAsync(manager, id, DownloadStatus.Paused);

        Assert.Contains("404", item.Error);
        Assert.Empty(Parts);
        Assert.False(File.Exists(item.TargetPath));
    }

    [Fact]
    public async Task CancellingInFlightDeletesAllPartsAndLeavesNoTarget()
    {
        await using var server = new LocalServer(8 * MiB) { HoldAtPercent = 50 };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        await WaitForAsync(manager, id, DownloadStatus.Downloading, MiB);
        Assert.NotEmpty(Parts);
        await manager.CancelAsync(id);
        var item = await WaitForAsync(manager, id, DownloadStatus.Cancelled);

        Assert.Empty(Parts);
        Assert.False(File.Exists(item.TargetPath));
    }

    [Fact]
    public async Task RedirectPreservesHeadersAndUsesSanitizedDispositionName()
    {
        await using var server = new LocalServer(2 * MiB + 133)
        {
            Disposition = "attachment; filename=\"sample<1>.pdf\""
        };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(new Uri(new Uri(server.Url), "redirect").AbsoluteUri,
            Cookie: "session=sample", UserAgent: "LocalTest/1.0"));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);

        Assert.NotEmpty(item.Redirects);
        Assert.All(server.Requests, r =>
        {
            Assert.Contains("session=sample", r.Cookie);
            Assert.Equal("LocalTest/1.0", r.UserAgent);
        });
        Assert.Equal(Category.Document, item.Category);
        Assert.EndsWith(".pdf", item.FileName);
        Assert.DoesNotContain("<", item.FileName);
        Assert.DoesNotContain(">", item.FileName);
        Assert.Equal(2, item.SegmentCount);
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task LongUnicodeTargetPathSupportsPartFilesAndFinalMove()
    {
        await using var server = new LocalServer(2 * MiB + 1);
        string path = Path.Combine(Downloads, new string('ğ', 120), new string('ş', 120), "Müzik");
        Assert.True(path.Length > 260);
        await using var manager = new DownloadManager(State, Settings with { DownloadDirectory = path });
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);
        Assert.Contains(path, item.TargetPath);
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task QueueRespectsSingleDownloadSlotAndPreservesBothFiles()
    {
        await using var first = new LocalServer(4 * MiB) { HoldAtPercent = 50 };
        await using var second = new LocalServer(3 * MiB);
        await using var manager = new DownloadManager(State, Settings with { ConcurrentDownloads = 1 });
        var a = manager.Add(new DownloadRequest(first.Url));
        await WaitForAsync(manager, a, DownloadStatus.Downloading, MiB);
        var b = manager.Add(new DownloadRequest(second.Url));
        await Task.Delay(500);
        Assert.Empty(second.Gets);
        first.Release();
        var item1 = await WaitForAsync(manager, a, DownloadStatus.Completed);
        var item2 = await WaitForAsync(manager, b, DownloadStatus.Completed);

        Assert.NotEqual(item1.TargetPath, item2.TargetPath);
        await VerifyAsync(first, item1);
        await VerifyAsync(second, item2);
    }

    [Fact]
    public async Task BrowserCookieIsBoundToCapturedPathAndNotStoredForRestart()
    {
        await using var server = new LocalServer(4100);
        var url = new Uri(new Uri(server.Url), "/redirect").AbsoluteUri;
        var request = new DownloadRequest(url, "oturum=ABC123") { BrowserCookie = true };
        await using var manager = new DownloadManager(State, Settings);
        var result = await WaitForAsync(manager, manager.Add(request), DownloadStatus.Completed);
        await VerifyAsync(server, result);
        Assert.Contains(server.Requests, r => r.Path == "/redirect" && r.Cookie == "oturum=ABC123");
        Assert.Contains(server.Requests, r => r.Path == "/file.bin");
        Assert.All(server.Requests.Where(r => r.Path != "/redirect"), r => Assert.Null(r.Cookie));
        manager.Add(request with { StartAt = DateTimeOffset.Now.AddHours(1) });
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection(
            new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            { DataSource = Path.Combine(State, "state.db"), Pooling = false }.ToString());
        await connection.OpenAsync();
        using var query = connection.CreateCommand();
        query.CommandText = "SELECT metadata FROM downloads ORDER BY rowid DESC LIMIT 1";
        var metadata = Assert.IsType<string>(await query.ExecuteScalarAsync());
        Assert.DoesNotContain("ABC123", metadata);
        using var parsed = System.Text.Json.JsonDocument.Parse(metadata);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, parsed.RootElement.GetProperty("ProtectedCookie").ValueKind);
    }

    [Fact]
    public async Task CookieDoesNotCrossOriginOnRedirect()
    {
        await using var other = new LocalServer(MiB / 2);
        await using var origin = new LocalServer(MiB / 2) { RedirectUrl = other.Url };
        await using var manager = new DownloadManager(State, Settings);
        var url = new Uri(new Uri(origin.Url), "redirect").AbsoluteUri;
        var id = manager.Add(new DownloadRequest(url, Cookie: "private=example"));
        await VerifyAsync(other, await WaitForAsync(manager, id, DownloadStatus.Completed));
        Assert.All(origin.Requests, r => Assert.Equal("private=example", r.Cookie));
        Assert.All(other.Requests, r => Assert.Null(r.Cookie));
    }

    [Fact]
    public async Task InvalidContentRangeNeverGetsMerged()
    {
        await using var server = new LocalServer(3 * MiB) { InvalidBounds = true };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Paused);
        Assert.Contains("Content-Range", item.Error);
        Assert.False(File.Exists(item.TargetPath));
    }

    [Fact]
    public async Task HeadNotAllowedFallsBackToUnknownLengthChunkedGet()
    {
        await using var server = new LocalServer(MiB + 37)
        {
            ChunkedGet = true,
            Status = r => r.Method == "HEAD" ? 405 : 200
        };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Completed);
        Assert.Null(Assert.Single(server.Gets).Range);
        await VerifyAsync(server, item);
    }

    [Fact]
    public async Task LongerChunkedBodyCannotBePublishedAsATruncatedFile()
    {
        await using var server = new LocalServer(MiB + 1)
        {
            SupportsRanges = false, HeadLength = MiB, ChunkedGet = true
        };
        await using var manager = new DownloadManager(State, Settings);
        var id = manager.Add(new DownloadRequest(server.Url));
        var item = await WaitForAsync(manager, id, DownloadStatus.Paused);
        Assert.NotNull(item.Error);
        Assert.False(File.Exists(item.TargetPath));
    }

    [Fact]
    public async Task ShutdownWhileProbingKeepsTheScheduledStart()
    {
        await using var server = new LocalServer(MiB) { HoldHead = true };
        var due = DateTimeOffset.UtcNow.AddHours(1);
        await using (var manager = new DownloadManager(State, Settings))
        {
            var id = manager.Add(new DownloadRequest(server.Url, StartAt: due));
            await WaitForAsync(manager, id, DownloadStatus.Probing);
        }
        server.Release();
        await using var next = new DownloadManager(State, Settings);
        var item = Assert.Single(next.GetAll());
        Assert.Equal(due, item.StartAt);
        Assert.Equal(DownloadStatus.Scheduled, item.Status);
        Assert.Empty(server.Gets);
    }

    [Theory]
    [InlineData("/set-httponly", "oturum=ABC123")]
    [InlineData("/echo-cookie", "")]
    public async Task DesktopSessionDownloadsOnlyTheSyntheticMarkerOrAnEmptyFile(string path, string expected)
    {
        await using var server = new LocalServer(0);
        await using var manager = new DownloadManager(State, Settings);
        var url = new Uri(new Uri(server.Url), path).AbsoluteUri;
        var id = manager.Add(new DownloadRequest(url));
        var result = await WaitForAsync(manager, id, DownloadStatus.Completed);
        Assert.Null(server.Requests.First().Cookie);
        var echo = server.Requests.Where(r => r.Path == "/echo-cookie").ToArray();
        Assert.Equal(new[] { "HEAD", "GET" }, echo.Select(r => r.Method));
        Assert.All(echo, r => Assert.Equal(expected, r.Cookie ?? ""));
        Assert.Equal("fixture.txt", result.FileName);
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(result.TargetPath));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), result.Sha256);
        Assert.Empty(Parts);
    }

    [Fact]
    public async Task ZeroByteFileIsPublishedAndHistoryPersists()
    {
        await using var server = new LocalServer(0);
        await using (var manager = new DownloadManager(State, Settings))
        {
            var id = manager.Add(new DownloadRequest(server.Url));
            await VerifyAsync(server, await WaitForAsync(manager, id, DownloadStatus.Completed));
        }
        await using var resumed = new DownloadManager(State, Settings);
        var saved = Assert.Single(resumed.GetAll());
        Assert.Equal(DownloadStatus.Completed, saved.Status);
        await VerifyAsync(server, saved);
        Assert.Single(server.Gets);
    }

    private async Task VerifyAsync(LocalServer server, DownloadSnapshot item)
    {
        string expected = Convert.ToHexString(SHA256.HashData(server.Content.Span));
        Assert.Equal((long)server.Content.Length, item.TotalBytes);
        Assert.Equal(server.Content.Length, item.DownloadedBytes);
        Assert.Equal(expected, item.Sha256);
        await using var file = File.OpenRead(item.TargetPath);
        Assert.Equal(expected, Convert.ToHexString(await SHA256.HashDataAsync(file)));
        Assert.Empty(Parts);
    }

    internal static async Task<DownloadSnapshot> WaitForAsync(DownloadManager manager, Guid id,
        DownloadStatus expected, long minBytes = 0)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            var item = manager.GetAll().Single(x => x.Id == id);
            if (item.Status == expected && item.DownloadedBytes >= minBytes) return item;
            if (watch.Elapsed > TimeSpan.FromSeconds(45) ||
                item.Status is DownloadStatus.Failed or DownloadStatus.Cancelled or DownloadStatus.Completed
                    or DownloadStatus.Paused)
                throw new InvalidOperationException($"Expected {expected} with >= {minBytes} bytes. Saw {item}");
            await Task.Delay(20);
        }
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
