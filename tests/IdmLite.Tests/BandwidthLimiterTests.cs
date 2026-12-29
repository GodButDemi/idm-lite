using System.Diagnostics;
using IdmLite.Core;
using Xunit;

namespace IdmLite.Tests;

public sealed class BandwidthLimiterTests
{
    [Theory]
    [InlineData(64, 0, true)]
    [InlineData(0, 64, false)]
    [InlineData(64, 128, true)]
    [InlineData(128, 64, false)]
    public async Task ParallelReadersShareTheTighterBudget(int globalKBps, int localKBps, bool separateJobs)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var global = new BandwidthLimiter(globalKBps);
        var shared = new BandwidthLimiter(localKBps);
        var timer = Stopwatch.StartNew();
        await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            var local = separateJobs ? new BandwidthLimiter(localKBps) : shared;
            int remaining = 4096;
            while (remaining > 0)
            {
                int granted = await BandwidthLimiter.AcquireAsync(global, local, remaining, timeout.Token);
                Assert.InRange(granted, 1, remaining);
                remaining -= granted;
            }
        }));
        // A 16 KiB transfer at 64 KiB/s takes 250 ms, less at most one idle burst.
        Assert.True(timer.ElapsedMilliseconds >= 160, $"Elapsed {timer.ElapsedMilliseconds} ms");
    }

    [Fact]
    public async Task LimitsCanBeChangedAndRemovedWhileRunning()
    {
        var global = new BandwidthLimiter(0);
        var local = new BandwidthLimiter(0);
        const int requested = 64 * 1024;
        Assert.Equal(requested, await BandwidthLimiter.AcquireAsync(global, local, requested, default));
        global.SetLimit(1);
        int grant = await BandwidthLimiter.AcquireAsync(global, local, requested, default);
        Assert.InRange(grant, 1, 1024);
        BandwidthLimiter.Refund(global, local, grant - 1);
        local.SetLimit(2);
        global.SetLimit(0);
        Assert.InRange(await BandwidthLimiter.AcquireAsync(global, local, requested, default), 1, 2048);
        local.SetLimit(0);
        Assert.Equal(requested, await BandwidthLimiter.AcquireAsync(global, local, requested, default));
    }

    [Fact]
    public async Task CancellationReleasesQueuedReadersAndLeavesLimiterUsable()
    {
        var global = new BandwidthLimiter(1);
        var local = new BandwidthLimiter(1);
        using var stop = new CancellationTokenSource();
        var readers = Enumerable.Range(0, 8).Select(async _ =>
        {
            while (true)
                await BandwidthLimiter.AcquireAsync(global, local, 4096, stop.Token);
        }).ToArray();

        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Task.WhenAll(readers));
        Assert.All(readers, task => Assert.True(task.IsCanceled));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        Assert.Equal(1, await BandwidthLimiter.AcquireAsync(global, local, 1, timeout.Token));
    }
}
