using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace IdmLite.Browser;

public sealed class NativeBridge(string directory, string pipeName = BrowserProtocol.PipeName,
    Action<string>? launchApp = null)
{
    private readonly SemaphoreSlim _connect = new(1, 1);

    public async Task RunAsync(Stream input, Stream output, CancellationToken cancellationToken = default)
    {
        var header = new byte[sizeof(uint)];
        Task pending = Task.CompletedTask;
        int batch = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            byte[] payload;
            try
            {
                if (await input.ReadAsync(header.AsMemory(0, 1), cancellationToken).ConfigureAwait(false) == 0) break;
                // Clean EOF between messages is distinct from a truncated frame.
                await input.ReadExactlyAsync(header.AsMemory(1), cancellationToken).ConfigureAwait(false);
                uint length = BinaryPrimitives.ReadUInt32LittleEndian(header);
                if (length is 0 or > BrowserProtocol.MaxBytes) throw new InvalidDataException();
                payload = new byte[length];
                await input.ReadExactlyAsync(payload, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is EndOfStreamException or InvalidDataException)
            {
                // The next frame boundary is no longer reliable. Reject this connection.
                var error = Task.FromResult(new BrowserReply(false, false, null));
                await ReplyAsync(output, pending, error, cancellationToken).ConfigureAwait(false);
                return;
            }

            Task<BrowserReply> reply;
            if (BrowserProtocol.TryParse(payload, out var message, out var id))
            {
                // Keep the original UTF-8 budget when relaying. Bare CR/LF can only be
                // insignificant whitespace in an already validated JSON object.
                if (payload.AsSpan().IndexOfAny((byte)'\r', (byte)'\n') >= 0)
                    payload = payload.Where(b => b != '\r' && b != '\n').ToArray();
                reply = ForwardAsync(message, payload, cancellationToken);
            }
            else
            {
                reply = Task.FromResult(new BrowserReply(false, false, id));
            }
            // Start each timeout at receipt, including while another request starts the app.
            // Bound pending work and preserve frame ordering on the shared stdout stream.
            pending = ReplyAsync(output, pending, reply, cancellationToken);
            if (++batch == 16)
            {
                await pending.ConfigureAwait(false);
                batch = 0;
            }
        }
        await pending.ConfigureAwait(false);
    }

    private static async Task ReplyAsync(Stream output, Task previous, Task<BrowserReply> response,
        CancellationToken token)
    {
        await previous.ConfigureAwait(false);
        var reply = await response.ConfigureAwait(false);
        var json = BrowserProtocol.SerializeReply(reply);
        var header = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(header, json.Length);
        await output.WriteAsync(header, token).ConfigureAwait(false);
        await output.WriteAsync(json, token).ConfigureAwait(false);
        await output.FlushAsync(token).ConfigureAwait(false);
    }

    private async Task<BrowserReply> ForwardAsync(BrowserMessage message, byte[] payload, CancellationToken token)
    {
        string? id = message.RequestId;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        bool submitted = false;
        try
        {
            string path = ReadAppPath();
            using var pipe = PipeClient.Create(pipeName);
            // A burst on a cold start launches at most one copy. Do not hold this gate
            // during the UI acknowledgement and never retry after writing a request.
            await _connect.WaitAsync(timeout.Token).ConfigureAwait(false);
            try
            {
                await pipe.ConnectAsync(250, timeout.Token).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                if (message.Type == "ping" && !message.OpenSetup) return new BrowserReply(true, false, id);
                if (message.Type == "list") return new BrowserReply(true, false, id, []);
                timeout.Token.ThrowIfCancellationRequested();
                (launchApp ?? Launch)(path);
                await pipe.ConnectAsync(timeout.Token).ConfigureAwait(false);
            }
            finally { _connect.Release(); }

            if ((message.Type == "queueVideo" || !string.IsNullOrEmpty(message.CookieHeader)) &&
                pipeName.Equals(BrowserProtocol.PipeName, StringComparison.OrdinalIgnoreCase) &&
                !PipeClientIdentity.IsRegisteredServer(pipe, path))
                return new BrowserReply(false, false, id);

            submitted = true;
            return await PipeClient.ExchangeAsync(pipe, payload, message, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
                                   or JsonException or InvalidOperationException or ArgumentException
                                   or Win32Exception or NotSupportedException) { }
        // A denied process launch cannot have created a queue entry. Never
        // suggest a second transfer once even part of the request may have arrived.
        return new BrowserReply(false, false, id)
        {
            Error = !submitted && message.Type == "queueVideo" ? "unsupported" : null
        };
    }

    private string ReadAppPath()
    {
        using var file = File.OpenRead(Path.Combine(directory, "app.json"));
        if (file.Length is 0 or > 65536) throw new InvalidDataException();
        using var config = JsonDocument.Parse(file);
        if (config.RootElement.TryGetProperty("appPath", out var value)
            && value.GetString() is { } path && Path.IsPathFullyQualified(path)
            && !path.StartsWith(@"\\", StringComparison.Ordinal)
            && !path.StartsWith("//", StringComparison.Ordinal)
            && string.Equals(Path.GetFileName(path), "idmLite.exe", StringComparison.OrdinalIgnoreCase)
            && File.Exists(path))
            return path;

        throw new InvalidDataException("Invalid application path.");
    }

    private static void Launch(string path)
    {
        using var app = Process.Start(new ProcessStartInfo(path)
        {
            WorkingDirectory = Path.GetDirectoryName(path)!,
            UseShellExecute = false
        });
        if (app == null) throw new InvalidOperationException("Could not start idmLite.");
    }
}
