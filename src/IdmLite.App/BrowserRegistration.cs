using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Microsoft.Win32;

namespace IdmLite.App;

internal static class BrowserRegistration
{
    public static string ExtensionDirectory => Path.Combine(AppContext.BaseDirectory, "extension", "chrome");
    public static string InstalledHostPath => Current.HostPath;

    private static readonly BrowserInstall Current = new(Registry.CurrentUser,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "idmLite", "native"));

    public static bool IsRegistered() => Current.IsRegistered();
    public static void Install() => Current.Install();
    public static void Uninstall() => Current.Uninstall();
}

// The test harness supplies a temporary registry root and folder. It never registers a real browser.
internal sealed class BrowserInstall(RegistryKey root, string directory)
{
    internal const string HostName = "com.idmlite.bridge";
    internal const string Origin = "chrome-extension://dedgkbcnjbhkjanolgffmdmjlamefpnc/";
    internal const string FirefoxId = "idmlite@idmlite.local";
    private const string Scheme = @"Software\Classes\idmlite";
    private const string Handler = Scheme + @"\shell\open\command";
    private const string Owner = "URL:idmLite setup";
    private const string HostExe = "IdmLite.NativeHost.exe";
    private static readonly string AppPath = Path.Combine(AppContext.BaseDirectory, "idmLite.exe");
    private static readonly string Payload = Path.Combine(AppContext.BaseDirectory, "native-host");
    private static readonly string Command = $"\"{AppPath}\" --browser-setup \"%1\"";
    private static readonly string[] Metadata = ["app.json", "chrome.json", "firefox.json"];
    private static readonly Dictionary<string, string> Browsers = new()
    {
        [@"Software\Google\Chrome\NativeMessagingHosts\" + HostName] = "chrome.json",
        [@"Software\Microsoft\Edge\NativeMessagingHosts\" + HostName] = "chrome.json",
        [@"Software\Mozilla\NativeMessagingHosts\" + HostName] = "firefox.json"
    };
    internal string HostPath => Path.Combine(directory, HostExe);
    internal static string ShippedHostPath => Path.Combine(Payload, HostExe);
    private string Config => Path.Combine(directory, "app.json");

    private string? Value(string path)
    {
        using var key = root.OpenSubKey(path);
        return key?.GetValue("") as string;
    }

    private bool OwnsConfig()
    {
        if (!File.Exists(Config)) return false;
        using var json = JsonDocument.Parse(File.ReadAllBytes(Config));
        return json.RootElement.TryGetProperty("appPath", out var path) &&
            string.Equals(path.GetString(), AppPath, StringComparison.OrdinalIgnoreCase);
    }

    public bool IsRegistered()
    {
        try
        {
            return File.Exists(HostPath) && OwnsConfig() && Value(Handler) == Command &&
                Browsers.All(entry => Value(entry.Key) == Path.Combine(directory, entry.Value) &&
                    File.Exists(Path.Combine(directory, entry.Value)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
                                  or InvalidOperationException or System.Security.SecurityException) { return false; }
    }

    private static void CheckDirectory(string path)
    {
        if (Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Unexpected directory link: " + path);
    }

    private void CheckOwnership()
    {
        CheckDirectory(Path.GetDirectoryName(directory)!);
        CheckDirectory(directory);
        if (Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any() && !OwnsConfig())
            throw new IOException("Another idmLite installation owns " + directory);
        foreach (var (key, file) in Browsers)
            if (Value(key) is { } value && value != Path.Combine(directory, file)) throw new IOException(key);
        using var scheme = root.OpenSubKey(Scheme);
        if (scheme != null && (Value(Scheme) != Owner || Value(Handler) != Command))
            throw new IOException("idmlite:// is already registered.");
    }

    public void Install()
    {
        if (!File.Exists(Path.Combine(Payload, HostExe)) ||
            !File.Exists(Path.Combine(BrowserRegistration.ExtensionDirectory, "manifest.json")) ||
            !File.Exists(AppPath)) throw new FileNotFoundException("Missing idmLite browser package: " + Payload);
        CheckOwnership();
        if (OwnsConfig()) Uninstall();
        if (Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any())
            throw new IOException(directory);
        Directory.CreateDirectory(directory);
        try
        {
            Write("app.json", new { appPath = AppPath });
            File.Copy(ShippedHostPath, HostPath);
            Write("chrome.json", new { name = HostName, description = "idmLite", path = HostPath,
                type = "stdio", allowed_origins = new[] { Origin } });
            Write("firefox.json", new { name = HostName, description = "idmLite", path = HostPath,
                type = "stdio", allowed_extensions = new[] { FirefoxId } });
            using (var scheme = root.CreateSubKey(Scheme))
            {
                scheme.SetValue("", Owner);
                scheme.SetValue("URL Protocol", "");
            }
            using (var command = root.CreateSubKey(Handler)) command.SetValue("", Command);
            foreach (var (key, file) in Browsers)
            {
                using var browser = root.CreateSubKey(key);
                browser.SetValue("", Path.Combine(directory, file));
            }
            if (!IsRegistered()) throw new IOException("Native registration failed.");
        }
        catch
        {
            if (OwnsConfig()) Uninstall();
            throw;
        }
    }

    private void Write(string name, object value)
    {
        using var file = new FileStream(Path.Combine(directory, name), FileMode.CreateNew);
        JsonSerializer.Serialize(file, value);
    }

    public void Uninstall()
    {
        CheckDirectory(Path.GetDirectoryName(directory)!);
        CheckDirectory(directory);
        if (File.Exists(Config) && !OwnsConfig()) return;
        if (!File.Exists(Config) && Value(Handler) != Command) return;
        foreach (var (key, file) in Browsers)
            if (Value(key) == Path.Combine(directory, file)) root.DeleteSubKey(key, false);
        if (Value(Scheme) == Owner && (Value(Handler) is null || Value(Handler) == Command))
            root.DeleteSubKeyTree(Scheme, false);
        if (!Directory.Exists(directory)) return;

        // app.json is the running bridge's stop signal. Only remove files supplied by this package.
        foreach (var name in Metadata) RemoveFile(Path.Combine(directory, name));
        RemoveFile(HostPath);
        if (Directory.Exists(Payload))
        {
            foreach (var file in Directory.EnumerateFiles(Payload, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(directory, Path.GetRelativePath(Payload, file));
                for (var parent = Path.GetDirectoryName(target); parent != null && parent != directory;
                     parent = Path.GetDirectoryName(parent)) CheckDirectory(parent);
                RemoveFile(target);
            }
            foreach (var path in Directory.EnumerateDirectories(Payload, "*", SearchOption.AllDirectories)
                         .OrderByDescending(path => path.Length))
                RemoveEmpty(Path.Combine(directory, Path.GetRelativePath(Payload, path)));
        }
        RemoveEmpty(directory);
    }

    private static void RemoveEmpty(string path)
    {
        CheckDirectory(path);
        if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any()) Directory.Delete(path);
    }

    private static void RemoveFile(string path)
    {
        if (!File.Exists(path)) return;
        for (int retry = 0; ; retry++)
        {
            try { File.Delete(path); return; }
            catch (Exception e) when (retry < 30 && e is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(100);
            }
        }
    }
}
