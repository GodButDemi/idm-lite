using System;
using System.IO;
using System.Linq;
using System.Windows;
using IdmLite.Core;
using Microsoft.Win32;

namespace IdmLite.App;

public partial class SettingsDialog : Window
{
    public AppSettings Result { get; private set; }
    private readonly bool? _startup;

    public SettingsDialog(Window parent, AppSettings settings)
    {
        Owner = parent;
        MaxHeight = SystemParameters.WorkArea.Height - 30;
        InitializeComponent();
        Result = settings;
        Folder.Text = settings.DownloadDirectory;
        Connections.Text = settings.Connections.ToString();
        Adaptive.IsChecked = settings.AdaptiveConnections;
        Concurrent.Text = settings.ConcurrentDownloads.ToString();
        Limit.Text = settings.GlobalLimitKBps.ToString();
        Agent.Text = settings.UserAgent;
        Theme.SelectedIndex = settings.LightTheme ? 1 : 0;
        Locale.SelectedIndex = settings.Language == "en" ? 1 : 0;
        Monitor.IsChecked = settings.MonitorClipboard;
        CheckAtStartup.IsChecked = settings.CheckForUpdates;
        _startup = WindowsStartup.Read();
        StartInTray.IsChecked = _startup == true;
        StartInTray.IsEnabled = _startup.HasValue;
        if (!_startup.HasValue) StartupWarning.Visibility = Visibility.Visible;
    }

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog { Title = Presentation.Text("TxtFolder") };
        if (Directory.Exists(Folder.Text))
            picker.InitialDirectory = Folder.Text;
        if (picker.ShowDialog(this) == true)
            Folder.Text = picker.FolderName;
    }

    private void OnSubmit(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(Connections.Text, out int links) || links is < 1 or > 32)
        { Warn("TxtBadConnections"); return; }
        if (!int.TryParse(Concurrent.Text, out int jobs) || jobs is < 1 or > 32)
        { Warn("TxtBadConcurrent"); return; }
        if (!Presentation.ReadLimit(Limit.Text, out int limit))
        { Warn("TxtBadLimit"); return; }
        if (string.IsNullOrWhiteSpace(Agent.Text) || Agent.Text.Any(char.IsControl))
        { Warn("TxtBadAgent"); return; }
        string path = Environment.ExpandEnvironmentVariables(Folder.Text.Trim());
        if (!Path.IsPathFullyQualified(path)) { Warn("TxtBadFolder"); return; }
        try { path = Directory.CreateDirectory(path).FullName; }
        catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException or UnauthorizedAccessException)
        { Warn("TxtBadFolder"); return; }
        if (_startup.HasValue && StartInTray.IsChecked != _startup)
        {
            try { WindowsStartup.Write(StartInTray.IsChecked == true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            { Warn("TxtStartupUnavailable"); return; }
        }
        Result = Result with
        {
            DownloadDirectory = path,
            Connections = links,
            AdaptiveConnections = Adaptive.IsChecked == true,
            ConcurrentDownloads = jobs,
            GlobalLimitKBps = limit,
            UserAgent = Agent.Text.Trim(),
            LightTheme = Theme.SelectedIndex == 1,
            Language = Locale.SelectedIndex == 1 ? "en" : "tr",
            MonitorClipboard = Monitor.IsChecked == true,
            CheckForUpdates = CheckAtStartup.IsChecked == true
        };
        DialogResult = true;
    }

    private void Warn(string key) =>
        MessageBox.Show(this, Presentation.Text(key), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
}
