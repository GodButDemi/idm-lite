using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using IdmLite.Shared;

namespace IdmLite.Browser;

public sealed record BrowserMessage
{
    public required string Type { get; init; }
    public int ProtocolVersion { get; init; } = BrowserProtocol.Version;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RequestId { get; init; }
    public bool OpenSetup { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Video { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? Id { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Action { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Url { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FinalUrl { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Referrer { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CookieHeader { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? CookieTruncated { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? UserAgent { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SuggestedFilename { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ContentType { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? TotalBytes { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Height { get; init; }

    // Never include URLs, headers or file names in diagnostics.
    public override string ToString() => $"BrowserMessage ({Type}, v{ProtocolVersion})";
}

// An explicit allowlist keeps paths, URLs and credentials out of list responses.
public sealed record BrowserDownload(Guid Id, string Filename, string State, double Progress,
    long Speed, long? TotalBytes)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsVideo { get; init; }
    public long DownloadedBytes { get; init; }
    public double? ElapsedSeconds { get; init; }
    public double? EtaSeconds { get; init; }
    public string? Error { get; init; }
    public string? Sha256 { get; init; }
    public int? Width { get; init; }
    public int? Height { get; init; }
    public string? Audio { get; init; }
    public string? Video { get; init; }
    public double? Duration { get; init; }
    public int? Channels { get; init; }
}

public sealed record BrowserReply(bool Ok, bool AppRunning, string? RequestId,
    IReadOnlyList<BrowserDownload>? Downloads = null)
{
    public int ProtocolVersion { get; init; } = BrowserProtocol.Version;
    public Guid? Id { get; init; }
    public string? Error { get; init; }
}

public static class BrowserProtocol
{
    public const string PipeName = "idmLite";
    public const int Version = 2;
    public const int MaxBytes = 8192;
    public const int MaxReplyBytes = 256 * 1024;
    public const int MaxCookieLength = 8000; // Whole request still limited to MaxBytes in UTF-8.

    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Reply object -> downloads array -> row -> fields. Requests remain capped at depth 3 below.
        MaxDepth = 5
    };

    // Parse at both trust boundaries. A local pipe client can bypass the native host.
    public static bool TryParse(ReadOnlyMemory<byte> payload,
        [NotNullWhen(true)] out BrowserMessage? message, out string? requestId)
    {
        message = null;
        requestId = null;
        if (payload.Length is 0 or > MaxBytes) return false;

        try
        {
            using var doc = JsonDocument.Parse(payload, new JsonDocumentOptions { MaxDepth = 3 });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;
            HashSet<string> fields = new(StringComparer.Ordinal);
            foreach (var field in doc.RootElement.EnumerateObject())
                if (!fields.Add(field.Name)) return false;

            if (doc.RootElement.TryGetProperty("requestId", out var id) && id.ValueKind == JsonValueKind.String)
            {
                var value = id.GetString();
                if (!ValidText(value, 128)) return false;
                requestId = value;
            }

            var parsed = doc.RootElement.Deserialize<BrowserMessage>(Json);
            if (parsed is null || parsed.ProtocolVersion != Version || !IsValid(parsed)) return false;
            // Optional v2 extension. Even false or null must not appear on control or video messages.
            if (fields.Contains("cookieTruncated") && (parsed.Type != "addDownload" || parsed.Video ||
                parsed.CookieTruncated is null || parsed.CookieHeader is null)) return false;
            if (fields.Contains("height") && (parsed.Type != "queueVideo" || parsed.Height is null)) return false;
            if (parsed.Type == "queueVideo" && fields.Any(name => name is not ("type" or "protocolVersion"
                or "requestId" or "openSetup" or "url" or "suggestedFilename" or "height"))) return false;
            message = parsed;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool NoDownloadFields(BrowserMessage m) =>
        !m.Video && m.Url is null && m.FinalUrl is null && m.Referrer is null && m.CookieHeader is null
        && m.UserAgent is null && m.SuggestedFilename is null && m.ContentType is null && m.TotalBytes is null;

    private static bool IsValid(BrowserMessage m) => m.Type switch
    {
        "ping" => m.Id is null && m.Action is null && NoDownloadFields(m),
        "list" => !m.OpenSetup && m.Id != Guid.Empty && m.Action is null && NoDownloadFields(m),
        "action" => !m.OpenSetup && m.Id is { } id && id != Guid.Empty
                    && m.Action is "pause" or "resume" or "cancel" or "remove" && NoDownloadFields(m),
        "queueVideo" => !m.OpenSetup && QueueVideoUrl.Accepts(m.Url, m.Height)
                        && ValidText(m.SuggestedFilename, 512),
        "addDownload" => !m.OpenSetup && m.Id is null && m.Action is null && HttpUrl(m.Url)
                         && (!m.Video || (string.IsNullOrEmpty(m.CookieHeader) &&
                             (string.IsNullOrEmpty(m.FinalUrl) || m.Url == m.FinalUrl)))
                         && (string.IsNullOrEmpty(m.FinalUrl) || HttpUrl(m.FinalUrl))
                         && (string.IsNullOrEmpty(m.Referrer) || HttpUrl(m.Referrer))
                         && ValidText(m.CookieHeader, MaxCookieLength)
                         && ValidText(m.UserAgent, 1024) && ValidText(m.ContentType, 256)
                         && ValidText(m.SuggestedFilename, 512) && (m.TotalBytes is null or >= -1),
        _ => false
    };

    internal static byte[] SerializeReply(BrowserReply reply)
    {
        if (reply.Downloads == null) return JsonSerializer.SerializeToUtf8Bytes(reply, Json);

        // Budget each row in UTF-8, including escaping, to return only whole records.
        var envelope = JsonSerializer.SerializeToUtf8Bytes(reply with { Downloads = [] }, Json);
        int remaining = MaxReplyBytes - envelope.Length;
        List<BrowserDownload> rows = [];
        foreach (var row in reply.Downloads)
        {
            if (row == null || row.Id == Guid.Empty || string.IsNullOrWhiteSpace(row.Filename)
                || row.Filename.IndexOfAny(['/', '\\', ':']) >= 0 || !ValidText(row.Filename, 512)
                || string.IsNullOrEmpty(row.State) || !ValidText(row.State, 64)
                || !double.IsFinite(row.Progress)) continue;
            var safe = row with
            {
                State = row.State.ToLowerInvariant(), Progress = Math.Clamp(row.Progress, 0, 100),
                Speed = Math.Max(0, row.Speed), TotalBytes = row.TotalBytes is < 0 ? null : row.TotalBytes,
                DownloadedBytes = Math.Max(0, row.DownloadedBytes),
                Error = ValidText(row.Error, 320) && row.Error?.IndexOfAny(['/', '\\', '@', '=']) < 0
                    ? row.Error : null,
                Sha256 = row.Sha256 is { Length: 64 } hash && hash.All(char.IsAsciiHexDigit) ? hash : null,
                Audio = Codec(row.Audio), Video = Codec(row.Video),
                Duration = row.Duration is > 0 and < double.PositiveInfinity ? row.Duration : null
            };
            remaining -= JsonSerializer.SerializeToUtf8Bytes(safe, Json).Length + (rows.Count == 0 ? 0 : 1);
            if (remaining < 0) break;
            rows.Add(safe);
        }
        return JsonSerializer.SerializeToUtf8Bytes(reply with { Downloads = rows }, Json);
    }

    private static bool ValidText(string? value, int limit) =>
        value is null || (value.Length <= limit && !value.Any(char.IsControl));

    private static string? Codec(string? value) => value is { Length: > 0 and <= 64 } &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_') ? value : null;

    private static bool HttpUrl(string? value) =>
        value is { Length: > 0 } && !value.Any(char.IsControl)
        && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https" && uri.Host.Length > 0 && uri.UserInfo.Length == 0;
}
