using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IdmLite.Core;

namespace IdmLite.App;

public partial class MainWindow
{
    private Task? _pendingRemoval;

    private DownloadSnapshot[] SelectedRecords() =>
        Transfers.SelectedItems.Cast<DownloadRow>().Select(r => r.Item).ToArray();

    private static bool CanRetry(DownloadSnapshot item) =>
        item.Status is DownloadStatus.Failed or DownloadStatus.Cancelled or DownloadStatus.Paused;

    private DataGridRow? RowAt(object source) => source is DependencyObject element
        ? ItemsControl.ContainerFromElement(Transfers, element) as DataGridRow : null;

    private void OnRowRightClick(object sender, MouseButtonEventArgs e)
    {
        if (RowAt(e.OriginalSource) is not { } row) return;
        if (!row.IsSelected) Transfers.SelectedItem = row.Item;
        Transfers.Focus();
    }

    private void OnMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (_busy || _stopping || Transfers.SelectedItems.Count == 0 ||
            (e.CursorLeft >= 0 && RowAt(e.OriginalSource) is not { IsSelected: true }))
        {
            e.Handled = true;
            return;
        }
        PrepareRecordMenu();
    }

    private void PrepareRecordMenu()
    {
        var records = SelectedRecords();
        RetryItem.IsEnabled = records.Length > 0 && records.All(CanRetry);
        FolderItem.IsEnabled = FolderButton.IsEnabled;
        PropertiesItem.IsEnabled = DetailsButton.IsEnabled;
        RemoveListItem.IsEnabled = records.Any(s => !s.HiddenFromList);
        RemoveListItem.InputGestureText = InHistory ? "" : "Delete";
        RemoveHistoryItem.Visibility = InHistory ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnRetry(object sender, RoutedEventArgs e)
    {
        var records = SelectedRecords();
        if (_busy || records.Length == 0 || !records.All(CanRetry)) return;
        Run(() =>
        {
            foreach (var item in records) _manager.Resume(item.Id);
        });
    }

    private void OnCopyLink(object sender, RoutedEventArgs e)
    {
        var records = SelectedRecords();
        if (records.Length == 0) return;
        Run(() =>
        {
            Clipboard.SetText(string.Join(Environment.NewLine, records.Select(s => s.Url)));
            _sequence = GetClipboardSequenceNumber();
            ClearClipboardProposal();
        });
    }

    private async void OnRemoveSelection(object sender, RoutedEventArgs e) =>
        await ConfirmRemovalAsync(InHistory ? RemovalScope.History : RemovalScope.List);

    private async void OnRemoveList(object sender, RoutedEventArgs e) =>
        await ConfirmRemovalAsync(RemovalScope.List);

    private async void OnRemoveHistory(object sender, RoutedEventArgs e) =>
        await ConfirmRemovalAsync(RemovalScope.History);

    private async void OnClearHistory(object sender, RoutedEventArgs e) =>
        await ConfirmRemovalAsync(RemovalScope.AllHistory);

    private DownloadSnapshot[] RemovalCandidates(RemovalScope scope) => scope switch
    {
        RemovalScope.List => SelectedRecords().Where(s => !s.HiddenFromList).ToArray(),
        RemovalScope.History when InHistory => SelectedRecords().Where(s => s.IsInHistory).ToArray(),
        RemovalScope.AllHistory when InHistory => _items.Select(r => r.Item).Where(s => s.IsInHistory).ToArray(),
        _ => []
    };

    private async Task ConfirmRemovalAsync(RemovalScope scope)
    {
        if (_busy || _stopping) return;
        // Freeze the scope before opening the dialog. Completed downloads can enter history while it is open.
        var records = RemovalCandidates(scope);
        if (records.Length == 0) return;
        _busy = true;
        UpdateSelection();
        try
        {
            var ids = records.Select(s => s.Id).ToHashSet();
            var reserved = _items.Where(r => !ids.Contains(r.Item.Id)).Select(r => r.Item.TargetPath);
            var dialog = new RemoveDialog(this, scope, records, reserved);
            if (dialog.ShowDialog() != true || _stopping) return;
            _pendingRemoval = scope == RemovalScope.List
                ? _manager.RemoveFromListAsync(ids)
                : dialog.DeleteFiles
                    ? _manager.RemoveFromHistoryAsync(ids, dialog.TargetPaths)
                    : _manager.RemoveFromHistoryAsync(ids);
            await _pendingRemoval;
        }
        catch (Exception ex) { ShowError(ex); }
        finally
        {
            _pendingRemoval = null;
            _busy = false;
            Refresh();
        }
    }
}
