using System.Security.Cryptography;

namespace IdmLite.Core;

public sealed partial class DownloadManager : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Job> _jobs = [];
    private readonly Dictionary<string, AdaptiveConnections> _origins = new(StringComparer.OrdinalIgnoreCase);
    private readonly StateStore _store;
    private readonly BandwidthLimiter _global;
    private readonly SegmentTransfer _transfer;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly Task _scheduler;
    private AppSettings _settings;
    private bool _closing;

    private readonly IVideoProvider? _video;

    public DownloadManager(string stateDirectory, AppSettings settings, IVideoProvider? video = null)
    {
        _video = video;
        _settings = settings.Normalize();
        _global = new(_settings.GlobalLimitKBps);
        _store = new StateStore(stateDirectory);
        _transfer = new SegmentTransfer(_store, _global);
        try
        {
            foreach (var job in _store.Load())
            {
                try { Recover(job); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    job.Info = job.Info with { Status = DownloadStatus.Paused, Error = ex.Message };
                    _store.Save(job, true);
                }
                _jobs.Add(job.Info.Id, job);
            }
        }
        catch
        {
            _store.Dispose();
            throw;
        }
        _scheduler = Task.Run(ScheduleAsync);
    }

    private void Recover(Job job)
    {
        var info = job.Info;
        if (info.Status is not (DownloadStatus.Downloading or DownloadStatus.Probing or DownloadStatus.Merging))
            return;
        if (info.Status == DownloadStatus.Probing && info.StartAt.HasValue)
        {
            job.Info = info with { Status = DownloadStatus.Scheduled };
            _store.Save(job);
            return;
        }

        // The process may have exited after the atomic rename and before the final SQL commit.
        if (info.Status == DownloadStatus.Merging && info.Sha256 != null &&
            !File.Exists(job.PayloadPath) && !File.Exists(job.LegacyMergePath) &&
            File.Exists(FileLayout.Long(info.TargetPath)))
        {
            using var file = File.OpenRead(FileLayout.Long(info.TargetPath));
            if (Convert.ToHexString(SHA256.HashData(file)) == info.Sha256)
            {
                Finish(job);
                return;
            }
        }
        if (info.IsVideo) FileLayout.Clean(job);
        FileLayout.Reconcile(job);
        job.Info = info with { Status = DownloadStatus.Paused, Sha256 = null };
        _store.Save(job, true);
    }

    public Guid Add(DownloadRequest request)
    {
        if (!Uri.TryCreate(request.Url?.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length != 0)
            throw new ArgumentException("HTTP veya HTTPS adresi gerekli.", nameof(request));

        string? folder = null;
        if (!string.IsNullOrWhiteSpace(request.SaveDirectory))
        {
            if (!Path.IsPathFullyQualified(request.SaveDirectory))
                throw new ArgumentException("Tam bir klasör yolu seçin.", nameof(request));
            folder = Path.GetFullPath(request.SaveDirectory);
        }
        string? requested = string.IsNullOrWhiteSpace(request.SaveName) ? null : FileLayout.Sanitize(request.SaveName);
        string? referer = null;
        if (!string.IsNullOrWhiteSpace(request.Referer))
        {
            if (!Uri.TryCreate(AppSettings.HeaderValue(request.Referer), UriKind.Absolute, out var source)
                || source.Scheme is not ("http" or "https") || source.UserInfo.Length != 0)
                throw new ArgumentException("Kaynak sayfa için HTTP veya HTTPS adresi gerekli.", nameof(request));
            referer = source.GetLeftPart(UriPartial.Query);
        }

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closing, this);
            var agent = string.IsNullOrWhiteSpace(request.UserAgent)
                ? _settings.UserAgent : AppSettings.HeaderValue(request.UserAgent);
            string name = requested ?? FileLayout.Name(uri);
            var cookie = string.IsNullOrWhiteSpace(request.Cookie) ? null : AppSettings.HeaderValue(request.Cookie);
            // Browser session data stays in this process. Only manual values can be sealed for restart.
            bool memoryOnly = request.BrowserCookie || !OperatingSystem.IsWindows();
            var info = new JobInfo(Guid.NewGuid(), uri.AbsoluteUri, folder ?? _settings.DownloadDirectory,
                agent, memoryOnly ? null : Cookies.Seal(cookie),
                Math.Max(0, request.LimitKBps), request.StartAt,
                DateTimeOffset.UtcNow, name) { Category = FileLayout.Classify(name, null), Referer = referer,
                    UseExactDirectory = folder != null, RequestedName = requested, BrowserCookie = request.BrowserCookie };
            var job = new Job(info, []);
            if (memoryOnly) job.SessionCookie = cookie;
            _store.Save(job);
            _jobs.Add(info.Id, job);
            return info.Id;
        }
    }

    public IReadOnlyList<DownloadSnapshot> GetAll()
    {
        lock (_gate) return _jobs.Values.Reverse().Select(j => j.Snapshot()).ToArray();
    }

    public void ApplySettings(AppSettings settings)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closing, this);
            _settings = settings.Normalize();
            _global.SetLimit(_settings.GlobalLimitKBps);
            foreach (var origin in _origins.Values)
                origin.Configure(_settings.Connections, _settings.AdaptiveConnections);
        }
    }

    public IReadOnlyList<ConnectionSnapshot> GetConnections(Guid id)
    {
        lock (_gate)
        {
            if (!_jobs.TryGetValue(id, out var job)) return [];
            return job.Parts.Select(part => part.Snapshot(job.Info.Status)).ToArray();
        }
    }

    private AdaptiveConnections ConnectionsFor(string url)
    {
        string origin = new Uri(url).GetLeftPart(UriPartial.Authority);
        lock (_gate)
        {
            if (!_origins.TryGetValue(origin, out var controller))
                _origins[origin] = controller = new(_settings.Connections, _settings.AdaptiveConnections);
            return controller;
        }
    }

    public void SetLimit(Guid id, int kbps)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closing, this);
            if (!_jobs.TryGetValue(id, out var job) || job.Removal != null) return;
            job.Limiter.SetLimit(kbps);
            job.Info = job.Info with { LimitKBps = kbps };
            _store.Save(job);
        }
    }

    public void Resume(Guid id)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closing, this);
            if (!_jobs.TryGetValue(id, out var job) || job.Removal != null) return;
            var previous = job.Info;
            if (previous.Status is not (DownloadStatus.Paused or DownloadStatus.Failed or
                DownloadStatus.Cancelled or DownloadStatus.Scheduled))
                return;
            job.CancelRequested = false;
            job.Info = previous with
            {
                Status = DownloadStatus.Queued, StartAt = null, Error = null, BrowserError = null, HiddenFromList = false,
                NeedsAuthorization = false,
                Retried = previous.Retried || previous.Error != null ||
                    previous.Status is DownloadStatus.Failed or DownloadStatus.Cancelled
            };
            _store.Save(job);
        }
    }

    // Bind a replacement session to the same job and exact URL. Do not persist
    // session material. A fresh HEAD still has to validate the checkpoint.
    public bool RenewSession(Guid id, string url, string? cookie)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        var value = string.IsNullOrWhiteSpace(cookie) ? null : AppSettings.HeaderValue(cookie);
        if (value != null && System.Text.Encoding.UTF8.GetByteCount(value) > 8192)
            throw new ArgumentException("Çerez 8 KB sınırını aşıyor.", nameof(cookie));
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closing, this);
            if (!_jobs.TryGetValue(id, out var job) || !job.Info.NeedsAuthorization ||
                job.Info.IsVideo || job.Info.Url != uri.AbsoluteUri || job.Removal != null ||
                job.Info.Status is not (DownloadStatus.Paused or DownloadStatus.Failed)) return false;
            job.SessionCookie = value;
            job.Info = job.Info with { BrowserCookie = true, ProtectedCookie = null };
            Resume(id);
            return true;
        }
    }

    public Task PauseAsync(Guid id) => StopAsync(id, false);
    public Task CancelAsync(Guid id) => StopAsync(id, true);

    private Task StopAsync(Guid id, bool cancel)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closing, this);
            if (!_jobs.TryGetValue(id, out var job)) return Task.CompletedTask;
            if (job.Removal != null) return job.Removal;
            if (job.Info.Status is DownloadStatus.Completed or DownloadStatus.Cancelled) return Task.CompletedTask;
            job.CancelRequested |= cancel;
            if (job.Run is { } running)
            {
                // Cancel can finish a provider synchronously. RunAsync then
                // re-enters this lock and clears job.Run before Cancel returns.
                job.Stop!.Cancel();
                return running;
            }
            StopSession(job);
            Interrupt(job, null, false);
            return Task.CompletedTask;
        }
    }

    private async Task ScheduleAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
        try
        {
            while (await timer.WaitForNextTickAsync(_shutdown.Token))
            {
                lock (_gate)
                {
                    if (_closing) return;
                    int slots = _settings.ConcurrentDownloads - _jobs.Values.Count(j =>
                        j.Info.Status is DownloadStatus.Downloading or DownloadStatus.Merging);
                    int probes = 4 - _jobs.Values.Count(j => j.Info.Status == DownloadStatus.Probing);
                    foreach (var job in _jobs.Values)
                    {
                        if (job.Run != null || job.Removal != null) continue;
                        if (job.Info.Status == DownloadStatus.Scheduled && job.Info.StartAt <= DateTimeOffset.UtcNow)
                            job.Info = job.Info with { Status = DownloadStatus.Queued };
                        if (job.Info.Status != DownloadStatus.Queued) continue;
                        bool probe = job.Session == null && !job.Info.IsVideo;
                        if (probe ? probes <= 0 : slots <= 0) continue;
                        if (probe) probes--; else slots--;
                        job.Info = job.Info with { Status = probe ? DownloadStatus.Probing : DownloadStatus.Downloading };
                        job.Stop = new CancellationTokenSource();
                        job.ResetMeter();
                        job.Run = Task.Run(() => RunAsync(job, probe, job.Stop.Token));
                    }
                }
            }
        }
        catch (OperationCanceledException) when (_shutdown.IsCancellationRequested) { }
    }

    private async Task RunAsync(Job job, bool probe, CancellationToken token)
    {
        Exception? error = null;
        RemoteFile? metadata = null;
        string? sha = null;
        try
        {
            lock (_gate) _store.Save(job);
            if (job.Info.IsVideo)
                sha = await RunVideoAsync(job, token);
            else if (probe)
            {
                job.Session = new HttpSession(job.Info, job.SessionCookie, ConnectionsFor(job.Info.Url),
                    (name, type) => ConfirmTarget(job, name, type));
                metadata = await job.Session.ProbeAsync(token);
            }
            else
            {
                try { await _transfer.FetchAsync(job, job.Session!, token); }
                catch (RangeIgnoredException)
                {
                    // All sibling requests have stopped. Never append a 200 body to a partial file.
                    token.ThrowIfCancellationRequested();
                    FileLayout.Clean(job);
                    lock (_gate)
                    {
                        job.Info = job.Info with { Ranges = false };
                        job.Parts = FileLayout.Plan(job.Info.TotalBytes, false, 1);
                        job.ResetMeter();
                        _store.Save(job, true);
                    }
                    await _transfer.FetchAsync(job, job.Session!, token);
                }
                lock (_gate)
                {
                    token.ThrowIfCancellationRequested();
                    job.Info = job.Info with { Status = DownloadStatus.Merging, TotalBytes = job.Received };
                    _store.Save(job, true);
                }
                Directory.CreateDirectory(FileLayout.Long(Path.GetDirectoryName(job.Info.TargetPath)!));
                sha = await FileLayout.HashAsync(job, token);
            }
        }
        catch (Exception ex) { error = ex; }

        lock (_gate)
        {
            try
            {
                if (probe && _closing && token.IsCancellationRequested && job.Info.StartAt.HasValue
                    && !job.CancelRequested)
                {
                    job.Info = job.Info with { Status = DownloadStatus.Scheduled };
                    _store.Save(job);
                }
                else if (token.IsCancellationRequested || error != null)
                    Interrupt(job, token.IsCancellationRequested ? null : error, probe);
                else if (metadata != null)
                    Prepare(job, metadata);
                else
                    Commit(job, sha!);
            }
            catch (Exception ex)
            {
                // Keep the manager usable if the volume becomes unavailable or SQLite is full.
                if (job.Info.Status != DownloadStatus.Completed)
                    job.Info = job.Info with { Status = DownloadStatus.Paused, Sha256 = null };
                job.Info = job.Info with { Error = ex.Message };
                try { _store.Save(job, true); }
                catch (Microsoft.Data.Sqlite.SqliteException) { /* Previous checkpoint survives. */ }
            }
            finally
            {
                if (job.Info.Status != DownloadStatus.Queued) StopSession(job);
                job.Stop!.Dispose();
                job.Stop = null;
                job.Run = null;
            }
        }
    }

    private JobInfo WithTarget(Job job, string fileName, string? contentType)
    {
        fileName = job.Info.RequestedName ?? fileName;
        var category = FileLayout.Classify(fileName, contentType);
        string target = FileLayout.Target(job.Info.Root, category, fileName, path => _jobs.Values.Any(j =>
            j != job && (j.Removal != null || j.Info.Status is not (DownloadStatus.Cancelled or DownloadStatus.Completed)) &&
            path.Equals(j.Info.TargetPath, StringComparison.OrdinalIgnoreCase)), job.Info.UseExactDirectory);
        return job.Info with
        {
            FileName = Path.GetFileName(target), Category = category, ContentType = contentType, TargetPath = target
        };
    }

    private void ConfirmTarget(Job job, string name, string? type)
    {
        string target;
        lock (_gate)
        {
            if (job.Info.FileName != name || job.Info.ContentType != type)
            {
                job.Info = WithTarget(job, name, type);
                _store.Save(job);
            }
            target = job.Info.TargetPath;
        }
        // Make the final category available to "Open folder" during the transfer.
        Directory.CreateDirectory(FileLayout.Long(Path.GetDirectoryName(target)!));
    }

    private void Prepare(Job job, RemoteFile remote)
    {
        var previous = job.Info;
        // Size and URL alone cannot distinguish two revisions. Never assemble
        // a stale checkpoint with new bytes without an ETag or Last-Modified.
        bool resume = job.Parts.Length > 0 && previous.Ranges && remote.Ranges &&
            previous.TotalBytes == remote.Length && previous.Validator != null &&
            previous.Validator == remote.Validator;
        if (!resume)
        {
            FileLayout.Clean(job);
            // Independently fetched ranges can straddle revisions of a resource.
            // Keep the Range request but read it as one response if If-Range is unavailable.
            job.Parts = FileLayout.Plan(remote.Length, remote.Ranges, remote.Validator == null ? 1 : _settings.Connections);
        }
        bool wait = previous.StartAt > DateTimeOffset.UtcNow;
        job.Info = WithTarget(job, remote.FileName, remote.ContentType) with
        {
            Status = wait ? DownloadStatus.Scheduled : DownloadStatus.Queued,
            StartAt = wait ? previous.StartAt : null,
            Redirects = remote.Redirects, TotalBytes = remote.Length,
            Ranges = remote.Ranges, Validator = remote.Validator, Error = null, Sha256 = null
        };
        FileLayout.Reconcile(job);
        _store.Save(job, true);
    }

    private static void StopSession(Job job)
    {
        job.Session?.Dispose();
        job.Session = null;
    }

    private void Interrupt(Job job, Exception? error, bool probe)
    {
        bool permanent = error is HttpFailure { Permanent: true };
        bool denied = !job.CancelRequested && !job.Info.IsVideo &&
            error is HttpFailure { Status: System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden };
        bool preserve = denied && job.Received > 0;
        if (job.CancelRequested || (permanent && !preserve) || job.Info.IsVideo)
        {
            if (job.CancelRequested) job.SessionCookie = null;
            FileLayout.Clean(job);
            foreach (var part in job.Parts) part.Offset = 0;
        }
        job.Info = job.Info with
        {
            Status = job.CancelRequested ? DownloadStatus.Cancelled : preserve ? DownloadStatus.Paused :
                (permanent && probe || job.Info.QueuedVideo && error != null) ? DownloadStatus.Failed : DownloadStatus.Paused,
            NeedsAuthorization = denied,
            Error = job.CancelRequested ? null : denied ? $"{error!.Message} · Oturumu yenilemek için yeniden deneyin." : error?.Message,
            BrowserError = job.CancelRequested || !job.Info.QueuedVideo || error == null ? null
                : error is VideoQueueException ? error.Message : "Video indirilemedi. Ayrıntılar için idmLite’ı açın.",
            Media = null,
            ProtectedCookie = job.CancelRequested || denied ? null : job.Info.ProtectedCookie,
            Sha256 = null
        };
        if (denied) job.SessionCookie = null;
        _store.Save(job, true);
    }

    private void Commit(Job job, string sha)
    {
        job.Info = job.Info with { Sha256 = sha };
        _store.Save(job, true);
        // Mark the file before the atomic rename so the visible download already has its zone.
        DownloadOrigin.MarkInternet(job.PayloadPath);
        File.Move(job.PayloadPath, FileLayout.Long(job.Info.TargetPath), overwrite: false);
        Finish(job);
    }

    private void Finish(Job job)
    {
        job.SessionCookie = null;
        job.Info = job.Info with { Status = DownloadStatus.Completed, ProtectedCookie = null };
        try { FileLayout.Clean(job); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            job.Info = job.Info with { Error = ex.Message };
        }
        _store.Save(job);
    }

    public async ValueTask DisposeAsync()
    {
        Task[] running;
        lock (_gate)
        {
            if (_closing) return;
            _closing = true;
            _shutdown.Cancel();
            foreach (var job in _jobs.Values)
            {
                if (job.Run != null) job.Stop!.Cancel();
                else StopSession(job);
            }
            running = _jobs.Values.Select(j => j.Removal ?? j.Run).OfType<Task>().Distinct().ToArray();
        }
        try
        {
            await _scheduler.ConfigureAwait(false);
            await Task.WhenAll(running).ConfigureAwait(false);
        }
        finally
        {
            _shutdown.Dispose();
            _store.Dispose();
        }
    }
}
