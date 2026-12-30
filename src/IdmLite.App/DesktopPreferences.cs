using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace IdmLite.App;

internal enum SetupPrompt { None, Hint, Window }

internal static class SetupInvitation
{
    internal static SetupPrompt Select(bool requested, bool empty, bool pingReceived) =>
        requested ? SetupPrompt.Window : empty && !pingReceived ? SetupPrompt.Hint : SetupPrompt.None;
}

// The Run value is per Windows account. Carrying a config.json to another PC
// must never enable startup on that PC.
internal static class WindowsStartup
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "idmLite";
    private static string Command => MakeCommand(Path.Combine(AppContext.BaseDirectory, "idmLite.exe"));
    internal static string MakeCommand(string path) => $"\"{path}\" --tray";
    internal static bool? OwnedState(object? value, string expected) =>
        value == null ? false : value is string s && s.Equals(expected, StringComparison.OrdinalIgnoreCase) ? true : null;

    [SupportedOSPlatform("windows")]
    internal static bool? Read()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key);
            return OwnedState(key?.GetValue(Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames), Command);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return null;
        }
    }

    [SupportedOSPlatform("windows")]
    internal static void Write(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        if (OwnedState(key.GetValue(Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames), Command) == null)
            throw new IOException(Name);
        if (enabled)
        {
            if (Command.Length > 260) throw new PathTooLongException();
            key.SetValue(Name, Command, RegistryValueKind.String);
        }
        else key.DeleteValue(Name, throwOnMissingValue: false);
    }
}

internal sealed record PublishedVersion(Version Version, string Sha256, Version Desktop, Version Extension)
{
    // The ZIP, Windows binary and browser helper can be released independently.
    internal bool NeedsDesktop(Version installed) => Desktop > installed;
    internal bool NeedsExtension(Version? installed) => installed != null && Extension > installed;

    private static Version Component(JsonElement root, string key, Version fallback)
    {
        if (!root.TryGetProperty(key, out var value)) return fallback;
        if (value.ValueKind != JsonValueKind.String ||
            !System.Version.TryParse(value.GetString(), out var number) || number.Build < 0 ||
            number.Revision >= 0 || number.ToString(3) != value.GetString())
            throw new InvalidDataException();
        return number;
    }

    internal const string Site = "https://godbutdemi.github.io/idm-lite/";
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 4096 };

    internal static async Task<PublishedVersion> FetchAsync(HttpClient? client = null)
    {
        using var response = await (client ?? Client).GetAsync(Site + "version.json").ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK) throw new HttpRequestException();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("version", out var number) || number.ValueKind != JsonValueKind.String ||
            !System.Version.TryParse(number.GetString(), out var version) || version.Build < 0 ||
            version.Revision >= 0 || number.GetString() != version.ToString(3) ||
            !root.TryGetProperty("sha256", out var hash) || hash.ValueKind != JsonValueKind.String ||
            hash.GetString() is not { Length: 64 } sha || !sha.All(Uri.IsHexDigit))
            throw new InvalidDataException();
        return new PublishedVersion(version, sha, Component(root, "desktopVersion", version),
            Component(root, "extensionVersion", version));
    }
}
