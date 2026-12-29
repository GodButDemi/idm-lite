namespace IdmLite.Browser;

public readonly record struct BrowserStatus(bool Registered, bool PingReceived, bool Connected);

public sealed class OnboardingState(string version, string? shownVersion = null, string? pingVersion = null,
    bool hidden = false)
{
    // The extension sends one heartbeat every five seconds. A missed ping is not a disconnect.
    private static readonly TimeSpan HeartbeatTimeout = TimeSpan.FromSeconds(15);
    private DateTimeOffset? _lastPing;

    public string? ShownVersion { get; private set; } = shownVersion;
    public string? PingVersion { get; private set; } = pingVersion;
    public bool Hidden { get; set; } = hidden;
    public bool Requested { get; private set; }

    public void Ping(DateTimeOffset now) => _lastPing = now;
    public void Request() => Requested = true;

    public bool ShouldOpen(bool downloading) => !downloading && (Requested ||
        (!Hidden && (ShownVersion != version || (_lastPing.HasValue && PingVersion != version))));

    // A ping received while the guide is already visible counts as showing it.
    public void MarkShown()
    {
        Requested = false;
        ShownVersion = version;
        if (_lastPing.HasValue) PingVersion = version;
    }

    public BrowserStatus Status(bool registered, DateTimeOffset now) => new(registered, _lastPing.HasValue,
        registered && _lastPing is { } ping && now >= ping && now - ping < HeartbeatTimeout);

    public void Unregistered()
    {
        _lastPing = null;
        Requested = false;
    }
}
