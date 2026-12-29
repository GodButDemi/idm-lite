using System.Net;
using IdmLite.Core;
using Xunit;

namespace IdmLite.Tests;

public sealed class AdaptiveConnectionTests
{
    private static async Task Reject(AdaptiveConnections pool, int status)
    {
        await Assert.ThrowsAsync<HttpFailure>(() => pool.ExecuteAsync(
            () => Task.FromException<int>(new HttpFailure((HttpStatusCode)status)), default));
    }
    private static Task<int> Success(AdaptiveConnections pool) => pool.ExecuteAsync(() => Task.FromResult(1), default);

    [Fact]
    public async Task RepeatedOverloadHalvesThenTenSuccessesRecover()
    {
        var pool = new AdaptiveConnections(8, true);
        foreach (int expected in new[] { 4, 2, 1, 1 })
        {
            await Reject(pool, expected == 2 ? 503 : 429);
            Assert.Equal(expected, pool.Limit);
        }
        for (int i = 0; i < 9; i++) await Success(pool);
        await Reject(pool, 408);
        for (int i = 0; i < 9; i++) await Success(pool);
        Assert.Equal(1, pool.Limit);
        await Success(pool);
        Assert.Equal(8, pool.Limit);
    }

    [Fact]
    public async Task QueuedRequestsRespectNewLimitAndCancellation()
    {
        var pool = new AdaptiveConnections(2, true);
        await Reject(pool, 503);
        var paused = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = pool.ExecuteAsync(() => paused.Task, default);
        var second = Success(pool);
        Assert.False(second.IsCompleted);
        using var stop = new CancellationTokenSource();
        var third = pool.ExecuteAsync(() => Task.FromResult(1), stop.Token);
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => third);
        paused.SetResult(1);
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task DisablingRestoresConfiguredLimit()
    {
        Assert.True(new AppSettings().AdaptiveConnections);
        var pool = new AdaptiveConnections(8, true);
        await Reject(pool, 429);
        pool.Configure(8, false);
        await Reject(pool, 503);
        Assert.Equal(8, pool.Limit);
    }

    [Fact]
    public async Task OverloadedProbeRestrictsStreamsWithoutRepartitioning()
    {
        var root = Directory.CreateTempSubdirectory("idmLite-adaptive-");
        try
        {
            int calls = 0;
            await using var server = new LocalServer(8 * LocalServer.MiB)
            {
                HoldAtPercent = 25,
                Status = request => request.Method == "HEAD" && Interlocked.Increment(ref calls) == 1 ? 429 : 200
            };
            await using var manager = new DownloadManager(root.FullName, new AppSettings { DownloadDirectory = root.FullName });
            var id = manager.Add(new DownloadRequest(server.Url));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            try
            {
                while (manager.GetConnections(id).Count(s => s.DownloadedBytes > 0) < 4)
                    await Task.Delay(25, timeout.Token);
                var rows = manager.GetConnections(id);
                Assert.Equal(8, rows.Count);
                Assert.Equal(4, server.Gets.Length);
                Assert.Equal(4, rows.Count(s => s.State == ConnectionState.Waiting));
                Assert.Equal(4, rows.Count(s => s.State == ConnectionState.Downloading));
            }
            finally { server.Release(); }
            while (manager.GetAll().Single().Status != DownloadStatus.Completed)
                await Task.Delay(25, timeout.Token);
            Assert.Equal(8, server.Gets.Length);
            Assert.All(manager.GetConnections(id), row => Assert.Equal(ConnectionState.Completed, row.State));
        }
        finally { root.Delete(true); }
    }
}