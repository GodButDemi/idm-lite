using System;
using System.ComponentModel;
using System.Windows.Media;
using IdmLite.Core;
using Wpf.Ui.Controls;

namespace IdmLite.App;

internal sealed class DownloadRow(DownloadSnapshot item) : INotifyPropertyChanged
{
    public DownloadSnapshot Item { get; private set; } = item;
    public string Host { get; } = new Uri(item.Url).Host;
    public bool HasTarget => !string.IsNullOrWhiteSpace(Item.TargetPath);
    public string Size => Item.TotalBytes is long n ? Presentation.Size(n) : "—";
    public string Speed => Item.BytesPerSecond > 0 ? Presentation.Speed(Item.BytesPerSecond) : "—";
    public string Status => Presentation.Text("Status" + Item.Status);
    public double Progress => Item.Status == DownloadStatus.Completed ? 100 :
        Item.TotalBytes is > 0 ? Math.Clamp(Item.DownloadedBytes * 100d / Item.TotalBytes.Value, 0, 100) : 0;
    public bool Unknown => Item.TotalBytes is null && Item.Status == DownloadStatus.Downloading;
    public string Percent => Item.TotalBytes is null ? "—" : $"{(int)Progress}%";
    public double? Seconds => Item.TotalBytes is long n && Item.BytesPerSecond > 0
        ? Math.Max(0, (n - Item.DownloadedBytes) / Item.BytesPerSecond) : null;
    public string Eta => Seconds is double s && s < TimeSpan.MaxValue.TotalSeconds
        ? TimeSpan.FromSeconds(Math.Ceiling(s)).ToString(s >= 86400 ? @"d\.hh\:mm\:ss" : @"hh\:mm\:ss")
        : "—";

    public SymbolRegular Symbol => CategoryIcon(Item.Category);
    public Brush StatusBrush => Presentation.Brush(Item.Status switch
    {
        _ when !string.IsNullOrEmpty(Item.Error) => "Problem",
        DownloadStatus.Completed => "Accent",
        DownloadStatus.Downloading or DownloadStatus.Merging => "Running",
        DownloadStatus.Paused or DownloadStatus.Scheduled => "Waiting",
        DownloadStatus.Failed => "Problem",
        _ => "Muted"
    });

    public static SymbolRegular CategoryIcon(Category category) => category switch
    {
        Category.Video => SymbolRegular.Video20,
        Category.Music => SymbolRegular.MusicNote220,
        Category.Document => SymbolRegular.DocumentText20,
        Category.Program => SymbolRegular.Apps20,
        _ => SymbolRegular.Folder20
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Update(DownloadSnapshot item)
    {
        Item = item;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}
