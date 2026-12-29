using System.Net;

namespace IdmLite.Core;

// Share pressure across jobs for the same origin. Keep the planned ranges and their SQLite offsets intact.
// Existing streams may drain, but no new attempt starts above the reduced ceiling.
internal sealed class AdaptiveConnections(int maximum, bool enabled)
{
    private readonly object _gate = new();
    private int _maximum = maximum;
    private int _limit = maximum;
    private bool _enabled = enabled;
    private int _inFlight, _successes;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal int Limit { get { lock (_gate) return _limit; } }

    internal void Configure(int count, bool adaptive)
    {
        lock (_gate)
        {
            if (_maximum == count && _enabled == adaptive) return;
            _maximum = _limit = count;
            _enabled = adaptive;
            _successes = 0;
            Signal();
        }
    }

    private void Signal()
    {
        var previous = _changed;
        _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        previous.TrySetResult();
    }

    public async Task<T> ExecuteAsync<T>(Func<Task<T>> send, CancellationToken token)
    {
        while (true)
        {
            Task ready;
            lock (_gate)
            {
                token.ThrowIfCancellationRequested();
                if (!_enabled || _limit == _maximum || _inFlight < _limit)
                {
                    _inFlight++;
                    break;
                }
                ready = _changed.Task;
            }
            await ready.WaitAsync(token).ConfigureAwait(false);
        }

        bool success = false, overloaded = false;
        try
        {
            T result = await send().ConfigureAwait(false);
            success = true;
            return result;
        }
        catch (HttpFailure error) when (error.Status is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
        {
            overloaded = true;
            throw;
        }
        finally
        {
            lock (_gate)
            {
                _inFlight--;
                if (!success) _successes = 0;
                if (overloaded && _enabled) _limit = Math.Max(1, _limit / 2);
                if (success && _limit < _maximum && ++_successes >= 10)
                {
                    _successes = 0;
                    _limit = _maximum;
                }
                Signal();
            }
        }
    }
}