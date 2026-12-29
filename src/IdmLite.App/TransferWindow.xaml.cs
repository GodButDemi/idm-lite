using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using IdmLite.Core;
using static IdmLite.App.Presentation;

namespace IdmLite.App;

public partial class TransferWindow : Window
{
    private const double HistorySeconds = 60;
    private readonly Queue<(double At, double Rate)> _history = new();
    private readonly ObservableCollection<ConnectionRow> _connections = [];
    internal DownloadSnapshot Current { get; private set; }

    internal TransferWindow(Window owner, DownloadSnapshot item)
    {
        Owner = owner;
        Current = item;
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 18);
        Parts.ItemsSource = Connections.ItemsSource = _connections;
    }

    internal void RefreshTransfer(DownloadSnapshot? item, IReadOnlyList<ConnectionSnapshot> connections)
    {
        // A completed entry can also be opened from history. Auto-close only on the transition.
        if (item == null || item.Status == DownloadStatus.Cancelled ||
            (!Current.HiddenFromList && item.HiddenFromList) ||
            (Current.Status != DownloadStatus.Completed && item.Status == DownloadStatus.Completed &&
             AutoClose.IsChecked == true))
        {
            Close();
            return;
        }

        Current = item;
        var row = new DownloadRow(item);
        AutoClose.IsEnabled = item.Status != DownloadStatus.Completed;
        FileIcon.Symbol = row.Symbol;
        TransferTitle.Text = item.FileName;
        TransferState.Text = row.Status;
        TransferState.Foreground = row.StatusBrush;
        TransferState.ToolTip = item.Error;
        Received.Text = $"{Size(item.DownloadedBytes)} / {row.Size}";
        Rate.Text = row.Speed;
        Remaining.Text = row.Eta;
        Percent.Text = item.TotalBytes == null && item.Status != DownloadStatus.Completed ? "—" : $"{row.Progress:0.#}%";
        Overall.Value = row.Progress;
        Overall.IsIndeterminate = row.Unknown;
        bool segmented = connections.Count > 0 && !row.Unknown;
        Overall.Visibility = segmented ? Visibility.Collapsed : Visibility.Visible;
        Parts.Visibility = segmented ? Visibility.Visible : Visibility.Collapsed;

        while (_connections.Count > connections.Count) _connections.RemoveAt(_connections.Count - 1);
        for (int i = 0; i < connections.Count; i++)
        {
            if (i == _connections.Count) _connections.Add(new ConnectionRow(connections[i]));
            else _connections[i].Update(connections[i]);
        }
        NoConnections.Visibility = connections.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ConnectionCount.Text = connections.Count.ToString();
        RecordSpeed(Environment.TickCount64 / 1000d, item.BytesPerSecond);
        DrawHistory();
    }

    internal void RecordSpeed(double at, double rate)
    {
        _history.Enqueue((at, Math.Max(0, rate)));
        while (_history.Peek().At < at - HistorySeconds) _history.Dequeue();
    }

    private void OnPlotResize(object sender, SizeChangedEventArgs e) => DrawHistory();

    private void DrawHistory()
    {
        double width = Plot.ActualWidth, height = Plot.ActualHeight;
        if (_history.Count == 0 || width < 2 || height < 2) return;
        double peak = _history.Max(sample => sample.Rate);
        Peak.Text = Speed(peak);
        double start = _history.Last().At - HistorySeconds;
        var line = new PointCollection(_history.Count);
        foreach (var sample in _history)
        {
            double x = (sample.At - start) / HistorySeconds * width;
            double y = height - 1 - (height - 2) * sample.Rate / Math.Max(1, peak);
            line.Add(new Point(x, y));
        }
        Trace.Points = line;
        Area.Points = new PointCollection(line) { new Point(width, height), new Point(line[0].X, height) };
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
    }

    private sealed class ConnectionRow(ConnectionSnapshot value) : INotifyPropertyChanged
    {
        public int Number => value.Number;
        public string Bytes => value.DownloadedBytes.ToString("N0");
        public string Rate => value.BytesPerSecond > 0 ? Speed(value.BytesPerSecond) : "—";
        public string Status => Text("Status" + value.State);
        public double Ratio => value.State == ConnectionState.Completed ? 1 :
            value.TotalBytes is > 0 ? Math.Clamp((double)value.DownloadedBytes / value.TotalBytes.Value, 0, 1) : 0;
        public string Progress => value.TotalBytes == null && value.State != ConnectionState.Completed
            ? "—" : $"{Ratio * 100:0.#}%";
        public string Summary => $"#{Number}   {Status}   {Size(value.DownloadedBytes)}   {Progress}";
        public Brush Color => Brush(value.State switch
        {
            ConnectionState.Completed => "Accent",
            ConnectionState.Downloading or ConnectionState.Connecting => "Running",
            ConnectionState.Paused or ConnectionState.Retrying => "Waiting",
            ConnectionState.Failed or ConnectionState.Cancelled => "Problem",
            _ => "Muted"
        });

        public event PropertyChangedEventHandler? PropertyChanged;

        public void Update(ConnectionSnapshot latest)
        {
            value = latest;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        }
    }
}
