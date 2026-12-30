using System;
using System.Diagnostics;
using System.IO;
using IdmLite.Core;

namespace IdmLite.App;

internal static class DownloadActions
{
    public static ProcessStartInfo? PlayVideo(DownloadSnapshot item)
    {
        // A server can label an executable as video. Trust only the final file extension.
        string path = item.TargetPath;
        if (item.Status != DownloadStatus.Completed || !Path.IsPathFullyQualified(path) ||
            Path.GetExtension(path).ToLowerInvariant() is not
                (".mp4" or ".mkv" or ".webm" or ".mov" or ".avi" or ".m4v" or ".wmv" or ".flv"
                 or ".mpg" or ".mpeg" or ".ogv" or ".3gp" or ".ts" or ".m2ts")) return null;
        return new ProcessStartInfo(path) { UseShellExecute = true, Verb = "open" };
    }

    public static ProcessStartInfo? ShowInFolder(DownloadSnapshot item)
    {
        string path = item.TargetPath;
        if (!Path.IsPathFullyQualified(path)) return null;
        string? directory = Path.GetDirectoryName(path);
        if (!Directory.Exists(directory)) return null;
        if (item.Status != DownloadStatus.Completed || !File.Exists(path))
            return new ProcessStartInfo(directory) { UseShellExecute = true };

        string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        return new ProcessStartInfo(explorer, $"/select,\"{path}\"") { UseShellExecute = false };
    }
}
