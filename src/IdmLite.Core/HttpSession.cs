using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;

namespace IdmLite.Core;

internal sealed record RemoteFile(string FileName, long? Length, bool Ranges, string? Validator,
    string? ContentType, string[] Redirects);

internal sealed class HttpFailure(HttpStatusCode status) : Exception($"HTTP {(int)status} ({status})")
{
    public HttpStatusCode Status { get; } = status;
    public bool Permanent => Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound;
}

internal sealed class RangeIgnoredException : Exception;

// Each job owns a connection pool and cookie jar. HEAD and GET use the same session.
internal sealed class HttpSession : IDisposable
{
    private const string Accept = "text/html,application/xhtml+xml,application/xml;q=0.9," +
        "image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.7";
    private readonly CookieContainer _cookies = new();
    private readonly AdaptiveConnections _connections;
    private readonly HttpClient _client;
    private readonly Uri _origin;
    private readonly Uri? _sourcePage;
    private readonly string _userAgent;
    private readonly string? _cookie;
    private readonly bool _browserCookie;
    private string? _headDisposition;
    private Action<string, string?>? _onGetHeaders;

    public HttpSession(JobInfo info, string? sessionCookie, AdaptiveConnections connections, Action<string, string?> onGetHeaders)
    {
        _connections = connections;
        _origin = new Uri(info.Url);
        _sourcePage = info.Referer == null ? null : new Uri(info.Referer);
        _userAgent = AppSettings.ResolveUserAgent(info.UserAgent);
        _cookie = sessionCookie ?? Cookies.Open(info.ProtectedCookie);
        _browserCookie = info.BrowserCookie;
        _onGetHeaders = onGetHeaders;
        _client = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = true,
            CookieContainer = _cookies,
            MaxConnectionsPerServer = 32,
            // Inspect the wire encoding before trusting Content-Length or a 206 boundary.
            AutomaticDecompression = DecompressionMethods.None
        }) { Timeout = TimeSpan.FromSeconds(40) };
    }

    public Task<RemoteFile> ProbeAsync(CancellationToken token) => RetryAsync(async denials =>
    {
        var redirects = new List<string>();
        using var response = await SendAsync(HttpMethod.Head, null, null, redirects, denials, token);
        var uri = response.RequestMessage!.RequestUri!;
        if (response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotImplemented)
            return new RemoteFile(FileLayout.Name(uri), null, false, null, null, redirects.ToArray());
        CheckStatus(response);
        var content = response.Content.Headers;
        var length = DecodedLength(content);
        var ranges = response.Headers.AcceptRanges.Contains("bytes", StringComparer.OrdinalIgnoreCase) && length > 0;
        _headDisposition = FileLayout.DispositionName(content.ContentDisposition);
        var type = content.ContentType?.MediaType;
        return new RemoteFile(_headDisposition ?? FileLayout.Name(uri, contentType: type), length, ranges,
            Validator(response), type, redirects.ToArray());
    }, token);

    private static string? Validator(HttpResponseMessage response) =>
        response.Headers.ETag is { IsWeak: false } tag ? tag.ToString()
            : response.Content.Headers.LastModified?.ToString("R");

    private static void CheckStatus(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode) throw new HttpFailure(response.StatusCode);
        foreach (var encoding in response.Content.Headers.ContentEncoding)
            if (encoding.ToLowerInvariant() is not ("identity" or "gzip" or "deflate" or "br"))
                throw new InvalidDataException($"Desteklenmeyen Content-Encoding: {encoding}");
    }

    private static bool IsEncoded(HttpContentHeaders headers) =>
        headers.ContentEncoding.Any(c => !c.Equals("identity", StringComparison.OrdinalIgnoreCase));

    internal static long? DecodedLength(HttpContentHeaders headers) =>
        IsEncoded(headers) ? null : headers.ContentLength;

    internal static async Task<Stream> OpenBodyAsync(HttpContent content, CancellationToken token)
    {
        Stream stream = await content.ReadAsStreamAsync(token);
        foreach (var encoding in content.Headers.ContentEncoding.Reverse())
        {
            stream = encoding.ToLowerInvariant() switch
            {
                "gzip" => new GZipStream(stream, CompressionMode.Decompress),
                "deflate" => new ZLibStream(stream, CompressionMode.Decompress),
                "br" => new BrotliStream(stream, CompressionMode.Decompress),
                _ => stream // identity, already checked by CheckStatus
            };
        }
        return stream;
    }

    public async Task<HttpResponseMessage> GetAsync(JobInfo info, Segment part,
        Dictionary<Uri, int> denials, CancellationToken token)
    {
        long start = part.Start + part.Offset;
        var range = info.Ranges ? new RangeHeaderValue(start, part.End) : null;
        var response = await SendAsync(HttpMethod.Get, range, info.Validator, null, denials, token);
        try
        {
            CheckStatus(response);
            var content = response.Content.Headers;
            if (range != null)
            {
                if (response.StatusCode == HttpStatusCode.OK || IsEncoded(content))
                    throw new RangeIgnoredException();
                var bounds = content.ContentRange;
                if (response.StatusCode != HttpStatusCode.PartialContent || bounds is null ||
                    !bounds.Unit.Equals("bytes", StringComparison.OrdinalIgnoreCase) ||
                    bounds.From != start || bounds.To != part.End || bounds.Length != info.TotalBytes)
                    throw new InvalidDataException("Content-Range istenen aralıkla uyuşmuyor.");
            }
            else if (response.StatusCode != HttpStatusCode.OK)
                throw new InvalidDataException($"HTTP {(int)response.StatusCode} (GET)");

            if (part.Length is long length && DecodedLength(content) is long actual &&
                actual != length - part.Offset)
                throw new InvalidDataException("Content-Length istenen boyutla uyuşmuyor.");
            string? comparable = info.Validator?.StartsWith('"') == true
                ? response.Headers.ETag?.ToString() : content.LastModified?.ToString("R");
            if (info.Validator != null && comparable != null && info.Validator != comparable)
                throw new InvalidDataException("Dosya sunucuda değişti. Devam ederek yeniden denetleyin.");
            // Some endpoints send a meaningful filename or media type only on GET.
            // Publish it once even if multiple range responses arrive simultaneously.
            var notify = Interlocked.Exchange(ref _onGetHeaders, null);
            if (notify != null)
            {
                var type = content.ContentType?.MediaType;
                if (type is null or "application/octet-stream") type = info.ContentType ?? type;
                var name = FileLayout.DispositionName(content.ContentDisposition) ?? _headDisposition
                    ?? FileLayout.Name(response.RequestMessage!.RequestUri!, contentType: type);
                notify(name, type);
            }
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, RangeHeaderValue? range,
        string? validator, List<string>? redirects, Dictionary<Uri, int> denials, CancellationToken token)
    {
        var uri = _origin;
        for (int hop = 0; hop <= 10; hop++)
        {
            var response = await SendToUriAsync(method, uri, range, validator, denials, token);
            if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308)) return response;
            using (response)
            {
                if (response.Headers.Location is not Uri location)
                    throw new InvalidDataException("Location başlığı eksik.");
                var next = new Uri(uri, location);
                if (next.Scheme is not ("http" or "https") || next.UserInfo.Length != 0 ||
                    (uri.Scheme == "https" && next.Scheme == "http"))
                    throw new InvalidDataException("Güvensiz yönlendirme.");
                uri = next;
                redirects?.Add(uri.AbsoluteUri);
            }
        }
        throw new InvalidDataException("Yönlendirme sınırı aşıldı.");
    }

    private async Task<HttpResponseMessage> SendToUriAsync(HttpMethod method, Uri uri,
        RangeHeaderValue? range, string? validator, Dictionary<Uri, int> denials, CancellationToken token)
    {
        // The first retry can use a Set-Cookie from the denied response. The last
        // one omits only Referer. Redirects and transient failures have separate budgets.
        while (true)
        {
            int attempt = denials.GetValueOrDefault(uri);
            using var request = new HttpRequestMessage(method, uri);
            ApplyHeaders(request, uri, includeReferer: attempt < 2);
            request.Headers.Range = range;
            if (range != null && validator != null)
                request.Headers.TryAddWithoutValidation("If-Range", validator);

            var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if (attempt == 2 || response.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden))
                return response;
            denials[uri] = attempt + 1;
            response.Dispose();
        }
    }

    private void ApplyHeaders(HttpRequestMessage request, Uri uri, bool includeReferer)
    {
        var headers = request.Headers;
        headers.TryAddWithoutValidation("User-Agent", _userAgent);
        headers.TryAddWithoutValidation("Accept", Accept);
        headers.TryAddWithoutValidation("Accept-Language", "tr-TR,tr;q=0.9,en;q=0.8");
        headers.TryAddWithoutValidation("Accept-Encoding", "gzip, deflate, br");

        bool originalHost = uri.Scheme == _origin.Scheme && uri.IdnHost == _origin.IdnHost &&
                            uri.Port == _origin.Port;
        if (includeReferer)
        {
            // Do not leak a supplied page's path or query to a different redirect target.
            headers.Referrer = originalHost && _sourcePage != null
                ? _sourcePage : new Uri(_sourcePage ?? uri, "/");
        }
        // The browser selected cookies for one URL. A flattened header has no Path metadata.
        if (_cookie == null || !originalHost ||
            (_browserCookie && uri.PathAndQuery != _origin.PathAndQuery)) return;

        // Only the handler's jar can follow a redirect. If a server refreshes a
        // manually supplied cookie, its scoped value must replace the stale one.
        var stored = _cookies.GetCookies(uri);
        var manual = _cookie.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(pair => stored[pair.Split('=', 2)[0].Trim()] == null);
        var value = string.Join("; ", manual);
        if (value.Length > 0) headers.TryAddWithoutValidation("Cookie", value);
    }

    public async Task<T> RetryAsync<T>(Func<Dictionary<Uri, int>, Task<T>> operation, CancellationToken token,
        Action? onRetry = null)
    {
        // A reconnect or backoff must not grant two more authentication retries.
        // This state belongs to one HEAD or one segment, never to its siblings.
        var denials = new Dictionary<Uri, int>();
        int httpAttempts = 0, reconnects = 0;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            int delay;
            try { return await _connections.ExecuteAsync(() => operation(denials), token); }
            catch (HttpFailure error) when (error.Status is HttpStatusCode.TooManyRequests
                     or HttpStatusCode.ServiceUnavailable or HttpStatusCode.RequestTimeout)
            {
                if (++httpAttempts >= 5) throw;
                delay = Math.Min(60, 1 << (httpAttempts - 1));
            }
            catch (Exception error) when (!token.IsCancellationRequested &&
                error is HttpRequestException or OperationCanceledException)
            {
                if (++reconnects > 3) throw;
                delay = 1 << (reconnects - 1);
            }
            onRetry?.Invoke();
            await Task.Delay(TimeSpan.FromSeconds(delay), token);
        }
    }

    public void Dispose() => _client.Dispose();
}
