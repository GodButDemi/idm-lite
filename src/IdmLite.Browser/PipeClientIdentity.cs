using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace IdmLite.Browser;

// PipeOptions.CurrentUserOnly scopes the account. This also verifies the client
// process selected by Windows, never a PID or path supplied in the message.
internal sealed class PipeClientIdentity : IDisposable
{
    private const uint QueryLimitedInformation = 0x1000;
    private const uint Synchronize = 0x100000;
    private const uint WaitTimeout = 258;
    private readonly string _registered;
    private readonly string? _portableHome;
    private readonly string _shipped;
    private readonly Dictionary<uint, SafeProcessHandle> _verified = [];

    public PipeClientIdentity(string registered, string shipped, bool production)
    {
        _registered = LocalPath(registered);
        _shipped = LocalPath(shipped);
        // The unified extension has its own HKCU registration. Keep the
        // self-contained host checks separate from the portable helper.
        if (production)
            _portableHome = LocalPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "idmLiteVideo"));
        if (production && (Equal(_registered, _shipped)
            || !Equal(Path.GetFileName(_registered), "IdmLite.NativeHost.exe")
            || !Equal(Path.GetFileName(_shipped), "IdmLite.NativeHost.exe")))
            throw new ArgumentException("Expected separate installed and shipped native host paths.");
    }

    private static string LocalPath(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal)
            || path.StartsWith("//", StringComparison.Ordinal))
            throw new ArgumentException("Expected an absolute local executable path.", nameof(path));
        return Path.GetFullPath(path);
    }

    private static bool Equal(string left, string right) => left.Equals(right, StringComparison.OrdinalIgnoreCase);

    // A user-scoped pipe alone does not establish that the receiver is our registered desktop app.
    internal static bool IsRegisteredServer(NamedPipeClientStream pipe, string appPath)
    {
        if (!OperatingSystem.IsWindows() || !GetNamedPipeServerProcessId(pipe.SafePipeHandle, out uint pid)
            || pid == 0) return false;
        using var process = OpenProcess(QueryLimitedInformation | Synchronize, false, pid);
        int size = 32768;
        var path = new StringBuilder(size);
        return !process.IsInvalid && QueryFullProcessImageNameW(process, 0, path, ref size)
            && Equal(LocalPath(path.ToString()), LocalPath(appPath))
            && WaitForSingleObject(process, 0) == WaitTimeout;
    }

    internal bool Accepts(NamedPipeServerStream pipe)
    {
        if (!OperatingSystem.IsWindows() || !GetNamedPipeClientProcessId(pipe.SafePipeHandle, out uint pid)
            || pid == 0) return false;
        lock (_verified)
        {
            // Keep a handle to the exact verified process. A reused PID does not
            // inherit the previous process's approval after its handle signals.
            foreach (var pair in _verified.ToArray())
            {
                if (WaitForSingleObject(pair.Value, 0) == WaitTimeout) continue;
                _verified.Remove(pair.Key);
                pair.Value.Dispose();
            }
            if (_verified.ContainsKey(pid)) return true;
            if (_verified.Count >= 32) return false;

            var process = OpenProcess(QueryLimitedInformation | Synchronize, false, pid);
            try
            {
                int size = 32768;
                var path = new StringBuilder(size);
                if (process.IsInvalid || !QueryFullProcessImageNameW(process, 0, path, ref size)
                    || !TrustedClient(process, LocalPath(path.ToString()))
                    || WaitForSingleObject(process, 0) != WaitTimeout) return false;
                _verified.Add(pid, process);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException or CryptographicException)
            {
                return false;
            }
            finally
            {
                if (!_verified.ContainsKey(pid)) process.Dispose();
            }
        }
    }

    private bool TrustedClient(SafeProcessHandle process, string image)
    {
        if (SameImage(image)) return true;
        if (_portableHome is not { } home || Environment.ProcessPath is not { } app) return false;
        return Equal(image, Path.Combine(home, "runtime", "python.exe"))
            && PortableClientIdentity.Matches(home, app, image, PortableClientIdentity.ReadArguments(process));
    }

    private bool SameImage(string installedPath)
    {
        if (!Equal(installedPath, _registered) && (_portableHome == null
            || !Equal(installedPath, Path.Combine(_portableHome, "native", "IdmLite.NativeHost.exe"))))
            return false;
        if ((File.GetAttributes(installedPath) & FileAttributes.ReparsePoint) != 0
            || (File.GetAttributes(_shipped) & FileAttributes.ReparsePoint) != 0)
            return false;
        // A self-contained single-file host includes its managed payload in this comparison.
        using var installed = File.OpenRead(installedPath);
        using var shipped = File.OpenRead(_shipped);
        return installed.Length > 0 && installed.Length == shipped.Length
            && SHA256.HashData(installed).AsSpan().SequenceEqual(SHA256.HashData(shipped));
    }

    public void Dispose()
    {
        foreach (var handle in _verified.Values) handle.Dispose();
        _verified.Clear();
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint processId);

    [DllImport("kernel32.dll")]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint processId);

    [DllImport("kernel32.dll")]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags,
        StringBuilder path, ref int length);

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);
}
