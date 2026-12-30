using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using IdmLite.Core;
using static IdmLite.App.Presentation;

namespace IdmLite.App;

public partial class MainWindow
{
    // Recreate the README screenshot from the actual WPF view without using a personal profile.
    internal async Task SavePreviewAsync()
    {
        Opacity = 0;
        ShowInTaskbar = false;
        ShowActivated = false;
        Width = 1190;
        Height = 695;
        Show();
        void Example(string name, Category category, DownloadStatus status, int mib, int percent, double speed = 0)
        {
            long size = mib * 1048576L;
            var item = new DownloadSnapshot(Guid.NewGuid(), "https://files.example.org/" + name, name, Path.Combine(_settings.DownloadDirectory, name),
                category, status, size, size * percent / 100, speed * 1048576, 0,
                status == DownloadStatus.Scheduled ? DateTimeOffset.Now.AddHours(1) : null,
                null, null, 8, null, [], DateTimeOffset.Now);
            _items.Add(new DownloadRow(item));
        }
        Example("Kapadokya - 4K.mp4", Category.Video, DownloadStatus.Downloading, 1840, 68, 9.6);
        Example("Tasarım kaynakları.zip", Category.Other, DownloadStatus.Downloading, 420, 32, 3.2);
        Example("Saha kayıtları.flac", Category.Music, DownloadStatus.Paused, 256, 54);
        Example("Arşiv - Aralık.zip", Category.Other, DownloadStatus.Queued, 855, 0);
        Example("Belgesel - Kıyılar.mp4", Category.Video, DownloadStatus.Scheduled, 2140, 0);
        Example("Kıyı yürüyüşü.mkv", Category.Video, DownloadStatus.Completed, 36, 100);
        Example("Editör-x64.msi", Category.Program, DownloadStatus.Completed, 94, 100);
        Example("Akustik oturum.wav", Category.Music, DownloadStatus.Completed, 124, 100);
        foreach (var nav in _nav.Values)
        {
            int count = _items.Count(row => nav.Match(row.Item));
            nav.Count.Text = count > 0 ? count.ToString() : "";
        }
        ApplyFilter();
        Transfers.SelectedItem = _items[0];
        SpeedText.Text = Speed(_items.Sum(row => row.Item.BytesPerSecond));
        CountText.Text = string.Format(Text("TxtActiveCount"), 2) + "    ·    " +
            string.Format(Text("TxtQueuedCount"), 1);
        await SaveWindowImageAsync("idmLite-preview.png");
        if (OptionalBrowser.Available) await CheckSetupAsync(savePreview: true);
        await CheckTransferAsync(savePreview: true);
    }

    private async Task SaveWindowImageAsync(string path)
    {
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var view = (FrameworkElement)Content;
        var bitmap = new RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = new FileStream(path, FileMode.CreateNew);
        encoder.Save(file);
    }
}
