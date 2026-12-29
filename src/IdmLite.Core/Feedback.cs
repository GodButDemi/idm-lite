using System.Net.Mail;
using System.Text;
using System.Text.Json;

namespace IdmLite.Core;

// BURAYI DOLDUR — FormSubmit için alıcı adresi yeterlidir. İsteğe bağlı ApiKey
// alanına yalnızca herkese açık form kimliğini yazın. Gizli anahtar kullanmayın.
public static class FeedbackConfig
{
    public const string Recipient = "mucahithoscan@gmail.com";
    public const string ApiKey = "";

    internal static Uri Endpoint => new("https://formsubmit.co/ajax/" +
        (string.IsNullOrWhiteSpace(ApiKey) ? Recipient : Uri.EscapeDataString(ApiKey)));
}

// The UI freezes one immutable message before sending. Preview, JSON and both
// fallback actions use this snapshot, including the same optional log excerpt.
public sealed record FeedbackMessage(string Category, string Description, string? Email = null,
    string? Version = null, string? Windows = null, string? Log = null)
{
    public bool IsValid => !string.IsNullOrWhiteSpace(Category) &&
        !string.IsNullOrWhiteSpace(Description) && Description.Length <= 4000 &&
        (string.IsNullOrWhiteSpace(Email) || (Email.Trim().Length <= 254 && !Email.Any(char.IsControl)
            && MailAddress.TryCreate(Email.Trim(), out var parsed) && parsed.Address == Email.Trim()));

    private const string Subject = "idmLite feedback";

    internal Dictionary<string, string> Fields()
    {
        var fields = new Dictionary<string, string>
        {
            ["_subject"] = Subject,
            ["category"] = Category,
            ["message"] = Description.Trim()
        };
        if (!string.IsNullOrWhiteSpace(Email)) fields["email"] = Email.Trim();
        if (!string.IsNullOrWhiteSpace(Version)) fields["version"] = Version;
        if (!string.IsNullOrWhiteSpace(Windows)) fields["windows"] = Windows;
        if (!string.IsNullOrWhiteSpace(Log)) fields["log"] = Log;
        return fields;
    }

    public string Summary => FormatSummary(false);

    public string FormatSummary(bool english)
    {
        static string Label(string key, bool en) => key switch
        {
            "_subject" => en ? "Subject" : "Konu",
            "category" => en ? "Category" : "Kategori",
            "message" => en ? "Description" : "Açıklama",
            "email" => en ? "Email" : "E-posta",
            "version" => en ? "Version" : "Sürüm",
            "windows" => "Windows",
            "log" => en ? "Log" : "Günlük",
            _ => key
        };
        return string.Join("\r\n", Fields().Select(pair => $"{Label(pair.Key, english)}: {pair.Value}"));
    }

    public string Mailto => GetMailto(false);

    public string GetMailto(bool english) =>
        $"mailto:{FeedbackConfig.Recipient}?subject={Uri.EscapeDataString(Subject)}&body=" +
        Uri.EscapeDataString(FormatSummary(english));

    public void CopyTo(Action<string> setText, bool english = false) => setText(FormatSummary(english));
}

public interface IFeedbackSender
{
    Task<bool> SendAsync(FeedbackMessage message, CancellationToken cancellationToken = default);
}

public sealed class FormSubmitSender : IFeedbackSender
{
    // Do not forward the body to a redirect target. Do not share download cookies.
    private static readonly HttpClient SharedClient = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(20),
        MaxResponseContentBufferSize = 64 * 1024
    };

    private readonly HttpClient _client;
    public FormSubmitSender() : this(SharedClient) { }
    internal FormSubmitSender(HttpClient client) => _client = client;

    public async Task<bool> SendAsync(FeedbackMessage message, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, FeedbackConfig.Endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(message.Fields()), Encoding.UTF8, "application/json")
        };
        request.Headers.Accept.ParseAdd("application/json");
        using var response = await _client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return false;
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancellationToken)
            .ConfigureAwait(false));
        if (body.RootElement.ValueKind != JsonValueKind.Object ||
            !body.RootElement.TryGetProperty("success", out var success)) return false;
        return success.ValueKind == JsonValueKind.True ||
            success.ValueKind == JsonValueKind.String &&
            string.Equals(success.GetString(), "true", StringComparison.OrdinalIgnoreCase);
    }
}

public enum FeedbackResult { Sent, Failed, Blocked, Invalid }

public sealed class FeedbackService(IFeedbackSender sender, TimeProvider? clock = null)
{
    // Reopening the feedback window must not reset the cooldown.
    public static FeedbackService Shared { get; } = new(new FormSubmitSender());

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly object _gate = new();
    private long? _lastAttempt;
    private bool _sending;

    public TimeSpan RetryAfter
    {
        get
        {
            lock (_gate)
            {
                if (_lastAttempt is not long start) return TimeSpan.Zero;
                var remaining = TimeSpan.FromSeconds(30) - _clock.GetElapsedTime(start);
                return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
            }
        }
    }

    public async Task<FeedbackResult> SendAsync(FeedbackMessage message, CancellationToken cancellationToken = default)
    {
        if (!message.IsValid) return FeedbackResult.Invalid;
        lock (_gate)
        {
            if (_sending || RetryAfter > TimeSpan.Zero) return FeedbackResult.Blocked;
            _lastAttempt = _clock.GetTimestamp();
            _sending = true;
        }
        try
        {
            bool accepted = await sender.SendAsync(message, cancellationToken).ConfigureAwait(false);
            return accepted ? FeedbackResult.Sent : FeedbackResult.Failed;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            return FeedbackResult.Failed;
        }
        finally
        {
            lock (_gate) _sending = false;
        }
    }
}
