using System.Runtime.InteropServices;
using IdmLite.Browser;

namespace IdmLite.NativeHost;

internal static class Program
{
    private static async Task<int> Main()
    {
        if (OperatingSystem.IsWindows())
        {
            // Do not pass the browser's native messaging pipes to the WPF process.
            foreach (int standardHandle in new[] { -10, -11, -12 }) // stdin, stdout, stderr
            {
                var handle = GetStdHandle(standardHandle);
                if (handle != 0 && handle != -1 && !SetHandleInformation(handle, 1, 0)) return 1;
            }
        }

        var directory = AppContext.BaseDirectory;
        var config = Path.Combine(directory, "app.json");
        var installed = File.Exists(config);
        try
        {
            // A browser can keep stdin idle indefinitely. Exit on uninstall even
            // when a synchronous console read cannot be cancelled on Windows.
            var pump = Task.Run(() => new NativeBridge(directory).RunAsync(
                Console.OpenStandardInput(), Console.OpenStandardOutput()));
            while (installed && !pump.IsCompleted)
            {
                await Task.WhenAny(pump, Task.Delay(350));
                if (!File.Exists(config)) return 0;
            }
            await pump;
            return 0;
        }
        catch (IOException)
        {
            // The browser closed its port. Never write diagnostics to stdout.
            return 1;
        }
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetStdHandle(int nStdHandle);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetHandleInformation(nint handle, uint mask, uint flags);
}
