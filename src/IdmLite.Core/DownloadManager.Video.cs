using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace IdmLite.Core;

public sealed partial class DownloadManager
{
    internal VideoTools Tools { get; init; } = VideoTools.Default;

    public Guid AddVideo(string url, string? title = null)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            uri.UserInfo.Length != 0 || uri.AbsoluteUri.Length > 4096)
            throw new ArgumentException("Video için geçerli bir HTTP veya HTTPS adresi gerekli.");
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closing, this);
            var info = new JobInfo(Guid.NewGuid(), uri.AbsoluteUri, _settings.DownloadDirectory,
                _settings.UserAgent, null, 0, null, DateTimeOffset.UtcNow,
                FileLayout.Sanitize(string.IsNullOrWhiteSpace(title) ? uri.Host : title))
                { IsVideo = true, Category = Category.Video };
            var job = new Job(info, []);
            _store.Save(job);
            _jobs.Add(info.Id, job);
            return info.Id;
        }
    }

    private async Task<string> RunVideoAsync(Job job, CancellationToken token)
    {
        await Tools.VerifyAsync(token);
        FileLayout.Clean(job);
        FileLayout.CheckSpace(job.Info.Root, 8 * FileLayout.MiB);
        string work = VideoFiles.DirectoryFor(job);
        Directory.CreateDirectory(work);
        var part = new Segment(0, 0, null) { State = ConnectionState.Downloading };
        int limit;
        lock (_gate)
        {
            limit = new[] { job.Info.LimitKBps, _settings.GlobalLimitKBps }.Where(n => n > 0).DefaultIfEmpty().Min();
            job.Parts = [part];
            job.Info = job.Info with { TotalBytes = null, Error = null, Sha256 = null };
            job.ResetMeter();
            _store.Save(job, true);
        }

        string title = job.Info.FileName;
        var start = VideoFiles.Command(Tools, work, job.Info.Url, limit);
        int code = await VideoFiles.ExecuteAsync(start, line =>
        {
            if (line.StartsWith("idm-title:", StringComparison.Ordinal) && line.Length > 10)
                title = FileLayout.Sanitize(line[10..]);
            if (!line.StartsWith("idm-bytes:", StringComparison.Ordinal)) return;
            string[] values = line[10..].Split('|');
            if (values.Length != 3 || !long.TryParse(values[0], out var bytes) || bytes < 0) return;
            if (!long.TryParse(values[1], out long total)) long.TryParse(values[2], out total);
            lock (_gate)
            {
                if (bytes < part.Offset) job.ResetMeter();
                part.Offset = bytes;
                job.Info = job.Info with { TotalBytes = total >= bytes && total > 0 ? total : null };
            }
        }, token);
        if (code != 0)
            throw new IOException("Video alınamadı. Kaynak erişim, oturum veya farklı bir biçim gerektirebilir. " +
                                  "Herkese açık tek bir video bağlantısı deneyin.");

        string output = Directory.EnumerateFiles(work, "media.*").SingleOrDefault(VideoFiles.IsOutput)
            ?? throw new IOException("İndirilebilir video bulunamadı. Canlı yayınlar ve korumalı içerikler desteklenmez.");
        string extension = Path.GetExtension(output);
        bool hasVideo = false;
        var probe = VideoFiles.ProcessInfo(Tools.FilePath("ffprobe.exe"), work,
            "-v", "error", "-protocol_whitelist", "file,pipe", "-select_streams", "V:0",
            "-show_entries", "stream=height", "-of", "csv=p=0", Path.GetFileName(output));
        if (await VideoFiles.ExecuteAsync(probe, line =>
            hasVideo |= int.TryParse(line, out int height) && height > 0, token) != 0 || !hasVideo)
            throw new IOException("Dosyada oynatılabilir bir video akışı bulunamadı.");

        token.ThrowIfCancellationRequested();
        File.Move(output, job.PayloadPath);
        await using var stream = File.OpenRead(job.PayloadPath);
        if (!title.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) title += extension;
        string name = FileLayout.Sanitize(title);
        lock (_gate)
        {
            job.Parts = [new Segment(0, 0, stream.Length - 1, stream.Length)];
            job.Info = WithTarget(job, name, "video/" + extension[1..]) with
                { Status = DownloadStatus.Merging, TotalBytes = stream.Length };
            Directory.CreateDirectory(FileLayout.Long(Path.GetDirectoryName(job.Info.TargetPath)!));
            _store.Save(job, true);
        }
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, token));
    }
}

internal static class VideoFiles
{
    internal static string DirectoryFor(Job job) => Path.Combine(job.PartDirectory, "clip");

    internal static void Clean(Job job)
    {
        string directory = DirectoryFor(job);
        if (!Directory.Exists(directory)) return;
        if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Video geçici klasörü bir bağlantı olamaz.");
        foreach (string path in Directory.EnumerateFiles(directory, "media.*")) File.Delete(path);
        if (!Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory);
    }

    internal static bool IsOutput(string path) =>
        Path.GetFileNameWithoutExtension(path) == "media" &&
        Path.GetExtension(path).ToLowerInvariant() is ".mp4" or ".mkv" or ".webm" or ".mov" or ".m4v" or ".flv" or ".avi" or ".ts";

    internal static ProcessStartInfo Command(VideoTools tools, string work, string url, int limit)
    {
        var start = ProcessInfo(tools.FilePath("yt-dlp.exe"), work,
            "--ignore-config", "--no-plugin-dirs", "--no-remote-components", "--no-cache-dir",
            "--js-runtimes", "deno:" + tools.FilePath("deno.exe"), "--ffmpeg-location", tools.Root,
            "--no-playlist", "--playlist-items", "1", "--match-filter", "!is_live",
            "--format", "bv*+ba/b", "--format-sort", "res,fps,br", "--merge-output-format", "mkv",
            "--abort-on-unavailable-fragments", "--output", "media.%(ext)s",
            "--encoding", "utf-8", "--no-simulate", "--newline", "--progress", "--quiet",
            "--print", "before_dl:idm-title:%(title)s",
            "--progress-template", "download:idm-bytes:%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s");
        if (limit > 0)
        {
            start.ArgumentList.Add("--limit-rate");
            start.ArgumentList.Add((limit * 1024L).ToString(CultureInfo.InvariantCulture));
        }
        start.ArgumentList.Add("--");
        start.ArgumentList.Add(url);
        return start;
    }

    internal static ProcessStartInfo ProcessInfo(string file, string work, params string[] args)
    {
        var start = new ProcessStartInfo(file)
        {
            WorkingDirectory = work, UseShellExecute = false, CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8, RedirectStandardOutput = true,
            RedirectStandardInput = true, RedirectStandardError = true
        };
        foreach (string arg in args) start.ArgumentList.Add(arg);
        return start;
    }

    internal static async Task<int> ExecuteAsync(ProcessStartInfo start, Action<string> read, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var process = new Process { StartInfo = start };
        try { process.Start(); }
        catch (Win32Exception e)
        {
            throw new IOException("Video aracı başlatılamadı. Windows erişimi engellemiş olabilir. " +
                $"({Path.GetFileName(start.FileName)}, {e.NativeErrorCode})", e);
        }
        process.StandardInput.Close();
        // Do not persist third-party diagnostics that may contain signed media URLs.
        var errors = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
        try
        {
            while (await process.StandardOutput.ReadLineAsync(token) is { } line) read(line);
            await process.WaitForExitAsync(token);
            return process.ExitCode;
        }
        finally
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            await process.WaitForExitAsync();
            await errors;
        }
    }
}
