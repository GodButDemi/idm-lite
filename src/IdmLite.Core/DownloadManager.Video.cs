using System.Security.Cryptography;

namespace IdmLite.Core;

public sealed partial class DownloadManager
{
    public Guid AddVideo(string url, string? title = null)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            uri.UserInfo.Length != 0 || uri.AbsoluteUri.Length > 4096)
            throw new ArgumentException("Video için geçerli bir HTTP veya HTTPS adresi gerekli.");
        if (_video == null) throw new InvalidOperationException("Video bileşeni kullanılamıyor.");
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
        var provider = _video ?? throw new IOException("Video bileşeni kullanılamıyor. URL indirmeleri kullanılabilir.");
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

        var result = await provider.FetchAsync(job.Info.Url, work, limit, (bytes, total) =>
        {
            if (bytes < 0) return;
            lock (_gate)
            {
                bool nextStream = bytes < part.Offset;
                part.Offset = bytes;
                if (nextStream) job.ResetMeter();
                job.Info = job.Info with { TotalBytes = total >= bytes && total > 0 ? total : null };
            }
        }, token);
        token.ThrowIfCancellationRequested();
        if (Path.GetFileName(result.FileName) != result.FileName || !VideoResult.IsVideoFile(result.FileName))
            throw new IOException("Video çıktısının dosya adı geçersiz.");
        string output = Path.Combine(work, result.FileName);
        if (File.GetAttributes(output).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Video çıktısı bir bağlantı olamaz.");
        string extension = Path.GetExtension(result.FileName);
        string title = string.IsNullOrWhiteSpace(result.Title) ? job.Info.FileName : FileLayout.Sanitize(result.Title);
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
}
