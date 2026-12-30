using System.Buffers;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Microsoft.Win32.SafeHandles;

namespace IdmLite.Core;

internal sealed class SegmentTransfer(StateStore store, BandwidthLimiter global)
{
    public async Task FetchAsync(Job job, HttpSession session, CancellationToken token)
    {
        var info = job.Info;
        Directory.CreateDirectory(job.PartDirectory);
        using var file = File.OpenHandle(job.PayloadPath, FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.Read, FileOptions.Asynchronous | FileOptions.RandomAccess);
        long allocated = RandomAccess.GetLength(file);
        if (job.Parts.Any(p => p.Offset > 0 && p.Start + p.Offset > allocated))
            throw new IOException("Geçici dosya indirme başlamadan değiştirildi. Yeniden deneyin.");
        if (info.TotalBytes is long size && size > allocated)
            FileLayout.CheckSpace(info.Root, size - allocated);
        RandomAccess.SetLength(file, info.TotalBytes ?? 0);
        if (info.Ranges) await ImportLegacyPartsAsync(job, file, token);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        Exception? firstError = null;
        async Task FetchOne(Segment part)
        {
            try
            {
                if (part.Offset > 0 && part.Offset == part.Length) return;
                part.State = ConnectionState.Waiting;
                await session.RetryAsync(async denials =>
                {
                    part.State = ConnectionState.Connecting;
                    // Without a validator, the next response might be a different revision
                    // of the same size. The plan contains only one segment in this case.
                    if ((!info.Ranges || info.Validator == null) && part.Offset > 0)
                    {
                        if (!info.TotalBytes.HasValue) RandomAccess.SetLength(file, 0);
                        part.Offset = 0;
                        store.Checkpoint(info.Id, part);
                    }
                    using var response = await session.GetAsync(info, part, denials, stop.Token);
                    part.State = ConnectionState.Downloading;
                    await using var input = await HttpSession.OpenBodyAsync(response.Content, stop.Token);
                    await WriteSegmentAsync(job, part, file, input, HttpSession.DecodedLength(response.Content.Headers), stop.Token);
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

    // An interrupted upgrade can replay the same writes. Remove each old append-only
    // file only after both its bytes and the corresponding SQL offset are durable.
    private async Task ImportLegacyPartsAsync(Job job, SafeFileHandle file, CancellationToken token)
    {
        byte[]? buffer = null;
        foreach (var part in job.Parts)
        {
            token.ThrowIfCancellationRequested();
            var legacy = new FileInfo(job.LegacyPartPath(part));
            if (!legacy.Exists) continue;
            if (legacy.Length > part.Offset && legacy.Length <= part.Length)
            {
                await using var input = new FileStream(legacy.FullName, FileMode.Open, FileAccess.Read,
                    FileShare.Read, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
                if (input.Length != legacy.Length) throw new IOException("Eski parça diskte değiştirildi.");
                buffer ??= new byte[64 * 1024];
                long copied = 0;
                while (copied < legacy.Length)
                {
                    var block = buffer.AsMemory(0, (int)Math.Min(buffer.Length, legacy.Length - copied));
                    await input.ReadExactlyAsync(block, token);
                    await RandomAccess.WriteAsync(file, block, part.Start + copied, token);
                    copied += block.Length;
                }
                RandomAccess.FlushToDisk(file);
                part.Offset = copied;
                store.Checkpoint(job.Info.Id, part);
            }
            legacy.Delete();
        }
    }

    private async Task WriteSegmentAsync(Job job, Segment part, SafeFileHandle file,
        Stream input, long? responseLength, CancellationToken token)
    {
        long? expected = part.Length ?? responseLength;
        if (part.Length == null && expected.HasValue)
            FileLayout.CheckSpace(job.Info.Root, expected.Value);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        long saved = part.Offset;
        long tick = Stopwatch.GetTimestamp();
        void Checkpoint()
        {
            if (saved == part.Offset) return;
            try
            {
                RandomAccess.FlushToDisk(file);
                store.Checkpoint(job.Info.Id, part);
                saved = part.Offset;
            }
            catch
            {
                // Interrupt() also persists the plan, so it must see the last safe offset.
                part.Offset = saved;
                throw;
            }
        }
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
                // Workers share a handle, never a seek cursor. Finish the current block before pausing.
                await RandomAccess.WriteAsync(file, buffer.AsMemory(0, read),
                    checked(part.Start + part.Offset), CancellationToken.None);
                part.Offset += read;
                if (part.Offset - saved >= FileLayout.MiB || Stopwatch.GetElapsedTime(tick).TotalSeconds >= 1)
                {
                    Checkpoint();
                    tick = Stopwatch.GetTimestamp();
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
            Checkpoint();
        }
    }
}
