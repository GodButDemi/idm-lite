using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace IdmLite.App;

// One portable Chrome registration shared with KUR.cmd. Never replace an
// existing working installation implicitly or start a script at app startup.
internal static class PortableSetup
{
    private static readonly string Bundle = AppContext.BaseDirectory;
    internal static bool Enabled => File.Exists(Path.Combine(Bundle, "Video", "desktop.json"));
    private static readonly string Home = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "idmLiteVideo");
    private static readonly string Setup = Path.Combine(Home, "setup.json");
    private static readonly string Receipt = Path.Combine(Home, "bridge.json");
    private static readonly string Settings = Path.Combine(Home, "native", "app.json");
    private static readonly string Host = Path.Combine(Home, "yerel", "dosya.cmd");
    private static readonly string App = Path.Combine(Bundle, "idmLite.exe");
    private static bool Same(string? first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
    private static JsonElement Read(string path)
    {
        var file = new FileInfo(path);
        if (file.Length > 16384 || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Unexpected setup file.");
        return JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(path));
    }

    internal static string ChromeDirectory
    {
        get
        {
            try
            {
                var path = Read(Setup).GetProperty("chromePath").GetString();
                if (path != null && Path.IsPathFullyQualified(path) && !path.StartsWith(@"\\", StringComparison.Ordinal)
                    && Same(Path.GetFileName(path), "chrome") && File.Exists(Path.Combine(path, "manifest.json")))
                    return path;
            }
            catch (Exception) { }
            return Path.Combine(Home, "chrome");
        }
    }

    private static Version? ReadVersion(string file, string field)
    {
        try
        {
            var raw = Read(file).GetProperty(field).GetString();
            return Version.TryParse(raw, out var version) && version.Build >= 0 && version.Revision < 0
                && version.ToString(3) == raw ? version : null;
        }
        catch (Exception) { return null; }
    }

    internal static Version? BundledExtension => !Enabled ? null :
        ReadVersion(Path.Combine(Bundle, "extension", "chrome", "manifest.json"), "version");
    internal static Version? InstalledExtension => !Enabled || !File.Exists(Setup) ? null :
        ReadVersion(Path.Combine(ChromeDirectory, "manifest.json"), "version");
    internal static Version? HelperVersion => !Enabled ? null : ReadVersion(Setup, "extensionVersion");
    internal static bool VideoReady()
    {
        try
        {
            return Enabled && Read(Setup).GetProperty("videoReady").GetBoolean()
                && File.Exists(Path.Combine(Home, "runtime", "python.exe"))
                && File.Exists(Path.Combine(Home, "tools", "ffmpeg.exe"))
                && File.Exists(Path.Combine(Home, "tools", "ffprobe.exe"))
                && File.Exists(Path.Combine(Home, "yerel", "indir.py"));
        }
        catch (Exception) { return false; }
    }

    internal static bool Registered()
    {
        try
        {
            const string key = @"HKEY_CURRENT_USER\Software\Google\Chrome\NativeMessagingHosts\com.idmlite.files.portable";
            string manifest = Path.Combine(Home, "yerel", "com.idmlite.files.portable.json");
            return Same(Registry.GetValue(key, "", null) as string, manifest)
                && Same(Read(manifest).GetProperty("path").GetString(), Host)
                && File.Exists(Path.Combine(Home, "yerel", "dosya.py"))
                && File.Exists(Path.Combine(Home, "runtime", "python.exe"))
                && Read(Receipt).GetProperty("helper").GetString() == "dosya"
                && Read(Setup).GetProperty("filesReady").GetBoolean()
                && Same(Read(Settings).GetProperty("appPath").GetString(), App) && File.Exists(Host)
                && Read(Setup).GetProperty("version").GetString() == AboutDialog.AppVersion;
        }
        catch (Exception) { return false; }
    }

    private static string Hash(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static void Replace(string path, byte[] bytes)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                output.Write(bytes);
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }

    internal static string? Check(bool repair)
    {
        if (!File.Exists(Setup)) return null;
        try
        {
            var setup = Read(Setup);
            if (setup.GetProperty("version").GetString() != AboutDialog.AppVersion) return "TxtBundleRepair";
            if (repair && !Registered() && File.Exists(Receipt) && File.Exists(Settings))
            {
                var receipt = Read(Receipt);
                string? old = receipt.GetProperty("appPath").GetString();
                string? digest = receipt.GetProperty("sha256").GetString();
                if (old != null && !Same(old, App) && Path.IsPathFullyQualified(old)
                    && Same(Path.GetPathRoot(old), Path.GetPathRoot(App)!)
                    && Same(Path.GetFileName(old), "idmLite.exe") && !File.Exists(old)
                    && Same(Read(Settings).GetProperty("appPath").GetString(), old)
                    && !File.GetAttributes(Home).HasFlag(FileAttributes.ReparsePoint)
                    && !File.GetAttributes(Path.GetDirectoryName(Settings)!).HasFlag(FileAttributes.ReparsePoint)
                    && receipt.GetProperty("helper").GetString() == "dosya"
                    && Same(digest, Hash(App)))
                {
                    byte[] backup = File.ReadAllBytes(Receipt);
                    Replace(Receipt, JsonSerializer.SerializeToUtf8Bytes(new { appPath = App, sha256 = digest, helper = "dosya" }));
                    try { Replace(Settings, JsonSerializer.SerializeToUtf8Bytes(new { appPath = App })); }
                    catch { Replace(Receipt, backup); throw; }
                }
            }
            if (!Registered() || InstalledExtension != BundledExtension || HelperVersion != BundledExtension)
                return "TxtBundleRepair";
            return VideoReady() ? null : "TxtBundlePartial";
        }
        catch (Exception) { return "TxtBundleRepair"; }
    }

    internal static async Task RunAsync(bool install)
    {
        string path = Path.Combine(Bundle, install ? "KUR.cmd" : "KALDIR.cmd");
        if (!File.Exists(path)) throw new FileNotFoundException(Presentation.Text("TxtBundleFailed"));
        using var process = Process.Start(new ProcessStartInfo(path)
        {
            WorkingDirectory = Bundle, UseShellExecute = true
        }) ?? throw new IOException(Presentation.Text("TxtBundleFailed"));
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new IOException(Presentation.Text("TxtBundleFailed"));
    }
}
