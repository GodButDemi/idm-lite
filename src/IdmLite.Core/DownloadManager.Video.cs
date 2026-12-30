using System.Security.Cryptography;

namespace IdmLite.Core;

public sealed partial class DownloadManager
{
    public Guid AddVideo(string url, string? title = null) => AddVideoJob(url, title, false, null);

    public Guid? QueueVideo(string url, string? title, int? minimumHeight)
    {
        if (_video is not IQueuedVideoProvider provider || !provider.CanQueue(url, minimumHeight)) return null;
        return AddVideoJob(url, title, true, minimumHeight);
    }

    private Guid AddVideoJob(string url, string? title, bool queued, int? minimumHeight)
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
                { IsVideo = true, Category = Category.Video, QueuedVideo = queued, MinimumHeight = minimumHeight };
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
            job.Info = job.Info with { TotalBytes = null, Error = null, Sha256 = null,
                Media = null, BrowserError = null, ElapsedSeconds = null };
            job.ResetMeter();
            _store.Save(job, true);
        }

        void Report(VideoProgress progress)
        {
            var (bytes, total, _, _) = progress;
            if (bytes < 0) return;
            lock (_gate)
            {
                bool nextStream = bytes < part.Offset;
                part.Offset = bytes;
                if (nextStream) job.ResetMeter(restartTimer: false);
                job.VideoSample(progress);
                job.Info = job.Info with { TotalBytes = total >= bytes && total > 0 ? total : null };
            }
        }
        async ValueTask Charge(int bytes)
        {
            while (bytes > 0)
                bytes -= await BandwidthLimiter.AcquireAsync(_global, job.Limiter, bytes, token).ConfigureAwait(false);
        }
        VideoResult result;
        if (job.Info.QueuedVideo)
        {
            if (provider is not IQueuedVideoProvider queued || !queued.CanQueue(job.Info.Url, job.Info.MinimumHeight))
                throw new VideoQueueException("Video yardımcısı hazır değil. Eklenti kurulumunu yenileyin.");
            result = queued is ISharedVideoBandwidth shared
                ? await shared.FetchMeteredAsync(job.Info.Url, job.Info.MinimumHeight, work, Charge, Report, token)
                : await queued.FetchQueuedAsync(job.Info.Url, job.Info.MinimumHeight, work, limit, Report, token);
            if (result.Details is not { Width: > 0, Height: > 0, Channels: > 0, Duration: > 0 } media ||
                media.Height < job.Info.MinimumHeight || string.IsNullOrWhiteSpace(media.Audio) ||
                string.IsNullOrWhiteSpace(media.Video))
                throw new VideoQueueException("İstenen kalitede görüntü ve ses doğrulanamadı.");
        }
        else
            result = await provider.FetchAsync(job.Info.Url, work, limit,
                (bytes, total) => Report(new VideoProgress(bytes, total)), token);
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
        if (stream.Length == 0) throw new VideoQueueException("Video dosyası boş.");
        if (!title.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) title += extension;
        string name = FileLayout.Sanitize(title);
        lock (_gate)
        {
            job.Parts = [new Segment(0, 0, stream.Length - 1, stream.Length)];
            job.Info = WithTarget(job, name, "video/" + extension[1..]) with
                { Status = DownloadStatus.Merging, TotalBytes = stream.Length, Media = result.Details,
                  ElapsedSeconds = job.ElapsedSeconds };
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
        if (File.GetAttributes(job.PartDirectory).HasFlag(FileAttributes.ReparsePoint) ||
            File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Video geçici klasörü bir bağlantı olamaz.");
        if (job.Info.QueuedVideo)
        {
            CleanMedia(Path.Combine(directory, "transfer-0"));
            CleanMedia(Path.Combine(directory, "transfer-1"));
        }
        CleanMedia(directory);
    }

    private static void CleanMedia(string directory)
    {
        if (!Directory.Exists(directory)) return;
        if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Video geçici klasörü bir bağlantı olamaz.");
        foreach (string path in Directory.EnumerateFiles(directory, "media.*")) File.Delete(path);
        if (!Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory);
    }
}
