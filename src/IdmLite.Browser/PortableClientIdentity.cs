using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace IdmLite.Browser;

// The desktop accepts the packaged Chrome file helper, never a general Python process.
// All launch evidence comes from the connected process handle and our installation.
internal static class PortableClientIdentity
{
    private const string Host = "com.idmlite.files.portable";

    internal static bool Matches(string home, string app, string image, string[] args)
    {
        string runtime = Path.Combine(home, "runtime", "python.exe");
        string script = Path.Combine(home, "yerel", "dosya.py");
        if (args is not [_, "-I", "-B", "-X", "utf8", _, _]
            || !Same(Path.GetFileName(app), "idmLite.exe")
            || !Same(image, runtime) || !Same(args[0], runtime) || !Same(args[5], script)
            || !Regex.IsMatch(args[6], @"\Achrome-extension://[a-p]{32}/\z")) return false;

        try
        {
            var manifest = Read(Path.Combine(home, "yerel", Host + ".json"));
            if (manifest.GetProperty("name").GetString() != Host
                || manifest.GetProperty("type").GetString() != "stdio"
                || !Same(manifest.GetProperty("path").GetString(), Path.Combine(home, "yerel", "dosya.cmd"))
                || manifest.GetProperty("allowed_origins") is not { ValueKind: JsonValueKind.Array } origins
                || origins.GetArrayLength() != 1 || origins[0].GetString() != args[6]
                || !Same(Read(Path.Combine(home, "native", "app.json")).GetProperty("appPath").GetString(), app))
                return false;

            var shipped = Path.Combine(Path.GetDirectoryName(app)!, "Video");
            foreach (var name in new[] { "runtime/python.exe", "runtime/python314._pth", "runtime/python314.dll",
                         "runtime/python314.zip", "yerel/dosya.cmd", "yerel/dosya.py", "yerel/masaustu.py",
                         "yerel/social.py" })
            {
                using var actual = Open(Path.Combine(home, name));
                using var expected = Open(Path.Combine(shipped, name));
                if (actual.Length == 0 || actual.Length != expected.Length
                    || !SHA256.HashData(actual).AsSpan().SequenceEqual(SHA256.HashData(expected))) return false;
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException or CryptographicException or JsonException or InvalidOperationException
            or KeyNotFoundException or System.Security.SecurityException)
        {
            return false;
        }
    }

    private static bool Same(string? a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static FileStream Open(string path)
    {
        for (string? part = Path.GetFullPath(path); part != null; part = Path.GetDirectoryName(part))
            if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Unexpected link in helper installation.");
        return File.OpenRead(path);
    }

    private static JsonElement Read(string path)
    {
        using var file = Open(path);
        if (file.Length is 0 or > 16384) throw new InvalidDataException();
        return JsonSerializer.Deserialize<JsonElement>(file);
    }

    // Windows 10/11 ProcessCommandLineInformation returns a counted UTF-16
    // UNICODE_STRING in our buffer. No access to the client's memory is needed.
    internal static string[] ReadArguments(SafeProcessHandle process)
    {
        const int commandLineInformation = 60;
        const int capacity = 65536 + 32;
        var buffer = Marshal.AllocHGlobal(capacity);
        try
        {
            if (NtQueryInformationProcess(process, commandLineInformation, buffer, capacity, out int used) != 0
                || used < IntPtr.Size * 2 || used > capacity) return [];
            int size = (ushort)Marshal.ReadInt16(buffer);
            var value = Marshal.ReadIntPtr(buffer, IntPtr.Size);
            long offset = value.ToInt64() - buffer.ToInt64();
            if (size == 0 || size % 2 != 0 || offset < IntPtr.Size * 2 || offset > used - size) return [];
            var text = Marshal.PtrToStringUni(value, size / 2);
            if (text.Contains('\0')) return [];
            var argv = CommandLineToArgvW(text, out int count);
            if (argv == IntPtr.Zero) return [];
            try
            {
                return Enumerable.Range(0, count)
                    .Select(i => Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv, i * IntPtr.Size)) ?? "")
                    .ToArray();
            }
            finally { LocalFree(argv); }
        }
        catch (EntryPointNotFoundException) { return []; }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(SafeProcessHandle process, int informationClass,
        IntPtr buffer, int size, out int used);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr CommandLineToArgvW(string commandLine, out int count);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);
}
