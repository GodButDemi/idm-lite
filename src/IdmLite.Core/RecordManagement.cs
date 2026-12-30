namespace IdmLite.Core;

public sealed partial class DownloadManager
{
    public Task RemoveFromListAsync(IEnumerable<Guid> ids) =>
        RemoveAsync(ids.ToHashSet(), keepHistory: true, deleteFiles: false);

    public Task RemoveFromHistoryAsync(IEnumerable<Guid> ids, bool deleteFiles = false) =>
        RemoveAsync(ids.ToHashSet(), keepHistory: false, deleteFiles);

    // Only paths that were visible in the confirmation dialog are eligible for deletion.
    public Task RemoveFromHistoryAsync(IEnumerable<Guid> ids, IEnumerable<string> confirmedPaths) =>
        RemoveAsync(ids.ToHashSet(), keepHistory: false, deleteFiles: true,
            confirmedPaths.ToHashSet(StringComparer.OrdinalIgnoreCase));

    public Task ClearHistoryAsync(bool deleteFiles = false) =>
        RemoveAsync(null, keepHistory: false, deleteFiles);

    private Task RemoveAsync(HashSet<Guid>? ids, bool keepHistory, bool deleteFiles,
        HashSet<string>? confirmedPaths = null)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closing, this);
            var selected = _jobs.Values.Where(j => j.Removal == null &&
                (ids == null || ids.Contains(j.Info.Id)) &&
                (keepHistory ? !j.Info.HiddenFromList : HistoryRules.Includes(j.Info.Status, j.Info.Retried)))
                .ToArray();
            if (selected.Length == 0) return Task.CompletedTask;

            // A cancelled download's old target can have been reused by another job.
            var reserved = deleteFiles
                ? _jobs.Values.Except(selected).Select(j => j.Info.TargetPath).ToHashSet(StringComparer.OrdinalIgnoreCase)
                : null;
            var running = selected.Select(j => j.Run).OfType<Task>().ToArray();
            foreach (var job in selected)
            {
                if (job.Run == null) StopSession(job);
                else
                {
                    job.CancelRequested = true;
                    job.Stop!.Cancel();
                }
            }

            // Reserve the selection until streams, filesystem work and the database transaction finish.
            var removal = Task.Run(async () =>
            {
                try
                {
                    await Task.WhenAll(running).ConfigureAwait(false);
                    foreach (var job in selected)
                    {
                        FileLayout.Clean(job);
                        if (reserved != null && !reserved.Contains(job.Info.TargetPath) &&
                            (confirmedPaths == null || confirmedPaths.Contains(job.Info.TargetPath)))
                            FileLayout.DeleteTarget(job.Info);
                    }

                    lock (_gate)
                    {
                        var records = selected.Select(j => keepHistory ? Archive(j.Info) : j.Info).ToArray();
                        _store.ApplyRemoval(records, keepHistory);
                        foreach (var record in records)
                        {
                            if (!keepHistory)
                            {
                                _jobs.Remove(record.Id);
                                continue;
                            }
                            var job = _jobs[record.Id];
                            job.Info = record;
                            if (record.Status != DownloadStatus.Cancelled) continue;
                            job.SessionCookie = null;
                            foreach (var part in job.Parts) part.Offset = 0;
                        }
                    }
                }
                finally
                {
                    lock (_gate)
                        foreach (var job in selected) job.Removal = null;
                }
            });
            foreach (var job in selected) job.Removal = removal;
            return removal;
        }
    }

    private static JobInfo Archive(JobInfo info)
    {
        var archived = info with { HiddenFromList = true, Retried = false, StartAt = null };
        if (info.Status is DownloadStatus.Completed or DownloadStatus.Failed) return archived;
        return archived with
        {
            Status = DownloadStatus.Cancelled, Error = null, Sha256 = null, ProtectedCookie = null,
            NeedsAuthorization = false
        };
    }
}
