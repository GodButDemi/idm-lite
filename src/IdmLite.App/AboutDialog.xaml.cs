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
    internal static string? ShortCommit
    {
        get
        {
            var revision = AppAssembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "Commit")?.Value;
            return revision is { Length: >= 8 and <= 64 } && revision.All(Uri.IsHexDigit)
                ? revision[..8].ToLowerInvariant() : null;
        }
    }

    internal static string ComponentVersions()
    {
        string Format(Version? version) => version?.ToString(3) ?? Text("TxtNotInstalled");
        return string.Format(Text("TxtComponents"), Format(PortableSetup.BundledExtension),
            Format(PortableSetup.InstalledExtension), Format(PortableSetup.HelperVersion));
    }

    public AboutDialog(Window owner)
    {
        Owner = owner;
        InitializeComponent();
        VersionLabel.Text = string.Format(Text("TxtVersionLicense"), AppVersion);
        if (PortableSetup.Enabled) Components.Text = ComponentVersions();
        else Components.Visibility = Visibility.Collapsed;
        CommitLabel.Text = string.Format(Text("TxtBuildCommit"), ShortCommit ?? Text("TxtLocalBuild"));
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
