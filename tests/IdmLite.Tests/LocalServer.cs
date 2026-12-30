using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;

namespace IdmLite.Tests;

internal sealed record Request(string Method, string Path, string? Range, string? Cookie,
    string? UserAgent, int ClientPort, long Timestamp, string? Referer, string? Accept,
    string? AcceptLanguage, string? AcceptEncoding);

internal sealed class LocalServer : IAsyncDisposable
{
    public const int MiB = 1024 * 1024;
    private static readonly Lazy<byte[]> Data = new(() =>
    {
        var bytes = new byte[100 * MiB];
        new Random(73511).NextBytes(bytes);
        return bytes;
    });

    private readonly HttpListener _listener = new();
    private readonly List<Task> _handlers = [];
    private readonly Task _acceptLoop;
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _getCount;
    private string _etag = "\"stable\"";

    public string Url { get; }
    public ReadOnlyMemory<byte> Content { get; private set; }
    public bool SupportsRanges { get; init; } = true;
    public bool OmitValidator { get; init; }
    public bool IgnoreRangeHeader { get; init; }
    public bool ChunkedGet { get; init; }
    public int? HeadLength { get; init; }
    public bool HoldHead { get; set; }
    public bool InvalidBounds { get; init; }
    public string? RedirectUrl { get; init; }
    public int DisconnectFirstGets { get; init; }
    public bool ReplaceOnDisconnect { get; init; }
    public string? Disposition { get; init; }
    public string? GetDisposition { get; init; }
    public string? ContentEncoding { get; init; }
    public bool EncodeOnlyGet { get; init; }
    public Func<Request, string?>? SetCookie { get; init; }
    public int WaitForConnections { get; init; } = 1;
    public int HoldAtPercent { get; set; } = 100;
    public Func<Request, int> Status { get; set; } = _ => 200;
    public ConcurrentQueue<Request> Requests { get; } = new();
    public Request[] Gets => Requests.Where(r => r.Method == "GET").ToArray();
    public void Release() => _release.TrySetResult();

    public void ReplaceContent()
    {
        var bytes = Content.ToArray();
        Array.Reverse(bytes);
        Content = bytes;
        _etag = "\"replaced\"";
    }

    public LocalServer(int length)
    {
        Content = Data.Value.AsMemory(0, length);
        // Reserve a loopback port briefly and retry if it is taken before HTTP.sys binds.
        for (int attempt = 0; ; attempt++)
        {
            int port;
            using (var reservation = new TcpListener(IPAddress.Loopback, 0))
            {
                reservation.Start();
                port = ((IPEndPoint)reservation.LocalEndpoint).Port;
            }
            string prefix = $"http://localhost:{port}/";
            _listener.Prefixes.Add(prefix);
            try
            {
                _listener.Start();
                Url = prefix + "file.bin";
                break;
            }
            catch (HttpListenerException e) when (e.ErrorCode == 183 && attempt < 4)
            {
                _listener = new HttpListener();
            }
        }
        _acceptLoop = AcceptAsync();
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
                _handlers.Add(ServeAsync(await _listener.GetContextAsync()));
        }
        catch (Exception e) when (_stop.IsCancellationRequested &&
                                  e is HttpListenerException or ObjectDisposedException) { }
    }

    private ReadOnlyMemory<byte> Encode(string encoding)
    {
        using var output = new MemoryStream();
        using (Stream compressor = encoding switch
        {
            "gzip" => new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true),
            "deflate" => new ZLibStream(output, CompressionLevel.Fastest, leaveOpen: true),
            "br" => new BrotliStream(output, CompressionLevel.Fastest, leaveOpen: true),
            _ => throw new ArgumentException(nameof(encoding))
        }) compressor.Write(Content.Span);
        return output.ToArray();
    }

    private async Task ServeAsync(HttpListenerContext context)
    {
        try
        {
            var response = context.Response;
            var req = context.Request;
            var request = new Request(req.HttpMethod, req.Url!.AbsolutePath, req.Headers["Range"],
                req.Headers["Cookie"], req.UserAgent, req.RemoteEndPoint.Port, Stopwatch.GetTimestamp(),
                req.Headers["Referer"], req.Headers["Accept"], req.Headers["Accept-Language"],
                req.Headers["Accept-Encoding"]);
            Requests.Enqueue(request);
            // The desktop client establishes its own synthetic session. No browser is involved.
            if (request.Path == "/set-httponly")
            {
                response.Headers["Set-Cookie"] = "oturum=ABC123; HttpOnly; Path=/; Max-Age=60; SameSite=Strict";
                response.Redirect(new Uri(req.Url!, "/echo-cookie").AbsoluteUri);
                response.Close();
                return;
            }
            if (request.Path == "/echo-cookie")
            {
                // Never reflect arbitrary Cookie headers, even in a local fixture.
                byte[] value = request.Cookie == "oturum=ABC123" ? "oturum=ABC123"u8.ToArray() : [];
                response.ContentType = "text/plain";
                response.Headers["Content-Disposition"] = "attachment; filename=\"fixture.txt\"";
                response.ContentLength64 = value.Length;
                if (request.Method == "GET") await response.OutputStream.WriteAsync(value, _stop.Token);
                response.Close();
                return;
            }
            if (SetCookie?.Invoke(request) is string cookie) response.Headers["Set-Cookie"] = cookie;
            if (request.Path == "/redirect")
            {
                response.Redirect(RedirectUrl ?? Url);
                response.Close();
                return;
            }

            response.StatusCode = Status(request);
            if (response.StatusCode != 200)
            {
                response.ContentLength64 = 0;
                response.Close();
                return;
            }

            response.ContentType = "application/octet-stream";
            if (!OmitValidator) response.Headers["ETag"] = _etag;
            var disposition = request.Method == "GET" ? GetDisposition ?? Disposition : Disposition;
            if (disposition != null) response.Headers["Content-Disposition"] = disposition;
            if (SupportsRanges) response.Headers["Accept-Ranges"] = "bytes";
            var body = Content;
            if (ContentEncoding != null && (!EncodeOnlyGet || request.Method == "GET"))
            {
                response.Headers["Content-Encoding"] = ContentEncoding;
                body = Encode(ContentEncoding);
            }
            if (request.Method == "HEAD")
            {
                if (HoldHead) await _release.Task.WaitAsync(_stop.Token);
                response.ContentLength64 = HeadLength ?? body.Length;
                response.Close();
                return;
            }
            if (ChunkedGet) response.SendChunked = true;
            else response.ContentLength64 = body.Length;

            if (SupportsRanges && !IgnoreRangeHeader && request.Range != null &&
                (req.Headers["If-Range"] == null || req.Headers["If-Range"] == _etag))
            {
                var bounds = request.Range["bytes=".Length..].Split('-');
                int start = int.Parse(bounds[0]);
                int total = body.Length;
                int end = bounds[1].Length == 0 ? total - 1 : int.Parse(bounds[1]);
                body = body.Slice(start, end - start + 1);
                response.StatusCode = 206;
                response.Headers["Content-Range"] = $"bytes {start}-{end}/{total + (InvalidBounds ? 1 : 0)}";
                if (!ChunkedGet) response.ContentLength64 = body.Length;
            }

            // Block until the expected number of simultaneous GETs actually arrive.
            int number = Interlocked.Increment(ref _getCount);
            if (number >= WaitForConnections)
                _connected.TrySetResult();
            await _connected.Task.WaitAsync(_stop.Token);

            if (number <= DisconnectFirstGets)
            {
                // Send a partial body with a full Content-Length. Abort after the client
                // has had a chance to consume bytes rather than losing just the headers.
                await response.OutputStream.WriteAsync(body[..(MiB / 4)], _stop.Token);
                await Task.Delay(100, _stop.Token);
                if (ReplaceOnDisconnect) ReplaceContent();
                response.Abort();
                return;
            }

            // A deterministic checkpoint keeps even a fast localhost transfer in flight.
            int split = (int)((long)body.Length * HoldAtPercent / 100);
            await response.OutputStream.WriteAsync(body[..split], _stop.Token);
            if (split < body.Length)
            {
                await _release.Task.WaitAsync(_stop.Token);
                await response.OutputStream.WriteAsync(body[split..], _stop.Token);
            }
            response.Close();
        }
        catch (Exception e) when (e is IOException or HttpListenerException or ObjectDisposedException
                                   || (e is OperationCanceledException && _stop.IsCancellationRequested))
        {
            // HTTP.sys rejects Close on a partial body. Don't race the listener's
            // shutdown, which already cancels all pending requests on the queue.
            lock (_listener)
            {
                if (!_stop.IsCancellationRequested) context.Response.Abort();
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        try
        {
            lock (_listener) _listener.Close();
            await _acceptLoop;
            await Task.WhenAll(_handlers);
        }
        finally
        {
            _stop.Dispose();
        }
    }
}
