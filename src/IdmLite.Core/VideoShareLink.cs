using System.Text.RegularExpressions;

namespace IdmLite.Core;

/// <summary>Normalize explicit public share links at manual input only. The pipe
/// and helper still require a strictly canonical, single-post URL.</summary>
public static class VideoShareLink
{
    public static string Normalize(string url)
    {
        if (url.Length > 4096 || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || url.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c == '\\')) return url;
        // Split before Uri can collapse path traversals or unescape separators.
        var tail = url[8..].Split('#', 2)[0].Split('?', 2);
        var parts = tail[0].Split('/', 2);
        if (parts.Length != 2) return url;
        var host = parts[0].ToLowerInvariant();
        var path = parts[1];
        switch (host)
        {
            case "youtu.be":
                return YouTube(path.EndsWith('/') ? path[..^1] : path, url);
            case "www.youtube.com" or "youtube.com" or "m.youtube.com":
                if (path == "watch" && tail.Length == 2)
                {
                    var ids = tail[1].Split('&').Where(param => param.StartsWith("v=", StringComparison.Ordinal)).ToArray();
                    return ids.Length == 1 ? YouTube(ids[0][2..], url) : url;
                }
                var shortLink = Regex.Match(path, @"^(?:shorts|live)/([A-Za-z0-9_-]{11})/?$");
                return shortLink.Success ? YouTube(shortLink.Groups[1].Value, url) : url;
            case "instagram.com" or "www.instagram.com":
                var reel = Regex.Match(path, @"^reels?/([A-Za-z0-9_-]{1,32})/?$");
                return reel.Success ? $"https://www.instagram.com/reel/{reel.Groups[1].Value}/" : url;
            case "x.com" or "twitter.com" or "mobile.x.com" or "mobile.twitter.com"
                    or "www.twitter.com" or "www.x.com":
                var status = Regex.Match(path, @"^(i/web|[A-Za-z0-9_]{1,15})/status/([0-9]{1,20})(?:/video/1)?/?$");
                var user = status.Groups[1].Value;
                return status.Success ? $"https://x.com/{(user == "i/web" ? "i" : user)}/status/{status.Groups[2].Value}" : url;
            case "tiktok.com" or "m.tiktok.com" or "www.tiktok.com":
                var clip = Regex.Match(path, @"^(@[A-Za-z0-9_][A-Za-z0-9_.]{0,23}/video/[0-9]{1,20})/?$");
                return clip.Success ? $"https://www.tiktok.com/{clip.Groups[1].Value}" : url;
            default:
                return url;
        }
    }

    private static string YouTube(string id, string original) =>
        Regex.IsMatch(id, @"^[A-Za-z0-9_-]{11}$") ? $"https://www.youtube.com/watch?v={id}" : original;
}
