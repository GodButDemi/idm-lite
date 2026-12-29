using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IdmLite.Browser;
using static IdmLite.App.Presentation;

namespace IdmLite.App;

public partial class BrowserSetupDialog : Window
{
    internal BrowserSetupDialog(Window owner, bool hidden)
    {
        Owner = owner;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height - 30;
        DoNotShow.IsChecked = hidden;
        ShowSmartAppControlNotice(App.SmartAppControlEnabled);
        UpdateStatus(default);
    }

    internal void ShowSmartAppControlNotice(bool enabled) =>
        SmartAppControlNotice.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;

    internal void UpdateStatus(BrowserStatus status)
    {
        SetStatus(HostStatus, status.Registered, "TxtHostReady", "TxtHostMissing");
        SetStatus(PingStatus, status.PingReceived, "TxtPingReady", "TxtPingMissing");
        SetStatus(LinkStatus, status.Connected, "TxtLinkReady", "TxtLinkMissing");
    }

    private static void SetStatus(TextBlock label, bool ready, string yes, string no)
    {
        label.Text = Text(ready ? yes : no);
        label.Foreground = Brush(ready ? "Accent" : "Problem");
    }

    internal static void OpenFolder()
    {
        string folder = BrowserRegistration.ExtensionDirectory;
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(Text("TxtNoFolder"));
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    private void OnFolder(object sender, RoutedEventArgs e)
    {
        try { OpenFolder(); }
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
