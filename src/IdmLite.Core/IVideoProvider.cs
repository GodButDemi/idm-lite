namespace IdmLite.Core;

// A video provider is optional. The ordinary download engine never installs tools
// or starts another executable. Output belongs in the job's private scratch folder.
public interface IVideoProvider
{
    bool Installed { get; }
    Task InstallAsync(IProgress<int> progress, CancellationToken token);
    Task<VideoResult> FetchAsync(string url, string directory, int limitKBps,
        Action<long, long?> progress, CancellationToken token);
}

// Automatic browser jobs are a separate capability. They must never fall back
// to the generic URL handler if the installed portable helper is unavailable.
public interface IQueuedVideoProvider : IVideoProvider
{
    bool CanQueue(string url, int? minimumHeight);
    Task<VideoResult> FetchQueuedAsync(string url, int? minimumHeight, string directory, int limitKBps,
        Action<VideoProgress> progress, CancellationToken token);
}

// Explicit capability so older providers retain their own per-process limiter.
public interface ISharedVideoBandwidth : IQueuedVideoProvider
{
    Task<VideoResult> FetchMeteredAsync(string url, int? minimumHeight, string directory,
        Func<int, ValueTask> charge, Action<VideoProgress> progress, CancellationToken token);
}

public sealed record VideoProgress(long Bytes, long? Total, double? Speed = null, double? Eta = null);
public sealed record VideoDetails(int Width, int Height, string Audio, string Video, double Duration, int Channels);

// Only curated user-facing helper messages may cross back into the browser.
public sealed class VideoQueueException(string message) : IOException(message);

public sealed record VideoResult(string FileName, string? Title, VideoDetails? Details = null)
{
    public static bool IsVideoFile(string name) =>
        Path.GetFileNameWithoutExtension(name) == "media" &&
        Path.GetExtension(name).ToLowerInvariant() is ".mp4" or ".mkv" or ".webm" or ".mov" or ".m4v" or ".flv" or ".avi" or ".ts";
}
