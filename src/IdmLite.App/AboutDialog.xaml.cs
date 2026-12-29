using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows;
using static IdmLite.App.Presentation;

namespace IdmLite.App;

public partial class AboutDialog : Window
{
    private static readonly Assembly AppAssembly = typeof(App).Assembly;
    internal static string AppVersion => AppAssembly.GetName().Version!.ToString(3);

    public AboutDialog(Window owner)
    {
        Owner = owner;
        InitializeComponent();
        VersionLabel.Text = string.Format(Text("TxtVersionLicense"), AppVersion);
        string? repository = AppAssembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "RepositoryUrl")?.Value;
        if (Uri.TryCreate(repository, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
            uri.Host == "github.com" && uri.UserInfo.Length == 0)
        {
            ProjectLink.NavigateUri = uri;
            ProjectLink.ToolTip = uri.AbsoluteUri;
            if (uri.AbsolutePath == "/") ProjectCaption.Text = "GitHub";
        }
        else ProjectLink.IsEnabled = false;
    }

    private void OnProject(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (ProjectLink.NavigateUri is not { } uri) return;
        try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (Win32Exception) { MessageBox.Show(this, uri.AbsoluteUri, Title); }
    }

    private void OnFeedback(object sender, RoutedEventArgs e) => DialogResult = true;
}
