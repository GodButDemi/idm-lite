using System.Diagnostics;

namespace IdmLite.Core;

// One bucket per download, shared by all segments, and one for the manager.
internal sealed class BandwidthLimiter
{
    private const int SlicesPerSecond = 64;
    private const int PollMilliseconds = 16;
    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly object _gate = new();
    private volatile int _limitKBps;
    private double _credit;
    private long _last;

    public BandwidthLimiter(int limitKBps) => SetLimit(limitKBps);

    private double BytesPerSecond => _limitKBps * 1024.0;
    private double Capacity => 5 * BytesPerSecond / SlicesPerSecond;

    public void SetLimit(int limitKBps)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limitKBps);
        lock (_gate)
        {
            if (_limitKBps == limitKBps) return;
            _limitKBps = limitKBps;
            _last = Stopwatch.GetTimestamp();
            _credit = BytesPerSecond / SlicesPerSecond;
        }
    }

    public static ValueTask<int> AcquireAsync(BandwidthLimiter global, BandwidthLimiter local,
        int maxBytes, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);
        cancellationToken.ThrowIfCancellationRequested();
        if (global._limitKBps == 0 && local._limitKBps == 0)
            return ValueTask.FromResult(maxBytes);
        return WaitAsync(global, local, maxBytes, cancellationToken);
    }

    private static async ValueTask<int> WaitAsync(BandwidthLimiter global, BandwidthLimiter local,
        int maxBytes, CancellationToken token)
    {
        // Only one segment per download waits in the global queue. A slow download
        // waits for its own credit first, leaving other downloads free to proceed.
        await local._turn.WaitAsync(token).ConfigureAwait(false);
        try
        {
            while (true)
            {
                lock (local._gate)
                {
                    if (local.Ready(local.Slice(maxBytes))) break;
                }
                await Task.Delay(PollMilliseconds, token).ConfigureAwait(false);
            }

            await global._turn.WaitAsync(token).ConfigureAwait(false);
            try
            {
                while (true)
                {
                    // Recompute both limits after every wait, including live setting changes.
                    lock (global._gate)
                    lock (local._gate)
                    {
                        int count = global.Slice(local.Slice(maxBytes));
                        if (global.Ready(count) && local.Ready(count))
                        {
                            if (global._limitKBps > 0) global._credit -= count;
                            if (local._limitKBps > 0) local._credit -= count;
                            return count;
                        }
                    }
                    await Task.Delay(PollMilliseconds, token).ConfigureAwait(false);
                }
            }
            finally { global._turn.Release(); }
        }
        finally { local._turn.Release(); }
    }

    private int Slice(int maximum) => _limitKBps == 0
        ? maximum
        : (int)Math.Min(maximum, BytesPerSecond / SlicesPerSecond);

    private bool Ready(int count)
    {
        if (_limitKBps == 0) return true;
        long now = Stopwatch.GetTimestamp();
        _credit = Math.Min(Capacity, _credit + Stopwatch.GetElapsedTime(_last, now).TotalSeconds * BytesPerSecond);
        _last = now;
        return _credit >= count;
    }

    public static void Refund(BandwidthLimiter global, BandwidthLimiter local, int unusedBytes)
    {
        if (unusedBytes <= 0) return;
        global.ReturnCredit(unusedBytes);
        local.ReturnCredit(unusedBytes);
    }

    private void ReturnCredit(int count)
    {
        if (_limitKBps == 0) return;
        lock (_gate) _credit = Math.Min(Capacity, _credit + count);
    }
}
