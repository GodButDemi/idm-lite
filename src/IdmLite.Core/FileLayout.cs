using System.Buffers;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace IdmLite.Core;

internal static class FileLayout
{
    internal const int MiB = 1024 * 1024;

    public static Segment[] Plan(long? bytes, bool ranges, int connections)
    {
        if (!ranges || bytes is null or <= MiB) return [new(0, 0, bytes - 1)];
        int count = (int)Math.Min(Math.Clamp(connections, 1, 32), bytes.Value / MiB);
        long length = bytes.Value / count;
        return Enumerable.Range(0, count)
            .Select(i => new Segment(i, length * i, i == count - 1 ? bytes - 1 : length * (i + 1) - 1))
            .ToArray();
    }

    public static string Long(string path)
    {
        if (!OperatingSystem.IsWindows() || path.StartsWith(@"\\?\", StringComparison.Ordinal)) return path;
        path = Path.GetFullPath(path);
        return path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path[2..] : @"\\?\" + path;
    }

    public static string Name(Uri uri, ContentDispositionHeaderValue? disposition = null, string? contentType = null)
    {
        if (DispositionName(disposition) is { } explicitName) return explicitName;

        var segment = LeafName(Uri.UnescapeDataString(uri.Segments[^1]));
        var extension = ExtensionFor(contentType);
        if (extension == null) return segment ?? "download.bin";
        if (segment == null) return "download" + extension;
        if (segment.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) return segment;
        return Sanitize(Path.ChangeExtension(segment, extension));
    }

    // .NET decodes the charset and percent escapes of filename* before exposing FileNameStar.
    internal static string? DispositionName(ContentDispositionHeaderValue? disposition)
        => LeafName(disposition?.FileNameStar) ?? LeafName(disposition?.FileName);

    private static string? LeafName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        value = value.Trim().Trim('"');
        // Treat both path separators alike on every platform, including after URL decoding.
        value = value[(value.LastIndexOfAny(['/', '\\']) + 1)..].Trim().TrimEnd(' ', '.');
        if (value.Length == 0 || value.Contains('\uFFFD')) return null;
        var name = Sanitize(value);
        var extension = Path.GetExtension(name).Split(';', 2)[0].ToLowerInvariant();
        return extension is ".php" or ".php3" or ".php4" or ".php5" or ".php7" or ".php8" or ".phtml"
            or ".asp" or ".aspx" or ".ashx" or ".asmx" or ".jsp" or ".jspx" or ".cfm" or ".cgi"
            or ".fcgi" or ".pl" or ".do" or ".action" ? null : name;
    }

    private static string? ExtensionFor(string? type) => type?.Split(';', 2)[0].Trim().ToLowerInvariant() switch
    {
        "application/x-msdownload" or "application/x-msdos-program" or "application/x-ms-dos-executable"
            or "application/vnd.microsoft.portable-executable" or "application/x-executable" => ".exe",
        "application/x-msi" or "application/x-ms-installer" => ".msi",
        "application/vnd.android.package-archive" => ".apk",
        "application/zip" or "application/x-zip-compressed" or "application/x-zip" => ".zip",
        "application/vnd.rar" or "application/x-rar-compressed" => ".rar",
        "application/x-7z-compressed" => ".7z",
        "application/gzip" or "application/x-gzip" => ".gz",
        "application/x-tar" => ".tar",
        "application/x-iso9660-image" => ".iso",
        "application/pdf" => ".pdf",
        "application/epub+zip" => ".epub",
        "application/msword" => ".doc",
        "application/vnd.ms-excel" => ".xls",
        "application/vnd.ms-powerpoint" => ".ppt",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => ".docx",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => ".xlsx",
        "application/vnd.openxmlformats-officedocument.presentationml.presentation" => ".pptx",
        "text/plain" => ".txt",
        "text/csv" => ".csv",
        "text/html" => ".html",
        "application/json" => ".json",
        "application/xml" or "text/xml" => ".xml",
        "image/jpeg" => ".jpg",
        "image/png" => ".png",
        "image/gif" => ".gif",
        "image/webp" => ".webp",
        "audio/mpeg" => ".mp3",
        "audio/mp4" => ".m4a",
        "audio/ogg" => ".ogg",
        "audio/flac" => ".flac",
        "audio/wav" or "audio/x-wav" => ".wav",
        "video/mp4" => ".mp4",
        "video/webm" => ".webm",
        "video/x-matroska" => ".mkv",
        "video/quicktime" => ".mov",
        _ => null // Generic binary responses should retain a usable URL filename.
    };

    internal static string Sanitize(string name)
    {
        name = new string(name.Select(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c)
            || c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069' ? '_' : c).ToArray())
            .Trim().TrimEnd(' ', '.');
        if (name.Length == 0) name = "download";
        var stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        if (stem is "AUX" or "CON" or "PRN" or "NUL" or "CONIN$" or "CONOUT$" ||
            (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) &&
             "123456789¹²³".Contains(stem[3]))) name = "_" + name;
        if (name.Length > 220)
        {
            var extension = Path.GetExtension(name);
            if (extension.Length > 32) extension = "";
            name = name[..(220 - extension.Length)].TrimEnd(' ', '.');
            if (name.Length == 0) name = "download";
            if (char.IsHighSurrogate(name[^1])) name = name[..^1];
            name += extension;
        }
        return name;
    }

    public static Category Classify(string name, string? contentType) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".mp4" or ".webm" or ".mkv" or ".mov" or ".avi" or ".wmv" or ".m4v" or ".flv" => Category.Video,
        ".mp3" or ".wav" or ".m4a" or ".flac" or ".aac" or ".ogg" or ".opus" or ".wma" => Category.Music,
        ".pdf" or ".doc" or ".docx" or ".xls" or ".xlsx" or ".ppt" or ".pptx" or ".odt" or ".rtf"
            or ".txt" or ".csv" or ".epub" => Category.Document,
        ".exe" or ".msi" or ".msix" or ".appx" or ".msixbundle" or ".apk" => Category.Program,
        _ => contentType?.ToLowerInvariant() switch
        {
            string t when t.StartsWith("video/") => Category.Video,
            string t when t.StartsWith("audio/") => Category.Music,
            string t when t.StartsWith("text/") || t.Contains("officedocument") => Category.Document,
            "application/pdf" or "application/msword" => Category.Document,
            "application/x-msdownload" or "application/x-msdos-program" => Category.Program,
            _ => Category.Other
        }
    };

    private static string CategoryDirectory(string root, Category category) =>
        Path.Combine(root, category switch
        {
            Category.Video => "Video", Category.Music => "Müzik", Category.Document => "Belge",
            Category.Program => "Program", _ => "Diğer"
        });

    public static void DeleteTarget(JobInfo info)
    {
        if (string.IsNullOrEmpty(info.TargetPath)) return;
        string expected = Path.Combine(CategoryDirectory(info.Root, info.Category), info.FileName);
        if (Path.GetFileName(info.FileName) != info.FileName || info.FileName is "" or "." or ".." ||
            !string.Equals(expected, info.TargetPath, StringComparison.OrdinalIgnoreCase))
            throw new IOException($"Geçersiz dosya yolu: {info.TargetPath}");
        try { File.Delete(Long(expected)); }
        catch (DirectoryNotFoundException) { } // The target has already been removed.
    }

    public static string Target(string root, Category category, string fileName, Func<string,bool> reserved)
    {
        string directory = CategoryDirectory(root, category);
        for (int i = 0; ; i++)
        {
            var name = i == 0 ? fileName : $"{Path.GetFileNameWithoutExtension(fileName)} ({i}){Path.GetExtension(fileName)}";
            string path = Path.Combine(directory, name);
            if (!reserved(path) && !File.Exists(Long(path)) && !Directory.Exists(Long(path))) return path;
        }
    }

    public static void CheckSpace(string root, long needed)
    {
        var drive = Path.GetPathRoot(root);
        if (drive is null || !OperatingSystem.IsWindows() || drive.StartsWith(@"\\", StringComparison.Ordinal)) return;
        var info = new DriveInfo(drive);
        if (info.IsReady && info.AvailableFreeSpace < needed)
            throw new IOException($"Yetersiz disk alanı ({needed / MiB:N0} MB).");
    }

    // Never recursively delete an arbitrary directory. Only known, per-job files are ours.
    public static void Clean(Job job)
    {
        if (!Directory.Exists(job.PartDirectory)) return;
        File.Delete(job.MergePath);
        for (int i = 0; i < 32; i++) File.Delete(Path.Combine(job.PartDirectory, $"{i:D2}.part"));
        if (!Directory.EnumerateFileSystemEntries(job.PartDirectory).Any()) Directory.Delete(job.PartDirectory);
    }

    public static void Reconcile(Job job)
    {
        if (File.Exists(job.MergePath)) File.Delete(job.MergePath);
        foreach (var part in job.Parts)
        {
            var file = new FileInfo(job.PartPath(part));
            long written = file.Exists ? file.Length : 0;
            if (!job.Info.Ranges || written > part.Length)
            {
                if (file.Exists) file.Delete();
                written = 0;
            }
            // A process can exit between the append and its SQLite checkpoint.
            if (part.Offset != written) part.Offset = written;
        }
    }

    public static async Task<string> MergeAsync(Job job, CancellationToken token)
    {
        CheckSpace(job.Info.Root, job.Received);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(256 * 1024);
        try
        {
            await using var output = new FileStream(job.MergePath, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
            foreach (var part in job.Parts)
            {
                token.ThrowIfCancellationRequested();
                await using var input = new FileStream(job.PartPath(part), FileMode.Open, FileAccess.Read,
                    FileShare.Read, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
                if (input.Length != (part.Length ?? part.Offset))
                    throw new InvalidDataException($"Parça {part.Index + 1} boyutu tutarsız.");
                int read;
                while ((read = await input.ReadAsync(buffer, token)) != 0)
                {
                    hash.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), token);
                }
            }
            if (job.Info.TotalBytes is long total && output.Length != total)
                throw new InvalidDataException("Dosya boyutu sunucu bilgisiyle uyuşmuyor.");
            output.Flush(true);
            return Convert.ToHexString(hash.GetHashAndReset());
        }
        finally { ArrayPool<byte>.Shared.Return(buffer); }
    }
}
