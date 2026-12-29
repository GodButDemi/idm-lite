using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using IdmLite.Core;

namespace IdmLite.App;

public partial class MainWindow
{
    private readonly Dictionary<Guid, TransferWindow> _transferWindows = [];

    private void OpenTransfer(DownloadSnapshot item)
    {
        if (_stopping) return;
        if (_transferWindows.TryGetValue(item.Id, out var existing))
        {
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            if (!_smoke) existing.Activate();
            return;
        }
        if (item.Status == DownloadStatus.Cancelled)
        {
            new DetailsDialog(this, item).ShowDialog();
            return;
        }
        var window = new TransferWindow(this, item);
        if (_smoke)
        {
            window.Opacity = 0;
            window.ShowActivated = false;
            window.Height = 706;
        }
        window.Details.Click += (_, _) =>
        {
            var dialog = new DetailsDialog(this, window.Current);
            if (dialog.ShowDialog() == true && !_stopping)
                Run(() => _manager.SetLimit(item.Id, dialog.Rate));
        };
        window.Closed += (_, _) =>
        {
            _transferWindows.Remove(item.Id);
            if (_transferWindows.Count == 0) _timer.Tick -= RefreshTransfers;
        };
        if (_transferWindows.Count == 0) _timer.Tick += RefreshTransfers;
        _transferWindows.Add(item.Id, window);
        if (!_smoke) window.RefreshTransfer(item, _manager.GetConnections(item.Id));
        window.Show();
    }

    private void RefreshTransfers(object? sender, EventArgs e)
    {
        // The main timer has already refreshed the snapshots from DownloadManager.GetAll().
        // RefreshTransfer can close a window, removing it from the dictionary during this tick.
        foreach (var (id, window) in _transferWindows.ToArray())
        {
            _byId.TryGetValue(id, out var row);
            window.RefreshTransfer(row?.Item, _manager.GetConnections(id));
        }
    }

    private async Task CheckTransferAsync(bool savePreview = false)
    {
        const long mib = 1024 * 1024;
        int[] received = [256, 190, 105, 127, 143, 211, 185, 171];
        double[] rates = [0, 2.7, 0, 2.2, 2.5, 1.8, 2.3, 2.1];
        var rows = received.Select((n, index) => new ConnectionSnapshot(index + 1, n * mib, 256 * mib,
            rates[index] * mib, index switch
            {
                0 => ConnectionState.Completed,
                2 => ConnectionState.Retrying,
                _ => ConnectionState.Downloading
            })).ToArray();
        var sample = new DownloadSnapshot(Guid.NewGuid(), "https://example.invalid/file", "Kapadokya - 4K.mp4", "",
            Category.Video, DownloadStatus.Downloading, 2048 * mib, received.Sum() * mib, rates.Sum() * mib, 0,
            null, null, null, rows.Length, "video/mp4", [], DateTimeOffset.Now);
        var completed = sample with { Status = DownloadStatus.Completed, DownloadedBytes = 2048 * mib, BytesPerSecond = 0 };

        OpenTransfer(sample);
        OpenTransfer(sample);
        var view = _transferWindows.Values.Single();
        double now = Environment.TickCount64 / 1000d;
        for (int i = 0; i < 120; i++)
        {
            double rate = 11 + 2.2 * Math.Sin(i * .17) + 1.3 * Math.Cos(i * .41) + .7 * Math.Sin(i * 1.24);
            if (i is > 48 and < 56) rate *= .45;
            view.RecordSpeed(now - (120 - i) * .5, rate * mib);
        }
        view.RefreshTransfer(sample, rows);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (!view.IsVisible || view.Connections.Items.Count != 8 || view.Parts.Items.Count != 8 ||
            view.ConnectionScroll.ScrollableHeight > 0 || view.Trace.Points.Count < 100 ||
            view.AutoClose.IsChecked != true || view.AutoClose.Content as string != Presentation.Text("TxtTransferAutoClose"))
            throw new InvalidOperationException("Transfer window layout or graph failed.");
        if (savePreview)
        {
            var content = (FrameworkElement)view.Content;
            var preview = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            preview.Render(content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(preview));
            using var file = new FileStream("idmLite-transfer.png", FileMode.CreateNew);
            encoder.Save(file);
        }
        view.RefreshTransfer(completed, []);
        if (view.IsVisible || _transferWindows.Count > 0) throw new InvalidOperationException("Auto-close failed.");

        OpenTransfer(sample);
        view = _transferWindows.Values.Single();
        view.AutoClose.IsChecked = false;
        view.RefreshTransfer(completed, []);
        if (!view.IsVisible) throw new InvalidOperationException("Auto-close ignored its checkbox.");
        view.Close();
        foreach (var next in new DownloadSnapshot?[] { sample with { Status = DownloadStatus.Cancelled },
                     sample with { HiddenFromList = true }, null })
        {
            OpenTransfer(sample);
            view = _transferWindows.Values.Single();
            view.AutoClose.IsChecked = false;
            view.RefreshTransfer(next, []);
            if (view.IsVisible || _transferWindows.Count > 0)
                throw new InvalidOperationException("Removed or cancelled transfer window stayed open.");
        }
    }
}
