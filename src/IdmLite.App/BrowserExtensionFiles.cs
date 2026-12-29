using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace IdmLite.App;

// Browser registrations refer to unpacked folders. Keep those folders at a
// per-user location, independent of the versioned ZIP and the native host.
internal sealed class BrowserExtensionFiles(string source, string target)
{
    private static readonly string[] Browsers = ["chrome", "firefox"];
    private string Inventory => Path.Combine(target, "idmLite-files.json");
    internal string Chrome => Path.Combine(target, "chrome");
    internal string Firefox => Path.Combine(target, "firefox");

    internal static void RejectLink(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Unexpected link: " + path);
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
    }

    internal static bool FilesEqual(string first, string second)
    {
        RejectLink(first);
        RejectLink(second);
        using var file = File.OpenRead(first);
        if (!File.Exists(second)) return false;
        using var other = File.OpenRead(second);
        return file.Length == other.Length && SHA256.HashData(file).AsSpan().SequenceEqual(SHA256.HashData(other));
    }

    private string[] ReadInventory()
    {
        RejectLink(Path.GetDirectoryName(target)!);
        RejectLink(target);
        RejectLink(Inventory);
        foreach (var browser in Browsers) RejectLink(Path.Combine(target, browser));
        if (!File.Exists(Inventory)) return [];
        var list = JsonSerializer.Deserialize<string[]>(File.ReadAllBytes(Inventory)) ?? throw new InvalidDataException();
        foreach (var item in list)
        {
            // Only files directly in the two browser folders can belong to us.
            if (string.IsNullOrEmpty(item) || item.Split('/') is not ["chrome" or "firefox", var name] ||
                name is "" or "." or ".." || name.Contains('\\') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException();
        }
        return list;
    }

    internal bool Sync()
    {
        var previous = ReadInventory();
        RejectLink(source);
        var files = new List<string>();
        foreach (string browser in Browsers)
        {
            var folder = Path.Combine(source, browser);
            RejectLink(folder);
            if (!File.Exists(Path.Combine(folder, "manifest.json"))) throw new FileNotFoundException(folder);
            foreach (var file in Directory.EnumerateFiles(folder).Order(StringComparer.Ordinal))
            {
                RejectLink(file);
                var item = browser + "/" + Path.GetFileName(file);
                var destination = Path.Combine(target, item);
                RejectLink(destination);
                if (File.Exists(destination) && !previous.Contains(item, StringComparer.OrdinalIgnoreCase))
                    throw new IOException(destination);
                files.Add(item);
            }
        }
        bool changed = !files.SequenceEqual(previous);
        Directory.CreateDirectory(Chrome);
        Directory.CreateDirectory(Firefox);
        // Record both generations until every atomic file replacement has succeeded.
        if (changed) WriteInventory(files.Union(previous).ToArray());
        foreach (var item in files)
        {
            string from = Path.Combine(source, item), to = Path.Combine(target, item);
            if (FilesEqual(from, to)) continue;
            Replace(to, tmp => File.Copy(from, tmp));
            changed = true;
        }
        foreach (var obsolete in previous.Except(files, StringComparer.OrdinalIgnoreCase))
            File.Delete(Path.Combine(target, obsolete));
        if (changed) WriteInventory(files.ToArray());
        return changed;
    }

    private void WriteInventory(string[] list) =>
        Replace(Inventory, tmp => File.WriteAllBytes(tmp, JsonSerializer.SerializeToUtf8Bytes(list)));

    private static void Replace(string path, Action<string> write)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            write(temp);
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }

    internal void Remove()
    {
        var files = ReadInventory();
        if (!File.Exists(Inventory)) return;
        foreach (var item in files) File.Delete(Path.Combine(target, item));
        File.Delete(Inventory);
        foreach (var folder in new[] { Chrome, Firefox, target })
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }
}
