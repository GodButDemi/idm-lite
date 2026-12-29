using System.Text;

namespace IdmLite.Core;

/// <summary>Applies Windows' Internet zone without recording the source URL or referrer.</summary>
public static class DownloadOrigin
{
    public static bool MarkInternet(string path)
    {
        if (!OperatingSystem.IsWindows()) return false;
        string file = FileLayout.Long(path);
        if (!File.Exists(file)) return false;
        try
        {
            File.WriteAllText(file + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n", new UTF8Encoding(false));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // FAT/exFAT and some network shares cannot store alternate data streams.
            return false;
        }
    }
}
