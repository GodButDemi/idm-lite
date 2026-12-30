using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IdmLite.Browser;
using IdmLite.Core;

namespace IdmLite.App;

// Keep engine access on the desktop side. A list reply never carries URLs, paths or request headers.
internal sealed class BrowserTransfers(DownloadManager manager)
{
    private readonly SemaphoreSlim _actions = new(1, 1);

    internal async Task<BrowserReply> HandleAsync(BrowserMessage request)
    {
        BrowserReply Reject() => new(false, true, request.RequestId);
        if (request.Type == "list")
        {
            var rows = manager.GetAll().Where(item => !item.HiddenFromList &&
                    (request.Id is null || request.Id == item.Id))
                .OrderByDescending(item => item.CreatedAt).Take(50).Select(item => new BrowserDownload(
                    item.Id, item.FileName, item.Status.ToString().ToLowerInvariant(),
                    item.Status == DownloadStatus.Completed ? 100 : item.TotalBytes is > 0
                        ? Math.Clamp(100d * item.DownloadedBytes / item.TotalBytes.Value, 0, 100) : 0,
                    (long)item.BytesPerSecond, item.TotalBytes)
                {
                    IsVideo = item.IsVideo, DownloadedBytes = item.DownloadedBytes, ElapsedSeconds = item.ElapsedSeconds,
                    EtaSeconds = item.EtaSeconds, Error = item.BrowserError,
                    Sha256 = item.Status == DownloadStatus.Completed ? item.Sha256 : null,
                    Width = item.Media?.Width, Height = item.Media?.Height,
                    Audio = item.Media?.Audio, Video = item.Media?.Video,
                    Duration = item.Media?.Duration, Channels = item.Media?.Channels
                }).ToArray();
            return new(true, true, request.RequestId, rows);
        }
        if (request.Type == "queueVideo" && request.Url != null)
        {
            var jobId = manager.QueueVideo(request.Url, request.SuggestedFilename, request.Height);
            return jobId == null ? Reject() with { Error = "unsupported" }
                : new BrowserReply(true, true, request.RequestId) { Id = jobId };
        }
        if (request.Type != "action" || request.Id is not Guid id ||
            !await _actions.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false)) return Reject();

        try
        {
            var item = manager.GetAll().FirstOrDefault(row => row.Id == id && !row.HiddenFromList);
            if (item == null) return Reject();
            switch (request.Action)
            {
                case "pause" when item.Status is DownloadStatus.Queued or DownloadStatus.Probing or
                    DownloadStatus.Scheduled or DownloadStatus.Downloading or DownloadStatus.Merging:
                    await manager.PauseAsync(id).ConfigureAwait(false);
                    break;
                case "resume" when item.Status is DownloadStatus.Paused or DownloadStatus.Cancelled or
                    DownloadStatus.Failed or DownloadStatus.Scheduled:
                    manager.Resume(id);
                    break;
                case "cancel" when item.Status is not (DownloadStatus.Completed or DownloadStatus.Cancelled):
                    await manager.CancelAsync(id).ConfigureAwait(false);
                    break;
                case "remove":
                    // Match the desktop's "Remove from list". Do not delete the target or erase history.
                    await manager.RemoveFromListAsync([id]).ConfigureAwait(false);
                    break;
                default: return Reject();
            }
            return new(true, true, request.RequestId);
        }
        finally { _actions.Release(); }
    }
}
