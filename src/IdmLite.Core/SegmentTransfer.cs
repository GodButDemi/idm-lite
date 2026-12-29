using System.Buffers;
using System.Diagnostics;
using System.Runtime.ExceptionServices;

namespace IdmLite.Core;

internal sealed class SegmentTransfer(StateStore store, BandwidthLimiter global)
{
    public async Task FetchAsync(Job job, HttpSession session, CancellationToken token)
    {
        var info = job.Info;
        Directory.CreateDirectory(job.PartDirectory);
        if (info.TotalBytes is long size)
            FileLayout.CheckSpace(info.Root, checked(size + (size - job.Received)));

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        Exception? firstError = null;
        async Task FetchOne(Segment part)
        {
            try
            {
                if (part.Offset == part.Length && File.Exists(job.PartPath(part))) return;
                part.State = ConnectionState.Waiting;
                await session.RetryAsync(async denials =>
                {
                    part.State = ConnectionState.Connecting;
                    // A non-range stream has to be restarted in its entirety after disconnect.
                    if (!info.Ranges && part.Offset > 0)
                    {
                        File.Delete(job.PartPath(part));
                        part.Offset = 0;
                        store.Checkpoint(info.Id, part);
                    }
                    using var response = await session.GetAsync(info, part, denials, stop.Token);
                    part.State = ConnectionState.Downloading;
                    await using var input = await HttpSession.OpenBodyAsync(response.Content, stop.Token);
                    await AppendAsync(job, part, input, HttpSession.DecodedLength(response.Content.Headers), stop.Token);
                    return true;
                }, stop.Token, () => part.State = ConnectionState.Retrying);
                part.State = ConnectionState.Completed;
            }
            catch (Exception ex)
            {
                if (Interlocked.CompareExchange(ref firstError, ex, null) == null)
                    await stop.CancelAsync();
            }
        }

        await Task.WhenAll(job.Parts.Select(FetchOne));
        token.ThrowIfCancellationRequested();
        if (firstError != null) ExceptionDispatchInfo.Capture(firstError).Throw();
    }

    private async Task AppendAsync(Job job, Segment part, Stream input, long? responseLength, CancellationToken token)
    {
        await using var file = new FileStream(job.PartPath(part), FileMode.Append, FileAccess.Write,
            FileShare.Read, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (file.Length != part.Offset) throw new IOException("Parça diskte değiştirildi.");
        long? expected = part.Length ?? responseLength;
        if (part.Length == null && expected.HasValue)
            FileLayout.CheckSpace(job.Info.Root, checked(expected.Value * 2));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        long saved = part.Offset;
        long tick = Stopwatch.GetTimestamp();
        try
        {
            async Task VerifyEndAsync()
            {
                // Don't checkpoint a complete segment until the chunked response really ends.
                timeout.CancelAfter(TimeSpan.FromSeconds(30));
                if (await input.ReadAsync(new byte[1], timeout.Token) != 0)
                    throw new InvalidDataException("GET verisi beklenenden uzun.");
            }
            if (expected == 0 && responseLength == null) await VerifyEndAsync();
            while (expected is null || part.Offset < expected)
            {
                int maximum = (int)Math.Min(buffer.Length, expected - part.Offset ?? buffer.Length);
                int granted = await BandwidthLimiter.AcquireAsync(global, job.Limiter, maximum, token);
                int read;
                try
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(30));
                    read = await input.ReadAsync(buffer.AsMemory(0, granted), timeout.Token);
                    if (responseLength == null && expected == part.Offset + read) await VerifyEndAsync();
                    timeout.CancelAfter(Timeout.Infinite);
                }
                catch (IOException ex)
                {
                    throw new HttpRequestException("Veri bağlantısı kesildi.", ex);
                }
                BandwidthLimiter.Refund(global, job.Limiter, granted - read);
                if (read == 0)
                {
                    if (expected is not null) throw new HttpRequestException("Beklenmeyen veri sonu.");
                    break;
                }
                // Once a block has arrived, finish appending before honoring pause/cancel.
                await file.WriteAsync(buffer.AsMemory(0, read), CancellationToken.None);
                part.Offset += read;
                if (part.Offset - saved >= FileLayout.MiB || Stopwatch.GetElapsedTime(tick).TotalSeconds >= 1)
                {
                    if (expected is null) FileLayout.CheckSpace(job.Info.Root, part.Offset);
                    file.Flush(true);
                    store.Checkpoint(job.Info.Id, part);
                    saved = part.Offset;
                    tick = Stopwatch.GetTimestamp();
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
            file.Flush(true);
            store.Checkpoint(job.Info.Id, part);
        }
    }
}
