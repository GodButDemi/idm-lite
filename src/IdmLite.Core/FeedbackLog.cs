using System.Globalization;
using System.Text;

namespace IdmLite.Core;

public enum FeedbackEvent
{
    Started, Stopped, DownloadCompleted, DownloadFailed, DownloadCancelled, FeedbackSent, FeedbackFailed
}

// Only predefined events are recorded. Never write URLs, names, request headers,
// exception messages, or contents of feedback forms to this diagnostic log.
public sealed class FeedbackLog(string? directory = null, TimeProvider? clock = null)
{
    private const int PreviewBytes = 8 * 1024;
    private const string DateFormat = "yyyy-MM-dd";
    private static readonly string[] AllowedEvents = Enum.GetNames<FeedbackEvent>();
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly object _gate = new();
    private DateOnly? _cleaned;

    public string DirectoryPath { get; } = directory ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "idmLite", "logs");

    private string PathFor(DateOnly day) =>
        Path.Combine(DirectoryPath, "idmLite-" + day.ToString(DateFormat, CultureInfo.InvariantCulture) + ".log");

    public void Write(FeedbackEvent entry)
    {
        if (!Enum.IsDefined(entry)) throw new ArgumentOutOfRangeException(nameof(entry));
        lock (_gate)
        {
            try
            {
                var now = _clock.GetLocalNow();
                var today = DateOnly.FromDateTime(now.Date);
                Directory.CreateDirectory(DirectoryPath);
                if (_cleaned != today)
                {
                    CleanOldFiles(today);
                    _cleaned = today;
                }

                string path = PathFor(today);
                if (File.Exists(path) && new FileInfo(path).LinkTarget != null) return;
                string time = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                File.AppendAllText(path, $"{time} {entry}\r\n", Encoding.ASCII);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Diagnostics must not stop downloads when the profile is read-only or full.
            }
        }
    }

    private void CleanOldFiles(DateOnly today)
    {
        // Today's log and the six preceding local calendar days remain available.
        foreach (var file in Directory.EnumerateFiles(DirectoryPath, "idmLite-????-??-??.log"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name.Length != 18 || !DateOnly.TryParseExact(name[8..], DateFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) || day >= today.AddDays(-6))
                continue;
            try { File.Delete(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    public string ReadToday()
    {
        lock (_gate)
        {
            try
            {
                string path = PathFor(DateOnly.FromDateTime(_clock.GetLocalNow().Date));
                if (!File.Exists(path) || new FileInfo(path).LinkTarget != null) return "";
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var buffer = new byte[(int)Math.Min(file.Length, PreviewBytes)];
                file.Seek(-buffer.Length, SeekOrigin.End);
                file.ReadExactly(buffer);

                // Even when a third party has edited the file, include only known event lines.
                var lines = Encoding.ASCII.GetString(buffer).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
                return string.Join("\r\n", lines.Where(IsEventLine));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return "";
            }
        }
    }

    private static bool IsEventLine(string line) =>
        line.Length > 9 && line[8] == ' ' && AllowedEvents.Contains(line[9..]) &&
        TimeOnly.TryParseExact(line[..8], "HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
