using System;
using System.Windows;
using System.Windows.Controls;
using IdmLite.Core;
using static IdmLite.App.Presentation;

namespace IdmLite.App;

public partial class DetailsDialog : Window
{
    public int Rate { get; private set; }

    public DetailsDialog(Window parent, DownloadSnapshot item)
    {
        Owner = parent;
        MaxHeight = SystemParameters.WorkArea.Height - 30;
        InitializeComponent();
        FileTitle.Text = item.FileName;
        Summary.Text = string.Join("   ·   ", Text("Status" + item.Status), Text("Cat" + item.Category),
            $"{Size(item.DownloadedBytes)} / {(item.TotalBytes is long size ? Size(size) : "—")}",
            $"{Text("TxtSegments")} {item.SegmentCount}");
        ProblemText.Text = item.Error;
        if (item.Error == null)
            ProblemText.Visibility = Visibility.Collapsed;
        Limit.Text = item.LimitKBps.ToString();
        if (item.Status is DownloadStatus.Completed or DownloadStatus.Cancelled)
            ApplyLimit.Visibility = RatePanel.Visibility = Visibility.Collapsed;
        Field(Text("TxtPlannedStart"), item.StartAt?.ToLocalTime().ToString("g"));
        Field("URL", item.Url);
        Field(Text("TxtDestination"), item.TargetPath);
        Field("SHA-256", item.Sha256);
        Field(Text("TxtType"), item.ContentType);
        Field(Text("TxtRedirects"), string.Join(Environment.NewLine, item.Redirects));
        Field(Text("TxtCreated"), item.CreatedAt.ToLocalTime().ToString("g"));
    }

    private void Field(string name, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        Fields.Children.Add(new TextBlock { Text = name, Style = (Style)FindResource("FieldLabel") });
        Fields.Children.Add(new TextBox
        {
            Text = value, TextWrapping = TextWrapping.Wrap, IsReadOnly = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 80
        });
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (!ReadLimit(Limit.Text, out int rate))
        {
            MessageBox.Show(this, Text("TxtBadLimit"), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Rate = rate;
        DialogResult = true;
    }
}
