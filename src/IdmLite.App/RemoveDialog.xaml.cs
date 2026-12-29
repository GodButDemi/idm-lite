using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using IdmLite.Core;
using static IdmLite.App.Presentation;

namespace IdmLite.App;

internal enum RemovalScope { List, History, AllHistory }

public partial class RemoveDialog : Window
{
    internal bool DeleteFiles => DeleteOption.Visibility == Visibility.Visible && DeleteOption.IsChecked == true;
    internal string[] TargetPaths { get; } = [];

    internal RemoveDialog(Window owner, RemovalScope scope, DownloadSnapshot[] records,
        IEnumerable<string>? reserved = null)
    {
        Owner = owner;
        MaxHeight = SystemParameters.WorkArea.Height - 30;
        InitializeComponent();
        string key = scope switch
        {
            RemovalScope.List => "TxtRemoveList",
            RemovalScope.History => "TxtRemoveHistory",
            _ => "TxtClearHistory"
        };
        Title = Text(key);
        Prompt.Text = string.Format(Text(key + "Prompt"), records.Length);
        if (records.Length == 1) RecordName.Text = records[0].FileName;
        else RecordName.Visibility = Visibility.Collapsed;
        if (scope == RemovalScope.List)
        {
            Hint.Text = Text("TxtKeepFiles");
            if (records.Any(s => s.Status is not (DownloadStatus.Completed or DownloadStatus.Cancelled or DownloadStatus.Failed)))
                Warning.Visibility = Visibility.Visible;
            return;
        }

        Hint.Text = Text("TxtHistoryHint");
        TargetPaths = records.Select(s => s.TargetPath)
            .Except(reserved ?? [], StringComparer.OrdinalIgnoreCase).Where(File.Exists).ToArray();
        if (TargetPaths.Length == 0) return;
        Files.ItemsSource = TargetPaths;
        DeleteOption.Content = TargetPaths.Length == 1 ? Text("TxtDeleteFile") : string.Format(Text("TxtDeleteFiles"), TargetPaths.Length);
        DeleteOption.Visibility = Visibility.Visible;
    }

    private void OnConfirm(object sender, RoutedEventArgs e) => DialogResult = true;
}
