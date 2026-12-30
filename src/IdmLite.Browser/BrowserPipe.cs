using System.IO.Pipes;
using System.Text.Json;

namespace IdmLite.Browser;

// Each pipe connection carries one UTF-8 JSON line and its acknowledgement.
// Browser native messaging ports stay open across these short-lived connections.
internal static class PipeLine
{
    internal const PipeOptions Options = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;

    internal static async Task<ReadOnlyMemory<byte>> ReadAsync(Stream stream, CancellationToken token,
        int limit = BrowserProtocol.MaxBytes)
    {
        var bytes = new byte[BrowserProtocol.MaxBytes + 2]; // optional CR and required LF
        int used = 0;
        while (used < limit + 2)
        {
            if (used == bytes.Length) Array.Resize(ref bytes, Math.Min(bytes.Length * 2, limit + 2));
            var count = await stream.ReadAsync(bytes.AsMemory(used), token).ConfigureAwait(false);
            if (count == 0) break;
            var end = Array.IndexOf(bytes, (byte)'\n', used, count);
            used += count;
            if (end < 0) continue;
            if (end != used - 1) break;
            if (end > 0 && bytes[end - 1] == '\r') end--;
            if (end <= limit) return bytes.AsMemory(0, end);
            break;
        }
        throw new InvalidDataException("Invalid pipe frame.");
    }

    internal static async Task WriteAsync(Stream stream, byte[] payload, CancellationToken token)
    {
        var line = new byte[payload.Length + 1];
        payload.CopyTo(line, 0);
        line[^1] = (byte)'\n';
        await stream.WriteAsync(line, token).ConfigureAwait(false);
    }
}

public sealed class PipeServer : IAsyncDisposable
{
    private readonly string _pipeName;
    private readonly Func<BrowserMessage, Task<BrowserReply>> _onMessage;
    private readonly PipeClientIdentity? _identity;
    private readonly CancellationTokenSource _stop = new();
    private Task? _listeners;

    public PipeServer(string pipeName, Func<BrowserMessage, Task<bool>> onMessage)
        : this(pipeName, async m => new BrowserReply(await onMessage(m).ConfigureAwait(false), true, m.RequestId)) { }

    public PipeServer(string pipeName, Func<BrowserMessage, Task<BrowserReply>> onMessage,
        string? registeredExePath = null, string? shippedExePath = null)
    {
        if (string.IsNullOrWhiteSpace(pipeName) ||
            pipeName.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-' or '_')))
            throw new ArgumentException("Invalid pipe name.", nameof(pipeName));
        _pipeName = pipeName;
        _onMessage = onMessage;
        bool production = pipeName.Equals(BrowserProtocol.PipeName, StringComparison.OrdinalIgnoreCase);
        if (production || registeredExePath != null || shippedExePath != null)
        {
            ArgumentNullException.ThrowIfNull(registeredExePath);
            ArgumentNullException.ThrowIfNull(shippedExePath);
            _identity = new PipeClientIdentity(registeredExePath, shippedExePath, production);
        }
    }

    public void Start()
    {
        if (_listeners != null) throw new InvalidOperationException("Pipe server already started.");
        // Keep a second listener available while the UI accepts a request.
        _listeners = Task.WhenAll(ListenAsync(_stop.Token), ListenAsync(_stop.Token));
    }

    private async Task ListenAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(_pipeName, PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeLine.Options);
                await pipe.WaitForConnectionAsync(stop).ConfigureAwait(false);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
                timeout.CancelAfter(TimeSpan.FromSeconds(5));
                var payload = await PipeLine.ReadAsync(pipe, timeout.Token).ConfigureAwait(false);
                bool parsed = BrowserProtocol.TryParse(payload, out var message, out var id);
                var reply = new BrowserReply(false, true, id);
                if (parsed && message != null && (_identity == null || _identity.Accepts(pipe)))
                {
                    try
                    {
                        timeout.Token.ThrowIfCancellationRequested();
                        var result = await _onMessage(message).WaitAsync(timeout.Token).ConfigureAwait(false);
                        if (message.Type == "queueVideo")
                        {
                            if (result.Ok && result.Id is Guid jobId && jobId != Guid.Empty)
                                reply = new BrowserReply(true, true, id) { Id = jobId };
                            else if (!result.Ok && result.Error == "unsupported")
                                reply = reply with { Error = "unsupported" };
                        }
                        else if (result.Ok)
                            reply = new BrowserReply(true, true, id,
                                message.Type == "list" ? result.Downloads ?? [] : null);
                    }
                    catch (Exception) when (!timeout.IsCancellationRequested)
                    {
                        // A failed UI dispatch must never tell the browser to cancel its download.
                        reply = new BrowserReply(false, true, id);
                    }
                }

                await PipeLine.WriteAsync(pipe, BrowserProtocol.SerializeReply(reply),
                    timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (InvalidDataException) { }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Client disconnected or the name is temporarily in use by a different user.
                await Task.Delay(100).ConfigureAwait(false);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        if (_listeners != null) await _listeners.ConfigureAwait(false);
        _identity?.Dispose();
        _stop.Dispose();
    }
}

public static class PipeClient
{
    public static async Task<bool> SendAsync(string pipeName, BrowserMessage message,
        CancellationToken cancellationToken = default) =>
        (await RequestAsync(pipeName, message, cancellationToken).ConfigureAwait(false)).Ok;

    public static async Task<BrowserReply> RequestAsync(string pipeName, BrowserMessage message,
        CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(message, BrowserProtocol.Json);
        if (!BrowserProtocol.TryParse(payload, out _, out var id)) return new BrowserReply(false, false, id);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using var pipe = Create(pipeName);
            await pipe.ConnectAsync(timeout.Token).ConfigureAwait(false);
            return await ExchangeAsync(pipe, payload, message, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
                                   or JsonException) { }
        return new BrowserReply(false, false, id);
    }

    internal static NamedPipeClientStream Create(string pipeName) =>
        new(".", pipeName, PipeDirection.InOut, PipeLine.Options);

    internal static async Task<BrowserReply> ExchangeAsync(NamedPipeClientStream pipe, byte[] payload, BrowserMessage message,
        CancellationToken token)
    {
        await PipeLine.WriteAsync(pipe, payload, token).ConfigureAwait(false);
        var response = await PipeLine.ReadAsync(pipe, token, message.Type == "list"
            ? BrowserProtocol.MaxReplyBytes : BrowserProtocol.MaxBytes).ConfigureAwait(false);
        var reply = JsonSerializer.Deserialize<BrowserReply>(response.Span, BrowserProtocol.Json);
        if (reply is { AppRunning: true, ProtocolVersion: BrowserProtocol.Version }
            && reply.RequestId == message.RequestId && (message.Type == "list") == (reply.Downloads != null))
        {
            if (message.Type == "queueVideo" && !reply.Ok && reply.Error == "unsupported" && reply.Id == null)
                return reply;
            if (reply.Ok && reply.Error == null && (message.Type == "queueVideo"
                ? reply.Id is Guid id && id != Guid.Empty : reply.Id == null)) return reply;
        }
        return new BrowserReply(false, true, message.RequestId);
    }
}
