using System;
using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using IdmLite.Browser;

namespace IdmLite.App;

internal enum HostHealth { Ready, PolicyBlocked, EarlyExit, Error }

internal static class HostHealthProbe
{
    internal static HostHealth LaunchFailure(int code) =>
        code is 4551 or 1260 or 577 ? HostHealth.PolicyBlocked : HostHealth.Error;

    // Run only the installed, verified copy. No URLs, downloads or browser credentials
    // are involved, and the probe must not count as an extension heartbeat.
    internal static async Task<HostHealth> CheckAsync(string installed, string shipped, CancellationToken cancellation)
    {
        using var host = new Process
        {
            StartInfo = new ProcessStartInfo(installed)
            {
                WorkingDirectory = Path.GetDirectoryName(installed)!,
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true
            }
        };
        try
        {
            if ((File.GetAttributes(installed) & FileAttributes.ReparsePoint) != 0 ||
                (File.GetAttributes(shipped) & FileAttributes.ReparsePoint) != 0) return HostHealth.Error;
            using var copy = File.OpenRead(installed);
            using var original = File.OpenRead(shipped);
            if (copy.Length == 0 || copy.Length != original.Length ||
                !SHA256.HashData(copy).AsSpan().SequenceEqual(SHA256.HashData(original))) return HostHealth.Error;
            cancellation.ThrowIfCancellationRequested();
            if (!host.Start()) return HostHealth.Error;
        }
        catch (Win32Exception e) { return LaunchFailure(e.NativeErrorCode); }

        // Redirected process streams on Windows may ignore read cancellation. The
        // timeout controls only our short-lived diagnostic process, never a browser's.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        using var abort = timeout.Token.Register(() =>
        {
            try { if (!host.HasExited) host.Kill(); }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException) { }
        });
        try
        {
            var result = await ExchangeAsync(host.StandardInput.BaseStream, host.StandardOutput.BaseStream,
                timeout.Token).ConfigureAwait(false);
            host.StandardInput.Close();
            await host.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            if (timeout.IsCancellationRequested) return HostHealth.Error;
            return result == HostHealth.Ready && host.ExitCode != 0 ? HostHealth.Error : result;
        }
        catch (IOException) when (host.HasExited && !timeout.IsCancellationRequested) { return HostHealth.EarlyExit; }
        finally
        {
            if (!host.HasExited) timeout.Cancel();
        }
    }

    internal static async Task<HostHealth> ExchangeAsync(Stream input, Stream output, CancellationToken token)
    {
        // An unknown message must receive a framed negative answer from the
        // native host itself, without dispatching anything to the desktop pipe.
        var probe = "{\"type\":\"probe\",\"requestId\":\"local-check\"}"u8.ToArray();
        var header = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(header, probe.Length);
        try
        {
            await input.WriteAsync(header, token).ConfigureAwait(false);
            await input.WriteAsync(probe, token).ConfigureAwait(false);
            await input.FlushAsync(token).ConfigureAwait(false);
            await output.ReadExactlyAsync(header, token).ConfigureAwait(false);
            int length = BinaryPrimitives.ReadInt32LittleEndian(header);
            if (length is <= 0 or > BrowserProtocol.MaxBytes) return HostHealth.Error;
            var body = new byte[length];
            await output.ReadExactlyAsync(body, token).ConfigureAwait(false);
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            return root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.False &&
                root.TryGetProperty("requestId", out var id) && id.ValueEquals("local-check") &&
                root.TryGetProperty("protocolVersion", out var version) &&
                version.TryGetInt32(out var v) && v == BrowserProtocol.Version ? HostHealth.Ready : HostHealth.Error;
        }
        catch (EndOfStreamException) { return HostHealth.EarlyExit; }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return HostHealth.Error; }
    }
}
