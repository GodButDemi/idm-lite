using System;
using System.Linq;
using System.Threading;
using System.Windows;
using IdmLite.Core;

namespace IdmLite.App;

public partial class VideoDialog : Window
{
    private readonly bool _english;
    private readonly string _url;
    private readonly string? _title;
    private readonly Action<string, string?> _enqueue;
    private readonly CancellationTokenSource _stop = new();
    private bool _install;
    private string T(string tr, string en) => _english ? en : tr;

    internal VideoDialog(Window owner, string url, string? title, bool english, Action<string, string?> enqueue)
    {
        InitializeComponent();
        Owner = owner;
        _english = english;
        _url = url;
        _title = title;
        _enqueue = enqueue;
        Title = T("Video indir", "Download video");
        Caption.Text = string.IsNullOrWhiteSpace(title) ? Title : title;
        Address.Text = url;
        Address.PlaceholderText = "https://…";
        Label.Text = T("Video bağlantısı", "Video link");
        Quality.Text = T("En iyi kalite · Otomatik", "Best quality · Automatic");
        Explanation.Text = T(
            "Erişilebilen en yüksek çözünürlük seçilir. Ayrı ses ve görüntü birleştirilir. Yalnızca indirme izniniz olan herkese açık videoları kullanın. Canlı yayınlar, özel ve korumalı içerikler desteklenmez.",
            "Selects the highest available resolution and combines separate video and audio. Only use public videos you have permission to download. No live, private or protected content.");
        Repair.Content = T("Araçları onar", "Repair tools");
        ConfigureForAddress();
        Address.TextChanged += (_, _) => ConfigureForAddress();
        Closed += (_, _) => _stop.Cancel();
    }

    private void ConfigureForAddress()
    {
        var provider = OptionalVideo.Provider!;
        var address = VideoShareLink.Normalize(Address.Text.Trim());
        bool portable = provider is IQueuedVideoProvider queue && queue.CanQueue(address, null);
        Configure(!portable && !provider.Installed);
        if (portable) Repair.Visibility = Visibility.Collapsed;
    }

    private void Configure(bool install)
    {
        _install = install;
        Submit.Content = install ? T("Araçları al ve indir", "Get tools and download") : T("İndir", "Download");
        Consent.Visibility = install ? Visibility.Visible : Visibility.Collapsed;
        Consent.Text = T(
            "Bu işlem GitHub’dan yt-dlp, FFmpeg ve Deno’yu bir kez indirir (187 MB). SHA-256 doğrulaması yapılır. Araçlar bu bilgisayarda saklanır.",
            "Downloads yt-dlp, FFmpeg and Deno once from GitHub (187 MB), verifies SHA-256 and saves the tools on this PC.");
        Repair.Visibility = install ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnRepair(object sender, RoutedEventArgs e) => Configure(true);
    private void OnCancel(object sender, RoutedEventArgs e) => Close();

    private async void OnSubmit(object sender, RoutedEventArgs e)
    {
        string address = Address.Text.Trim();
        Status.Visibility = Visibility.Visible;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            uri.UserInfo.Length != 0 || uri.AbsoluteUri.Length > 4096)
        {
            Status.Text = T("HTTP veya HTTPS bağlantısı girin.", "Enter an HTTP or HTTPS link.");
            return;
        }
        Address.IsEnabled = Submit.IsEnabled = false;
        try
        {
            if (_install)
            {
                Meter.Visibility = Visibility.Visible;
                Status.Text = T("Araçlar doğrulanıyor…", "Verifying tools…");
                var progress = new Progress<int>(n =>
                {
                    Meter.Value = n;
                    Status.Text = T($"Video araçları hazırlanıyor · %{n}", $"Preparing video tools · {n}%");
                });
                await OptionalVideo.Provider!.InstallAsync(progress, _stop.Token);
                if (_stop.IsCancellationRequested) return;
                Configure(false);
            }
            var normalized = VideoShareLink.Normalize(address);
            _enqueue(OptionalVideo.Provider is IQueuedVideoProvider queue && queue.CanQueue(normalized, null)
                ? normalized : address, address == _url ? _title : null);
            Close();
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Status.Text = T("Başlatılamadı. ", "Could not start. ") + ex.Message;
            Meter.Visibility = Visibility.Collapsed;
            Address.IsEnabled = Submit.IsEnabled = true;
        }
    }
}

public partial class MainWindow
{
    private void OnVideoClick(object sender, RoutedEventArgs e)
    {
        if (!OptionalVideo.Available)
        {
            MessageBox.Show(this, OptionalVideo.Error, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        ShowVideo("", null);
    }

    private bool ShowVideo(string url, string? title)
    {
        if (_stopping || !OptionalVideo.Available) return false;
        if (OwnedWindows.OfType<VideoDialog>().FirstOrDefault(d => d.Address.Text == url) is { } opened)
        {
            opened.Activate();
            return true;
        }
        var dialog = new VideoDialog(this, url, title, _settings.Language == "en", (address, caption) =>
        {
            if (_stopping) return;
            var id = _manager.QueueVideo(address, caption, null) ?? _manager.AddVideo(address, caption);
            ResetFilter();
            Refresh();
            if (_byId.TryGetValue(id, out var row))
            {
                Transfers.SelectedItem = row;
                Transfers.ScrollIntoView(row);
            }
        });
        if (_smoke)
        {
            dialog.Opacity = 0;
            dialog.ShowActivated = false;
            dialog.ShowInTaskbar = false;
        }
        dialog.Show();
        if (!_smoke) dialog.Activate();
        return dialog.IsVisible;
    }
}
