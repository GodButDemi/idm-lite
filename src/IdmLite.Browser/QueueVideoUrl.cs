using System.Text.RegularExpressions;

namespace IdmLite.Shared;

// Linked into the bridge and the optional provider. Match the original string,
// before Uri normalization can turn a traversal or alternate host into a match.
internal static partial class QueueVideoUrl
{
    internal static bool Accepts(string? url, int? height) =>
        url is { Length: <= 128 } && Canonical().IsMatch(url) &&
        (height == null || height is > 0 and <= 16384 && url.StartsWith("https://www.youtube.com/", StringComparison.Ordinal));

    [GeneratedRegex(@"\Ahttps://(?:www\.youtube\.com/watch\?v=[A-Za-z0-9_-]{11}|" +
        @"x\.com/[A-Za-z0-9_]{1,15}/status/[0-9]{1,20}|" +
        @"www\.instagram\.com/reel/[A-Za-z0-9_-]{1,32}/|" +
        @"www\.tiktok\.com/@[A-Za-z0-9_][A-Za-z0-9_.]{0,23}/video/[0-9]{1,20})\z")]
    private static partial Regex Canonical();
}
