using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using IdmLite.Core;

namespace IdmLite.App;

public partial class App : Application
{
    private Mutex? _instance;
    private bool _ownsMutex;
    internal static bool SmartAppControlEnabled { get; private set; }

    private static bool ReadSmartAppControl()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CI\Policy", writable: false);
            // Only DWORD 1 denotes enforcement. 0 is off and 2 is evaluation.
            return key?.GetValue("VerifiedAndReputablePolicyState", null,
                RegistryValueOptions.DoNotExpandEnvironmentNames) is 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // No diagnostic should interrupt startup or claim a policy is enforced without evidence.
            return false;
        }
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool smoke = Array.Exists(e.Args, arg => arg == "--smoke-test");
        bool preview = Array.Exists(e.Args, arg => arg == "--screenshot");
        bool bridgeTest = e.Args is ["--browser-smoke-test"];
        bool manualTest = e.Args is ["--manual-smoke-test"];
        bool videoTest = Array.Exists(e.Args, arg => arg == "--video-smoke-test");
        smoke |= preview || bridgeTest || manualTest || videoTest;
        try
        {
            int videoPort = 0;
            if (videoTest && (e.Args.Length != 2 || e.Args[0] != "--video-smoke-test" ||
                !int.TryParse(e.Args[1], NumberStyles.None, CultureInfo.InvariantCulture, out videoPort) ||
                videoPort is < 1024 or > 65535))
                throw new ArgumentException("Expected --video-smoke-test <port> (1024–65535).");

            if (e.Args is ["--uninstall-browser-host"])
            {
                BrowserRegistration.Uninstall();
                if (WindowsStartup.Read() == true) WindowsStartup.Write(false);
                Shutdown();
                return;
            }
            string? temporary = smoke ? Directory.CreateTempSubdirectory("idmLite-UI-").FullName : null;
            try { await StartDesktopAsync(e.Args, temporary, videoPort); }
            finally { if (temporary != null) Directory.Delete(temporary, recursive: true); }
            if (smoke) Shutdown();
        }
        catch (Exception ex)
        {
            string message = StartupError(ex);
            if (smoke || e.Args is ["--uninstall-browser-host"])
            {
                Console.Error.WriteLine(message);
                Console.Error.WriteLine(ex);
            }
            else
                MessageBox.Show(message, "idmLite", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    // A required assembly can fail to bind before the first instruction of a
    // method that uses its types. Keep this boundary outside the startup handler.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private async Task StartDesktopAsync(string[] args, string? temporary, int videoPort)
    {
        bool smoke = temporary != null;
        bool bridgeTest = args is ["--browser-smoke-test"];
        bool openSetup = args is ["--browser-setup", "idmlite://setup" or "idmlite://setup/"];
        bool startInTray = args is ["--tray"];
        var config = new ConfigStore();
        var state = temporary ?? config.StateDirectory;
        var settings = smoke ? new AppSettings { DownloadDirectory = state } : config.Load();
        Presentation.Apply(settings);

        if (!smoke || bridgeTest)
        {
            _instance = new Mutex(true, @"Local\idmLite-v1", out _ownsMutex);
            if (!_ownsMutex)
            {
                if (bridgeTest) throw new InvalidOperationException("Close idmLite before the bridge test.");
                if (!startInTray && (!OptionalBrowser.Available || !await OptionalBrowser.ActivateAsync(openSetup)))
                    MessageBox.Show(Presentation.Text("TxtAlreadyOpen"), "idmLite");
                Shutdown();
                return;
            }
        }
        SmartAppControlEnabled = ReadSmartAppControl();
        var manager = new DownloadManager(state, settings, OptionalVideo.Provider);
        MainWindow window;
        try { window = new MainWindow(manager, config, settings, smoke); }
        catch
        {
            await manager.DisposeAsync();
            throw;
        }
        MainWindow = window;
        if (smoke)
        {
            try
            {
                if (videoPort > 0) await window.CheckVideoDownloadAsync(videoPort);
                else if (args is ["--manual-smoke-test"]) await window.CheckManualDownloadAsync();
                else if (Array.Exists(args, arg => arg == "--screenshot")) await window.SavePreviewAsync();
                else if (bridgeTest) await window.CheckInstalledHostAsync();
                else await window.SmokeTestAsync();
            }
            finally { await window.StopAsync(); }
            return;
        }
        if (!startInTray) window.Show();
        if (OptionalBrowser.Available) window.StartBrowserServers();
        if (openSetup) window.RequestBrowserSetup();
    }

    private static string StartupError(Exception error)
    {
        for (Exception? cause = error; cause != null; cause = cause.InnerException)
        {
            string? file = cause switch
            {
                FileLoadException load => load.FileName,
                FileNotFoundException missing => missing.FileName,
                BadImageFormatException image => image.FileName,
                _ => null
            };
            string detail = string.IsNullOrEmpty(file) ? cause.Message : Path.GetFileName(file);
            if (cause.HResult is unchecked((int)0x800711C7) or unchecked((int)0x800704EC)
                or unchecked((int)0xC0E90002))
                return $"Windows uygulama denetimi gerekli bir bileşeni engelledi (0x{cause.HResult:X8}).\n" +
                    $"{detail}\n\nidmLite başlatılamadı. Güvenlik ayarlarınızı kapatmayın.";
            if (cause is FileNotFoundException && file != null &&
                (file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || file.Contains(", Version=")))
                return $"Gerekli uygulama bileşeni bulunamadı.\n{detail}\n\nZIP’in tamamını boş bir klasöre ayıklayın.";
        }
        return error.Message;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_ownsMutex)
            _instance?.ReleaseMutex();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
