using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace IdmLite.Core;

// Only the manager changes job metadata. Segment workers own their individual offsets.
internal sealed record JobInfo(Guid Id, string Url, string Root, string UserAgent, string? ProtectedCookie,
    int LimitKBps, DateTimeOffset? StartAt, DateTimeOffset CreatedAt, string FileName)
{
    public Category Category { get; init; } = Category.Other;
    public DownloadStatus Status { get; init; } = DownloadStatus.Queued;
    public string TargetPath { get; init; } = "";
    public long? TotalBytes { get; init; }
    public bool Ranges { get; init; }
    public string? Validator { get; init; }
    public string? ContentType { get; init; }
    public string? Referer { get; init; }
    public string[] Redirects { get; init; } = [];
    public string? Error { get; init; }
    public string? Sha256 { get; init; }
    public bool HiddenFromList { get; init; }
    public bool NeedsAuthorization { get; init; }
    public bool UseExactDirectory { get; init; }
    public string? RequestedName { get; init; }
    public bool Retried { get; init; }
    public bool IsVideo { get; init; }
    public bool QueuedVideo { get; init; }
    public double? ElapsedSeconds { get; init; }
    public int? MinimumHeight { get; init; }
    public VideoDetails? Media { get; init; }
    public string? BrowserError { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool BrowserCookie { get; init; }
}

internal sealed class Segment(int index, long start, long? end, long offset = 0)
{
    public int Index { get; } = index;
    public long Start { get; } = start;
    public long? End { get; } = end;
    public long? Length => End - Start + 1;
    private long _offset = offset;
    private long _sampleBytes = offset, _sampleTime = Stopwatch.GetTimestamp();
    private double _speed;
    public volatile ConnectionState State;

    // Sample each worker independently, only when a live transfer window asks for it.
    internal ConnectionSnapshot Snapshot(DownloadStatus status)
    {
        long bytes = Offset;
        var state = status switch
        {
            DownloadStatus.Cancelled => ConnectionState.Cancelled,
            DownloadStatus.Failed => ConnectionState.Failed,
            DownloadStatus.Completed or DownloadStatus.Merging => ConnectionState.Completed,
            _ when Length == bytes => ConnectionState.Completed,
            DownloadStatus.Paused => ConnectionState.Paused,
            DownloadStatus.Downloading => State,
            _ => ConnectionState.Waiting
        };
        double elapsed = Stopwatch.GetElapsedTime(_sampleTime).TotalSeconds;
        if (elapsed >= .3 || state != ConnectionState.Downloading)
        {
            _speed = state == ConnectionState.Downloading ? Math.Max(0, bytes - _sampleBytes) / elapsed : 0;
            _sampleTime = Stopwatch.GetTimestamp();
            _sampleBytes = bytes;
        }
        return new(Index + 1, bytes, Length, _speed, state);
    }
    public long Offset
    {
        get => Interlocked.Read(ref _offset);
        set => Interlocked.Exchange(ref _offset, value);
    }
}

internal sealed class Job(JobInfo info, Segment[] parts)
{
    public JobInfo Info { get; set; } = info;
    public Segment[] Parts { get; set; } = parts;
    public long Received => Parts.Sum(part => part.Offset);
    public BandwidthLimiter Limiter { get; } = new(info.LimitKBps);
    public CancellationTokenSource? Stop { get; set; }
    public Task? Run { get; set; }
    public Task? Removal { get; set; }
    public bool CancelRequested { get; set; }
    public HttpSession? Session { get; set; }
    public string? SessionCookie { get; set; }
    public string PartDirectory { get; } = FileLayout.Long(Path.Combine(info.Root, ".idmLite", info.Id.ToString("N")));
    public string PayloadPath => Path.Combine(PartDirectory, "download.part");
    public string LegacyPartPath(Segment part) => Path.Combine(PartDirectory, $"{part.Index:D2}.part");
    public string LegacyMergePath => Path.Combine(PartDirectory, "merged.tmp");

    private long _lastBytes;
    private long _started = Stopwatch.GetTimestamp();
    private long _lastTime = Stopwatch.GetTimestamp();
    private double _speed;
    private long _videoSample;
    private double? _videoSpeed, _videoEta;

    internal void VideoSample(VideoProgress progress)
    {
        _videoSample = Stopwatch.GetTimestamp();
        _videoSpeed = progress.Speed is >= 0 and < long.MaxValue ? progress.Speed : null;
        _videoEta = progress.Eta is >= 0 and < int.MaxValue ? progress.Eta : null;
    }
    public double ElapsedSeconds => Stopwatch.GetElapsedTime(_started).TotalSeconds;
    public void ResetMeter(bool restartTimer = true)
    {
        _speed = 0;
        _lastTime = Stopwatch.GetTimestamp();
        if (restartTimer) _started = _lastTime;
        _videoSpeed = _videoEta = null;
        _lastBytes = Received;
    }

    public DownloadSnapshot Snapshot()
    {
        var count = Received;
        var elapsed = Stopwatch.GetElapsedTime(_lastTime).TotalSeconds;
        if (Info.Status == DownloadStatus.Downloading && elapsed >= 0.35)
        {
            double sample = Math.Max(0, count - _lastBytes) / elapsed;
            _speed = _speed == 0 || sample == 0 ? sample : _speed * .55 + sample * .45;
            _lastBytes = count;
            _lastTime = Stopwatch.GetTimestamp();
        }
        bool fresh = Info.Status == DownloadStatus.Downloading && Info.QueuedVideo &&
            Stopwatch.GetElapsedTime(_videoSample).TotalSeconds < 4;
        double speed = fresh ? _videoSpeed ?? _speed : _speed;
        return new(Info.Id, Info.Url, Info.FileName, Info.TargetPath, Info.Category, Info.Status,
            Info.TotalBytes, count, Info.Status == DownloadStatus.Downloading ? speed : 0, Info.LimitKBps,
            Info.StartAt, Info.Error, Info.Sha256, Parts.Length, Info.ContentType, [..Info.Redirects], Info.CreatedAt)
        {
            HiddenFromList = Info.HiddenFromList,
            NeedsAuthorization = Info.NeedsAuthorization,
            IsVideo = Info.IsVideo,
            Media = Info.Media,
            BrowserError = Info.BrowserError,
            ElapsedSeconds = Info.Status == DownloadStatus.Downloading ? ElapsedSeconds : Info.ElapsedSeconds,
            EtaSeconds = fresh ? _videoEta : null,
            Retried = Info.Retried
        };
    }
}

internal static class Cookies
{
    public static string? Seal(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var data = Encoding.UTF8.GetBytes(AppSettings.HeaderValue(raw));
        return Convert.ToBase64String(ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser));
    }

    public static string? Open(string? encoded)
    {
        if (encoded is null) return null;
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var data = ProtectedData.Unprotect(Convert.FromBase64String(encoded), null, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(data);
    }
}
