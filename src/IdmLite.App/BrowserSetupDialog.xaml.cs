using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IdmLite.Browser;
using static IdmLite.App.Presentation;

namespace IdmLite.App;

public partial class BrowserSetupDialog : Window
{
    private CancellationTokenSource? _probe;
    private DateTime _lastVideoCheck;

    internal BrowserSetupDialog(Window owner, bool hidden)
    {
        Owner = owner;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height - 30;
        DoNotShow.IsChecked = hidden;
        if (PortableSetup.Enabled)
        {
            FirstStep.Text = Text("TxtBundleFirst");
            LastStep.Text = Text("TxtBundleFifth");
            OtherHint.Text = Text("TxtBundleOther");
            InstallButton.Content = Text("TxtBundleInstall");
            FirefoxFolder.Visibility = Visibility.Collapsed;
            TestDownload.Visibility = Visibility.Visible;
        }
        ShowSmartAppControlNotice(App.SmartAppControlEnabled);
        UpdateStatus(default);
        Closed += (_, _) => CancelProbe();
    }

    internal void ShowSmartAppControlNotice(bool enabled) =>
        SmartAppControlNotice.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;

    internal void UpdateStatus(BrowserStatus status)
    {
        SetStatus(HostStatus, status.Registered, "TxtHostReady", "TxtHostMissing");
        SetStatus(PingStatus, status.PingReceived, "TxtPingReady", "TxtPingMissing");
        SetStatus(LinkStatus, status.Connected, "TxtLinkReady", "TxtLinkMissing");
        if (PortableSetup.Enabled && DateTime.UtcNow - _lastVideoCheck >= TimeSpan.FromSeconds(2))
        {
            _lastVideoCheck = DateTime.UtcNow;
            VideoStatus.Visibility = Visibility.Visible;
            SetStatus(VideoStatus, PortableSetup.VideoReady(), "TxtVideoToolsOk", "TxtVideoToolsMissing");
        }
        if (!status.Registered || status.Connected) CancelProbe();
    }

    internal void CancelProbe()
    {
        _probe?.Cancel();
        _probe = null;
        HostDiagnostic.Visibility = Visibility.Collapsed;
    }

    internal async void DiagnoseHost(bool serverAvailable)
    {
        CancelProbe();
        if (!serverAvailable)
        {
            ShowDiagnostic(HostHealth.Error);
            return;
        }
        // Only a real extension ping exercises the portable Chrome registration.
        // The separate legacy EXE is not used in this package.
        if (PortableSetup.Enabled)
        {
            HostDiagnostic.Text = Text("TxtBundlePing");
            HostDiagnostic.Foreground = Brush("Ink");
            HostDiagnostic.Visibility = Visibility.Visible;
            return;
        }
        using var stop = new CancellationTokenSource();
        _probe = stop;
        ShowDiagnostic(null);
        HostHealth health;
        try
        {
            health = await Task.Run(() => HostHealthProbe.CheckAsync(
                BrowserRegistration.InstalledHostPath,
                BrowserInstall.ShippedHostPath, stop.Token));
        }
        catch (Exception)
        {
            // Browser setup is optional. A missing file, denied read or timeout
            // should not stop URL entry or be presented as a confirmed policy block.
            health = HostHealth.Error;
        }
        if (_probe != stop) return;
        _probe = null;
        ShowDiagnostic(health);
    }

    internal void ShowDiagnostic(HostHealth? health)
    {
        HostDiagnostic.Text = Text(health switch
        {
            null => "TxtHostChecking",
            HostHealth.Ready => "TxtHostResponded",
            HostHealth.PolicyBlocked => "TxtHostPolicyBlocked",
            HostHealth.EarlyExit => "TxtHostEarlyExit",
            _ => "TxtHostFailed"
        });
        HostDiagnostic.Foreground = Brush(health is null or HostHealth.Ready ? "Ink" : "Problem");
        HostDiagnostic.Visibility = Visibility.Visible;
    }

    private static void SetStatus(TextBlock label, bool ready, string yes, string no)
    {
        label.Text = Text(ready ? yes : no);
        label.Foreground = Brush(ready ? "Accent" : "Problem");
    }

    internal static void OpenFolder(bool firefox = false)
    {
        string folder = firefox ? BrowserRegistration.FirefoxDirectory : BrowserRegistration.ExtensionDirectory;
        if (PortableSetup.Enabled) folder = PortableSetup.ChromeDirectory;
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(Text(PortableSetup.Enabled ? "TxtBundleFirst" : "TxtSetupFirst"));
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    private void OnTestDownload(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(PublishedVersion.Site + "#deneme") { UseShellExecute = true }); }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        { MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void OnFolder(object sender, RoutedEventArgs e)
    {
        try { OpenFolder(sender == FirefoxFolder); }
        catch (Exception ex) when (ex is IOException or Win32Exception or UnauthorizedAccessException)
        { MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private async void OnCopy(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText("chrome://extensions"); }
        catch (ExternalException)
        {
            MessageBox.Show(this, Text("TxtSetupCopyError"), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        CopyButton.SetResourceReference(ContentProperty, "TxtSetupCopied");
        await Task.Delay(TimeSpan.FromSeconds(2));
        CopyButton.SetResourceReference(ContentProperty, "TxtSetupCopy");
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
    }
}
