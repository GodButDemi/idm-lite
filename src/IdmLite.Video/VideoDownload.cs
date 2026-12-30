using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using IdmLite.Core;

namespace IdmLite.Video;

public sealed partial class VideoTools
{
    public async Task<VideoResult> FetchAsync(string url, string directory, int limitKBps,
        Action<long, long?> progress, CancellationToken token)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            uri.UserInfo.Length != 0 || uri.AbsoluteUri.Length > 4096)
            throw new ArgumentException("Geçersiz video adresi.", nameof(url));
        await VerifyAsync(token);
        string? title = null;
        var start = Command(directory, uri.AbsoluteUri, limitKBps);
        int code = await ExecuteAsync(start, line =>
        {
            if (line.StartsWith("idm-title:", StringComparison.Ordinal) && line.Length > 10)
                title = line[10..];
            if (!line.StartsWith("idm-bytes:", StringComparison.Ordinal)) return;
            string[] values = line[10..].Split('|');
            if (values.Length != 3 || !long.TryParse(values[0], out var bytes) || bytes < 0) return;
            if (!long.TryParse(values[1], out long total)) long.TryParse(values[2], out total);
            progress(bytes, total > 0 ? total : null);
        }, token);
        if (code != 0)
            throw new IOException("Video alınamadı. Kaynak erişim, oturum veya farklı bir biçim gerektirebilir. " +
                                  "Herkese açık tek bir video bağlantısı deneyin.");

        string output = Directory.EnumerateFiles(directory, "media.*").SingleOrDefault(VideoResult.IsVideoFile)
            ?? throw new IOException("İndirilebilir video bulunamadı. Canlı yayınlar ve korumalı içerikler desteklenmez.");
        bool hasVideo = false;
        var probe = ProcessInfo(FilePath("ffprobe.exe"), directory,
            "-v", "error", "-protocol_whitelist", "file,pipe", "-select_streams", "V:0",
            "-show_entries", "stream=height", "-of", "csv=p=0", Path.GetFileName(output));
        if (await ExecuteAsync(probe, line =>
            hasVideo |= int.TryParse(line, out int height) && height > 0, token) != 0 || !hasVideo)
            throw new IOException("Dosyada oynatılabilir bir video akışı bulunamadı.");

        return new VideoResult(Path.GetFileName(output), title);
    }

    internal ProcessStartInfo Command(string work, string url, int limit)
    {
        var start = ProcessInfo(FilePath("yt-dlp.exe"), work,
            "--ignore-config", "--no-plugin-dirs", "--no-remote-components", "--no-cache-dir",
            "--js-runtimes", "deno:" + FilePath("deno.exe"), "--ffmpeg-location", Root,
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
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8, RedirectStandardOutput = true,
            RedirectStandardInput = true, RedirectStandardError = true
        };
        foreach (string arg in args) start.ArgumentList.Add(arg);
        return start;
    }

    internal static async Task<int> ExecuteAsync(ProcessStartInfo start, Action<string> read, CancellationToken token,
        string? input = null, Func<int, ValueTask>? charge = null)
    {
        token.ThrowIfCancellationRequested();
        using var process = new Process { StartInfo = start };
        try { process.Start(); }
        catch (Win32Exception e)
        {
            throw new IOException("Video aracı başlatılamadı. Windows erişimi engellemiş olabilir. " +
                $"({Path.GetFileName(start.FileName)}, {e.NativeErrorCode})", e);
        }
        // Do not persist third-party diagnostics that may contain signed media URLs.
        var errors = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
        try
        {
            if (input != null) await process.StandardInput.WriteLineAsync(input.AsMemory(), token);
            if (charge == null) process.StandardInput.Close();
            while (await process.StandardOutput.ReadLineAsync(token) is { } line)
            {
                // The isolated queue helper waits here before downloading another block.
                // A single shared bucket accounts for all files and videos, including
                // changes made to global and per-job limits while a transfer is active.
                if (charge != null && line.StartsWith("debit:", StringComparison.Ordinal))
                {
                    if (line.Length > 14 || !int.TryParse(line.AsSpan(6), NumberStyles.None,
                        CultureInfo.InvariantCulture, out int bytes) || bytes is <= 0 or > 1048576)
                        throw new VideoQueueException("Video aracının hız denetimi geçersiz.");
                    await charge(bytes);
                    await process.StandardInput.WriteLineAsync("ok".AsMemory(), token);
                }
                else read(line);
            }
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
