using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using IdmLite.Core;

namespace IdmLite.App;

public partial class MainWindow
{
    // Only the external test fixture chooses a port. The packaged application
    // still owns tool verification, quality selection, the queue and the output.
    internal async Task CheckVideoDownloadAsync(int port)
    {
        if (!_smoke || port is < 1024 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        if (!OptionalVideo.Available)
            throw new InvalidOperationException(OptionalVideo.Error ?? "IdmLite.Video.dll yüklenemedi.");

        const string initial = "idmLite-video-dialog.png", complete = "idmLite-video-complete.png",
            report = "video-smoke.json";
        string destination = Environment.CurrentDirectory;
        if (Directory.EnumerateFileSystemEntries(destination, "video-proof.*").Any() ||
            new[] { initial, complete, report }.Any(name => Path.Exists(Path.Combine(destination, name))))
            throw new IOException("Use an empty directory for new video test evidence.");
        string staging = Directory.CreateDirectory(Path.Combine(_settings.DownloadDirectory, "evidence")).FullName;
        string url = FormattableString.Invariant($"http://127.0.0.1:{port}/master.m3u8");
        ShowInTaskbar = false;
        ShowActivated = false;
        Show();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (!IsLoaded || !IsVisible) throw new InvalidOperationException("Main window did not open.");
        if (SmartAppControlBanner.IsVisible != App.SmartAppControlEnabled)
            throw new InvalidOperationException("Unexpected Smart App Control startup notice.");

        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(8));
        var token = timeout.Token;
        bool viaTools = ActualWidth < 1060;
        if (viaTools)
        {
            if (!ToolsButton.IsVisible || !ToolsButton.IsEnabled)
                throw new InvalidOperationException("Tools menu unavailable on narrow screen.");
            ToolsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var menu = ToolsButton.ContextMenu;
            var command = menu.Items.OfType<MenuItem>().Single(x => Equals(x.Header, VideoButton.Content));
            if (!menu.IsOpen || !command.IsVisible || !command.IsEnabled)
                throw new InvalidOperationException("Video command missing from the Tools menu.");
            menu.IsOpen = false;
            command.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        else
        {
            if (!VideoButton.IsVisible || !VideoButton.IsEnabled)
                throw new InvalidOperationException("Video button missing from toolbar.");
            VideoButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        var dialog = OwnedWindows.OfType<VideoDialog>().Single();
        try
        {
            dialog.Opacity = 1;
            dialog.Address.Text = url;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            if (!dialog.IsVisible || !dialog.Submit.IsEnabled || !dialog.Submit.IsVisible || dialog.Address.Text != url)
                throw new InvalidOperationException("Video form is not ready for the local fixture.");
            CaptureVideoForm(dialog, Path.Combine(staging, initial));
            dialog.Submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            while (dialog.IsVisible)
            {
                if (dialog.Submit.IsEnabled) throw new InvalidOperationException(dialog.Status.Text);
                await Task.Delay(100, token);
            }
        }
        finally
        {
            if (dialog.IsVisible) dialog.Close();
        }

        DownloadSnapshot item;
        do
        {
            await Task.Delay(100, token);
            Refresh();
            item = _manager.GetAll().Single();
            if (item.Status is DownloadStatus.Failed or DownloadStatus.Cancelled or DownloadStatus.Paused)
                throw new InvalidOperationException($"Video download stopped ({item.Status}). {item.Error}");
        } while (item.Status != DownloadStatus.Completed);

        // The worker may have committed between the timer sample and GetAll.
        Refresh(rebind: true);
        if (item.Url != url || item.Category != Category.Video || item.DownloadedBytes <= 0 ||
            item.TotalBytes != item.DownloadedBytes || item.DownloadedBytes != new FileInfo(item.TargetPath).Length ||
            Transfers.Items.Count != 1 || !_byId.TryGetValue(item.Id, out var row) ||
            row.Item.Status != DownloadStatus.Completed || !Transfers.Items.Contains(row) ||
            Directory.Exists(Path.Combine(_settings.DownloadDirectory, ".idmLite", item.Id.ToString("N"))))
            throw new InvalidDataException("Completed video, transfer list or temporary file state is inconsistent.");

        string proof = "video-proof" + Path.GetExtension(item.TargetPath);
        File.Copy(item.TargetPath, Path.Combine(staging, proof));
        string sha256;
        await using (var input = File.OpenRead(Path.Combine(staging, proof)))
            sha256 = Convert.ToHexString(await SHA256.HashDataAsync(input, token)).ToLowerInvariant();
        if (!sha256.Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Video SHA-256 mismatch.");
        await SaveWindowImageAsync(Path.Combine(staging, complete));
        using (var output = File.Open(Path.Combine(staging, report), FileMode.CreateNew))
            JsonSerializer.Serialize(output, new
            {
                windowVisible = IsVisible,
                windowWidth = ActualWidth, viaTools,
                smartAppControlBanner = SmartAppControlBanner.IsVisible,
                commit = AboutDialog.ShortCommit, version = AboutDialog.AppVersion,
                filename = item.FileName, proofFile = proof, url,
                status = item.Status.ToString(), downloadedBytes = item.DownloadedBytes, sha256
            });

        // The JSON is the last file published. A failed or cancelled test must
        // never leave an apparent success record, or overwrite earlier evidence.
        var created = new List<string>();
        try
        {
            foreach (string name in new[] { proof, initial, complete, report })
            {
                string path = Path.Combine(destination, name);
                File.Move(Path.Combine(staging, name), path, overwrite: false);
                created.Add(path);
            }
        }
        catch
        {
            foreach (string path in created) File.Delete(path);
            throw;
        }
    }

    private static void CaptureVideoForm(VideoDialog dialog, string path)
    {
        var content = (FrameworkElement)dialog.Content;
        var rect = new Rect(content.RenderSize);
        var image = new DrawingVisual();
        using (var surface = image.RenderOpen())
        {
            surface.DrawRectangle(dialog.Background, null, rect);
            surface.DrawRectangle(new VisualBrush(content), null, rect);
        }
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(rect.Width), (int)Math.Ceiling(rect.Height),
            96, 96, PixelFormats.Pbgra32);
        bitmap.Render(image);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = new FileStream(path, FileMode.CreateNew);
        encoder.Save(file);
    }
}
