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

public sealed record VideoResult(string FileName, string? Title)
{
    public static bool IsVideoFile(string name) =>
        Path.GetFileNameWithoutExtension(name) == "media" &&
        Path.GetExtension(name).ToLowerInvariant() is ".mp4" or ".mkv" or ".webm" or ".mov" or ".m4v" or ".flv" or ".avi" or ".ts";
}
