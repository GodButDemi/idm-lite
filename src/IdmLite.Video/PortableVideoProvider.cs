using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using IdmLite.Core;
using IdmLite.Shared;

namespace IdmLite.Video;

// Desktop users may still opt in to the separate tools for generic manual URLs.
// An automatic request can only run the bundled single-public-post helper.
public sealed class PortableVideoProvider : ISharedVideoBandwidth
{
    private const string Repair = "Video araçları doğrulanamadı. Eklenti kurulumunu yenileyin.";
    private const string Invalid = "Video yardımcısı geçerli bir sonuç döndürmedi.";
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, MaxDepth = 3,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private readonly string _root;
    private string Python => Path.Combine(_root, "runtime", "python.exe");
    private string Script => Path.Combine(_root, "yerel", "video_job.py");
    private string Manifest => Path.Combine(_root, "files.json");
    private string Receipt => Path.Combine(_root, "setup.json");
    private string Tools => Path.Combine(_root, "tools");
    public static PortableVideoProvider Default { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "idmLiteVideo"));
    internal PortableVideoProvider(string root) => _root = Path.GetFullPath(root);

    public bool Installed => VideoTools.Default.Installed;
    public Task InstallAsync(IProgress<int> progress, CancellationToken token) =>
        VideoTools.Default.InstallAsync(progress, token);
    public Task<VideoResult> FetchAsync(string url, string directory, int limitKBps,
        Action<long, long?> progress, CancellationToken token) =>
        VideoTools.Default.FetchAsync(url, directory, limitKBps, progress, token);

    public bool CanQueue(string url, int? minimumHeight) => QueueVideoUrl.Accepts(url, minimumHeight)
        && File.Exists(Python) && File.Exists(Script) && File.Exists(Manifest)
        && File.Exists(Path.Combine(Tools, "ffmpeg.exe")) && File.Exists(Path.Combine(Tools, "ffprobe.exe"))
        && VideoSetupReady();

    private bool VideoSetupReady()
    {
        try
        {
            RejectLink(_root);
            RejectLink(Receipt);
            using var stream = File.OpenRead(Receipt);
            if (stream.Length is 0 or > 65536) return false;
            using var doc = JsonDocument.Parse(stream);
            var data = doc.RootElement;
            return data.ValueKind == JsonValueKind.Object &&
                data.TryGetProperty("videoReady", out var ready) && ready.ValueKind == JsonValueKind.True &&
                data.TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.String &&
                version.GetString() == typeof(PortableVideoProvider).Assembly.GetName().Version?.ToString(3);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }

    private static void RejectLink(string path)
    {
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) throw new VideoQueueException(Repair);
    }

    internal async Task VerifyAsync(CancellationToken token)
    {
        RejectLink(_root);
        RejectLink(Manifest);
        await using var stream = File.OpenRead(Manifest);
        if (stream.Length is 0 or > 1024 * 1024) throw new VideoQueueException(Repair);
        var files = await JsonSerializer.DeserializeAsync<Dictionary<string, string>>(stream, Options, token);
        if (files == null) throw new VideoQueueException(Repair);
        // Use only fixed script names and direct children of our own runtime.
        // This covers python.exe, its DLLs, the import path and the yt-dlp wheel.
        string runtime = Path.Combine(_root, "runtime");
        RejectLink(runtime);
        if (!files.ContainsKey("runtime/python.exe") ||
            !files.Keys.Any(name => name.StartsWith("runtime/", StringComparison.Ordinal) &&
                name.EndsWith("._pth", StringComparison.Ordinal)) ||
            !files.Keys.Any(name => name.StartsWith("runtime/yt_dlp-", StringComparison.Ordinal) &&
                name.EndsWith(".whl", StringComparison.Ordinal)))
            throw new VideoQueueException(Repair);
        var installed = Directory.EnumerateFiles(runtime)
            .Select(file => "runtime/" + Path.GetFileName(file)).ToHashSet(StringComparer.Ordinal);
        if (!installed.SetEquals(files.Keys.Where(name => name.StartsWith("runtime/", StringComparison.Ordinal))))
            throw new VideoQueueException(Repair);
        var required = new[] { "yerel/video_job.py", "yerel/indir.py", "yerel/social.py" }
            .Concat(installed);
        foreach (string name in required)
        {
            string path = Path.Combine(_root, name);
            RejectLink(Path.GetDirectoryName(path)!);
            RejectLink(path);
            if (!files.TryGetValue(name, out var digest) || digest is not { Length: 64 }
                || !await VideoTools.MatchesAsync(path, digest.ToUpperInvariant(), token))
                throw new VideoQueueException(Repair);
        }
        RejectLink(Tools);
        foreach (var (name, digest) in new[]
        {
            ("ffmpeg.exe", "228D7A8556258DE907FDB55F36850078EBC7680B84EC30D84EA02E99BEC1D1EB"),
            ("ffprobe.exe", "0FDE260F5ABD35C9CAFD96F594CC76365A780C1B73A90E35B6A3409EA1DB1BF0")
        })
        {
            string path = Path.Combine(Tools, name);
            RejectLink(path);
            if (!await VideoTools.MatchesAsync(path, digest, token)) throw new VideoQueueException(Repair);
        }
    }

    internal ProcessStartInfo Command(string directory)
    {
        var start = VideoTools.ProcessInfo(Python, directory, "-I", "-B", "-X", "utf8", Script);
        start.Environment["PATH"] = string.Join(Path.PathSeparator, Tools, Environment.SystemDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        start.Environment["NoDefaultCurrentDirectoryInExePath"] = "1";
        return start;
    }

    public Task<VideoResult> FetchQueuedAsync(string url, int? minimumHeight, string directory,
        int limitKBps, Action<VideoProgress> progress, CancellationToken token)
        => FetchAsync(url, minimumHeight, directory, limitKBps, progress, token, null);

    public Task<VideoResult> FetchMeteredAsync(string url, int? minimumHeight, string directory,
        Func<int, ValueTask> charge, Action<VideoProgress> progress, CancellationToken token)
        => FetchAsync(url, minimumHeight, directory, 0, progress, token, charge);

    private async Task<VideoResult> FetchAsync(string url, int? minimumHeight, string directory,
        int limitKBps, Action<VideoProgress> progress, CancellationToken token, Func<int, ValueTask>? charge)
    {
        if (!CanQueue(url, minimumHeight)) throw new VideoQueueException(Repair);
        RejectLink(directory);
        if (Directory.EnumerateFileSystemEntries(directory).Any())
            throw new VideoQueueException("Video için boş bir geçici klasör gerekli.");
        try { await VerifyAsync(token); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        { throw new VideoQueueException(Repair); }

        // Use the ordinary drive path where possible so every child tool sees
        // the same working directory as Python. Keep extended and UNC paths intact.
        if (OperatingSystem.IsWindows() && directory.Length is > 7 and < 240 &&
            directory.StartsWith(@"\\?\", StringComparison.Ordinal) && directory[5] == ':')
            directory = directory[4..];
        var input = JsonSerializer.Serialize(new { url, height = minimumHeight, directory, limitKBps,
            sharedBandwidth = charge != null ? (bool?)true : null }, Options);
        var response = new Response(progress);
        int exit = await VideoTools.ExecuteAsync(Command(directory), response.Read, token, input, charge);
        return response.Finish(exit);
    }

    private sealed record Event(long? Bytes, long? Total, double? Speed, double? Eta,
        string? FileName, string? Title, int Width, int Height, string? Audio, string? Video,
        double Duration, int Channels, string? Error);

    internal sealed class Response(Action<VideoProgress> progress)
    {
        private VideoResult? _result;
        private string? _error;

        private static bool Codec(string? value) => value is { Length: > 0 and <= 64 } &&
            value.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_');

        internal void Read(string line)
        {
            if (line.Length > 16384 || _result != null || _error != null) throw new VideoQueueException(Invalid);
            Event? data;
            try { data = JsonSerializer.Deserialize<Event>(line, Options); }
            catch (JsonException) { throw new VideoQueueException(Invalid); }
            if (data == null) throw new VideoQueueException(Invalid);
            if (data.Error is { } error)
            {
                _error = error.Length is > 0 and <= 320 && !error.Any(char.IsControl)
                    && error.IndexOfAny(['/', '\\', '@', '=']) < 0 ? error : Invalid;
            }
            else if (data.FileName is string file)
            {
                if (Path.GetFileName(file) != file || !VideoResult.IsVideoFile(file)
                    || data.Width is < 1 or > 16384 || data.Height is < 1 or > 16384
                    || !Codec(data.Video) || !Codec(data.Audio) || data.Channels is < 1 or > 64
                    || data.Duration <= 0 || !double.IsFinite(data.Duration))
                    throw new VideoQueueException(Invalid);
                _result = new VideoResult(file, data.Title,
                    new(data.Width, data.Height, data.Audio!, data.Video!, data.Duration, data.Channels));
            }
            else if (data.Bytes is long bytes && bytes >= 0)
                progress(new(bytes, data.Total, data.Speed, data.Eta));
            else throw new VideoQueueException(Invalid);
        }

        internal VideoResult Finish(int exit) => exit == 0 && _result != null
            ? _result : throw new VideoQueueException(_error ?? Invalid);
    }
}
