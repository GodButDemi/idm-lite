using System.Diagnostics;
using IdmLite.Core;
using Microsoft.Data.Sqlite;
using Xunit;
using static IdmLite.Tests.LocalServer;

namespace IdmLite.Tests;

public sealed class RecordManagementTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("idmLite-history-");
    private string Downloads => Path.Combine(_root.FullName, "downloads");
    private string State => Path.Combine(_root.FullName, "state");
    private string Parts(Guid id) => Path.Combine(Downloads, ".idmLite", id.ToString("N"));
    private DownloadManager Open() => new(State, new AppSettings { DownloadDirectory = Downloads });

    [Fact]
    public async Task RemovingCancelledHistoryDeletesDatabaseRowsAndPartsButKeepsExistingFile()
    {
        await using var server = new LocalServer(2 * MiB) { HoldAtPercent = 50 };
        Guid id;
        string file;
        await using (var manager = Open())
        {
            id = manager.Add(new DownloadRequest(server.Url));
            var downloading = await WaitAsync(manager, id, DownloadStatus.Downloading);
            Assert.Equal((1, 2), Counts(id));
            await manager.CancelAsync(id);
            var cancelled = Assert.Single(manager.GetAll());
            Assert.Equal(DownloadStatus.Cancelled, cancelled.Status);
            Assert.True(cancelled.IsInHistory);

            // A different program may have reused the cancelled download's target.
            file = downloading.TargetPath;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllTextAsync(file, "keep this file");
            Directory.CreateDirectory(Parts(id));
            var leftover = Path.Combine(Parts(id), "00.part");
            await File.WriteAllTextAsync(leftover, "interrupted cleanup");

            await manager.RemoveFromHistoryAsync([id]);
            Assert.Empty(manager.GetAll());
            Assert.Equal((0, 0), Counts(id));
            Assert.False(File.Exists(leftover));
        }

        await using var reopened = Open();
        Assert.Empty(reopened.GetAll());
        Assert.Equal((0, 0), Counts(id));
        Assert.Equal("keep this file", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task BulkHistoryRemovalDeletesOnlySelectedRowsAndTheirSegments()
    {
        await using var server = new LocalServer(MiB / 4);
        Guid keep;
        await using (var manager = Open())
        {
            var a = manager.Add(new DownloadRequest(server.Url));
            keep = manager.Add(new DownloadRequest(server.Url));
            var b = manager.Add(new DownloadRequest(server.Url));
            var completed = await Task.WhenAll(new[] { a, keep, b }
                .Select(id => WaitAsync(manager, id, DownloadStatus.Completed)));
            Assert.All(completed, item => Assert.True(item.IsInHistory));

            await manager.RemoveFromHistoryAsync([a, b]);
            Assert.Equal(keep, Assert.Single(manager.GetAll()).Id);
            Assert.Equal((0, 0), Counts(a));
            Assert.Equal((0, 0), Counts(b));
            Assert.Equal((1, 1), Counts(keep));
            Assert.All(completed, item => Assert.True(File.Exists(item.TargetPath)));
        }
        await using var reopened = Open();
        Assert.Equal(keep, Assert.Single(reopened.GetAll()).Id);
    }

    [Fact]
    public async Task ExplicitFileDeletionOnlyRemovesTheSelectedCompletedTarget()
    {
        await using var server = new LocalServer(MiB / 4);
        await using var manager = Open();
        var remove = manager.Add(new DownloadRequest(server.Url));
        var keep = manager.Add(new DownloadRequest(server.Url));
        var first = await WaitAsync(manager, remove, DownloadStatus.Completed);
        var other = await WaitAsync(manager, keep, DownloadStatus.Completed);
        Assert.True(File.Exists(first.TargetPath));

        await manager.RemoveFromHistoryAsync([remove], deleteFiles: true);
        Assert.False(File.Exists(first.TargetPath));
        Assert.True(File.Exists(other.TargetPath));
        Assert.Equal(keep, Assert.Single(manager.GetAll()).Id);
        Assert.Equal((0, 0), Counts(remove));
    }

    [Fact]
    public async Task BulkFileDeletionIsLimitedToThePathsShownInTheConfirmation()
    {
        await using var server = new LocalServer(MiB / 4);
        await using var manager = Open();
        var a = manager.Add(new DownloadRequest(server.Url));
        var b = manager.Add(new DownloadRequest(server.Url));
        var first = await WaitAsync(manager, a, DownloadStatus.Completed);
        var second = await WaitAsync(manager, b, DownloadStatus.Completed);
        File.Delete(second.TargetPath);
        string[] confirmed = [first.TargetPath];
        await File.WriteAllTextAsync(second.TargetPath, "created after preview");

        await manager.RemoveFromHistoryAsync([a, b], confirmed);
        Assert.Empty(manager.GetAll());
        Assert.False(File.Exists(first.TargetPath));
        Assert.Equal("created after preview", await File.ReadAllTextAsync(second.TargetPath));
    }

    [Fact]
    public async Task RemovingCancelledRecordCannotDeleteAnotherDownloadsReusedPath()
    {
        await using var server = new LocalServer(2 * MiB) { HoldAtPercent = 50 };
        await using var manager = Open();
        var cancelled = manager.Add(new DownloadRequest(server.Url));
        var first = await WaitAsync(manager, cancelled, DownloadStatus.Downloading);
        await manager.CancelAsync(cancelled);
        server.Release();

        var keep = manager.Add(new DownloadRequest(server.Url));
        var other = await WaitAsync(manager, keep, DownloadStatus.Completed);
        Assert.Equal(first.TargetPath, other.TargetPath);
        await manager.RemoveFromHistoryAsync([cancelled, cancelled, Guid.NewGuid()], deleteFiles: true);
        Assert.Equal(keep, Assert.Single(manager.GetAll()).Id);
        Assert.True(File.Exists(other.TargetPath));
        Assert.Equal((0, 0), Counts(cancelled));
    }

    [Fact]
    public async Task BulkListRemovalStopsSelectedTransfersAndKeepsUnselectedParts()
    {
        await using var server = new LocalServer(2 * MiB) { HoldAtPercent = 50 };
        Guid a, b, keep;
        await using (var manager = Open())
        {
            a = manager.Add(new DownloadRequest(server.Url));
            b = manager.Add(new DownloadRequest(server.Url));
            keep = manager.Add(new DownloadRequest(server.Url));
            foreach (var id in new[] { a, b, keep })
            {
                await WaitAsync(manager, id, DownloadStatus.Downloading);
                Assert.NotEmpty(Directory.GetFiles(Parts(id), "*.part"));
            }

            await manager.RemoveFromListAsync([a, b]);
            Assert.Equal(keep, Assert.Single(manager.GetAll(), item => !item.HiddenFromList).Id);
            foreach (var id in new[] { a, b })
            {
                var removed = manager.GetAll().Single(item => item.Id == id);
                Assert.Equal(DownloadStatus.Cancelled, removed.Status);
                Assert.True(removed.IsInHistory);
                Assert.False(Directory.Exists(Parts(id)) && Directory.EnumerateFiles(Parts(id), "*.part").Any());
                Assert.False(File.Exists(removed.TargetPath));
            }
            Assert.NotEmpty(Directory.GetFiles(Parts(keep), "*.part"));
            server.Release();
            await WaitAsync(manager, keep, DownloadStatus.Completed);
        }

        await using var reopened = Open();
        Assert.Equal(keep, Assert.Single(reopened.GetAll(), item => !item.HiddenFromList).Id);
        Assert.True(reopened.GetAll().Single(item => item.Id == a).IsInHistory);
        Assert.True(reopened.GetAll().Single(item => item.Id == b).IsInHistory);
    }

    [Fact]
    public async Task ClearHistoryKeepsActiveTransferAndAlreadyDownloadedFile()
    {
        await using var normal = new LocalServer(MiB / 4);
        await using var held = new LocalServer(2 * MiB) { HoldAtPercent = 50 };
        await using var missing = new LocalServer(0) { Status = _ => 404 };
        await using var manager = Open();
        var active = manager.Add(new DownloadRequest(held.Url));
        var done = manager.Add(new DownloadRequest(normal.Url));
        var failed = manager.Add(new DownloadRequest(missing.Url));
        var cancelled = manager.Add(new DownloadRequest(normal.Url, StartAt: DateTimeOffset.UtcNow.AddHours(1)));
        await manager.CancelAsync(cancelled);
        await WaitAsync(manager, active, DownloadStatus.Downloading);
        var completed = await WaitAsync(manager, done, DownloadStatus.Completed);
        await WaitAsync(manager, failed, DownloadStatus.Failed);
        await manager.RemoveFromListAsync([done]);

        await manager.ClearHistoryAsync();
        Assert.Equal(active, Assert.Single(manager.GetAll()).Id);
        Assert.True(File.Exists(completed.TargetPath));
        Assert.Equal((0, 0), Counts(done));
        Assert.Equal((0, 0), Counts(failed));
        Assert.Equal((0, 0), Counts(cancelled));
        Assert.Equal((1, 2), Counts(active));
        Assert.NotEmpty(Directory.GetFiles(Parts(active), "*.part"));
        held.Release();
        await WaitAsync(manager, active, DownloadStatus.Completed);
    }

    [Fact]
    public async Task SuccessfulRetryRemainsInDownloadsButNotHistoryAfterRestart()
    {
        await using var server = new LocalServer(MiB / 4) { Status = _ => 404 };
        Guid id;
        await using (var manager = Open())
        {
            id = manager.Add(new DownloadRequest(server.Url));
            var failed = await WaitAsync(manager, id, DownloadStatus.Failed);
            Assert.True(failed.IsInHistory);
            await manager.RemoveFromListAsync([id]);
            Assert.True(Assert.Single(manager.GetAll()).HiddenFromList);
            server.Status = _ => 200;
            manager.Resume(id);
            var completed = await WaitAsync(manager, id, DownloadStatus.Completed);
            Assert.False(completed.HiddenFromList);
            Assert.False(completed.IsInHistory);
            Assert.Null(completed.Error);
        }

        await using var reopened = Open();
        await reopened.ClearHistoryAsync();
        var saved = Assert.Single(reopened.GetAll());
        Assert.Equal(id, saved.Id);
        Assert.Equal(DownloadStatus.Completed, saved.Status);
        Assert.False(saved.HiddenFromList);
        Assert.False(saved.IsInHistory);
        Assert.True(File.Exists(saved.TargetPath));
        await reopened.RemoveFromListAsync([id]);
        var archived = Assert.Single(reopened.GetAll());
        Assert.True(archived.HiddenFromList);
        Assert.True(archived.IsInHistory);
        Assert.True(File.Exists(saved.TargetPath));
    }

    private (int Downloads, int Segments) Counts(Guid id)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(State, "state.db"), Mode = SqliteOpenMode.ReadOnly, Pooling = false
        }.ToString());
        db.Open();
        using var query = db.CreateCommand();
        query.CommandText = """
            SELECT (SELECT COUNT(*) FROM downloads WHERE id=$id),
                   (SELECT COUNT(*) FROM segments WHERE download=$id)
            """;
        query.Parameters.AddWithValue("$id", id.ToString("N"));
        using var row = query.ExecuteReader();
        Assert.True(row.Read());
        return (row.GetInt32(0), row.GetInt32(1));
    }

    private static async Task<DownloadSnapshot> WaitAsync(DownloadManager manager, Guid id, DownloadStatus status)
    {
        var timer = Stopwatch.StartNew();
        while (true)
        {
            var item = manager.GetAll().Single(row => row.Id == id);
            if (item.Status == status && (status != DownloadStatus.Downloading || item.DownloadedBytes > 0))
                return item;
            if (timer.Elapsed > TimeSpan.FromSeconds(30) || item.Status is DownloadStatus.Failed
                or DownloadStatus.Completed or DownloadStatus.Paused or DownloadStatus.Cancelled)
                throw new InvalidOperationException($"Expected {status}, got {item.Status}. {item.Error}");
            await Task.Delay(20);
        }
    }

    public void Dispose() => _root.Delete(recursive: true);
}
