using System.Text.Json;

namespace IdmLite.Core;

public enum DownloadStatus { Queued, Probing, Scheduled, Downloading, Merging, Paused, Completed, Failed, Cancelled }
public enum Category { Video, Music, Document, Program, Other }
public enum ConnectionState { Waiting, Connecting, Downloading, Retrying, Paused, Completed, Cancelled, Failed }
public sealed record ConnectionSnapshot(int Number, long DownloadedBytes, long? TotalBytes,
    double BytesPerSecond, ConnectionState State);

internal static class HistoryRules
{
    internal static bool Includes(DownloadStatus status, bool retried) =>
        status is DownloadStatus.Failed or DownloadStatus.Cancelled ||
        status == DownloadStatus.Completed && !retried;
}

public sealed record DownloadRequest(string Url, string? Cookie = null, string? UserAgent = null,
    int LimitKBps = 0, DateTimeOffset? StartAt = null, string? Referer = null)
{
    public bool BrowserCookie { get; init; }
    // Null directory uses the user's usual category folders.
    public string? SaveDirectory { get; init; }
    public string? SaveName { get; init; }
    public override string ToString() => nameof(DownloadRequest);
}

public sealed record DownloadSnapshot(Guid Id, string Url, string FileName, string TargetPath, Category Category,
    DownloadStatus Status, long? TotalBytes, long DownloadedBytes, double BytesPerSecond, int LimitKBps,
    DateTimeOffset? StartAt, string? Error, string? Sha256, int SegmentCount, string? ContentType,
    string[] Redirects, DateTimeOffset CreatedAt)
{
    public bool HiddenFromList { get; init; }
    public bool NeedsAuthorization { get; init; }
    public bool IsVideo { get; init; }
    public VideoDetails? Media { get; init; }
    public string? BrowserError { get; init; }
    public double? ElapsedSeconds { get; init; }
    public double? EtaSeconds { get; init; }
    internal bool Retried { get; init; }
    public bool IsInHistory => HistoryRules.Includes(Status, Retried);
}

public sealed record AppSettings
{
    public string DownloadDirectory { get; init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "idmLite");
    public int Connections { get; init; } = 8;
    public bool AdaptiveConnections { get; init; } = true;
    public int ConcurrentDownloads { get; init; } = 3;
    public int GlobalLimitKBps { get; init; }
    public bool LightTheme { get; init; }
    public bool MonitorClipboard { get; init; }
    public bool CheckForUpdates { get; init; } = true;
    [System.Text.Json.Serialization.JsonPropertyName("onboardingShownVersion")]
    public string? OnboardingShownVersion { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("onboardingPingVersion")]
    public string? OnboardingPingVersion { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("hideOnboarding")]
    public bool HideOnboarding { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("hideSmartAppControlBanner")]
    public bool HideSmartAppControlBanner { get; init; }
    public string Language { get; init; } = "tr";
    public const string DefaultUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) " +
        "AppleWebKit/537.36 (KHTML, like Gecko) Chrome/159.0.0.0 Safari/537.36";
    public string UserAgent { get; init; } = DefaultUserAgent;

    // The previous release saved its default in both config.json and the job history.
    internal static string ResolveUserAgent(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Trim() == "idmLite/1.0"
            ? DefaultUserAgent : HeaderValue(value);

    internal AppSettings Normalize()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(DownloadDirectory);
        return this with
        {
            DownloadDirectory = Path.GetFullPath(Environment.ExpandEnvironmentVariables(DownloadDirectory),
                AppContext.BaseDirectory),
            Connections = Math.Clamp(Connections, 1, 32),
            ConcurrentDownloads = Math.Clamp(ConcurrentDownloads, 1, 32),
            GlobalLimitKBps = Math.Max(0, GlobalLimitKBps),
            Language = Language == "en" ? "en" : "tr",
            UserAgent = ResolveUserAgent(UserAgent)
        };
    }

    internal static string HeaderValue(string value)
    {
        if (value.Any(char.IsControl)) throw new ArgumentException("HTTP başlığında geçersiz karakter.");
        return value.Trim();
    }
}

public sealed class ConfigStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip
    };

    public string StateDirectory { get; }
    private string FilePath => Path.Combine(StateDirectory, "config.json");

    public ConfigStore() : this(AppContext.BaseDirectory,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "idmLite")) { }

    internal ConfigStore(string executableDirectory, string userDirectory)
    {
        StateDirectory = File.Exists(Path.Combine(executableDirectory, "config.json"))
            ? executableDirectory : userDirectory;
    }

    public AppSettings Load()
    {
        if (File.Exists(FilePath))
            return (JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options)
                ?? throw new InvalidDataException("config.json")).Normalize();
        var settings = new AppSettings();
        Save(settings);
        return settings;
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(StateDirectory);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings.Normalize(), Options));
        File.Move(temp, FilePath, true);
    }
}
