using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using IdmLite.Core;
using Forms = System.Windows.Forms;
using static IdmLite.App.Presentation;

namespace IdmLite.App;

public partial class MainWindow
{
    private Forms.NotifyIcon? _tray;
    private System.Drawing.Icon? _trayIcon;
    private uint _sequence;
    private string? _proposal;
    private bool _reviewBalloon;
    private WindowState _lastState;

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    private void CreateTray()
    {
        _sequence = GetClipboardSequenceNumber();
        using var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/idm.ico")).Stream;
        _trayIcon = new System.Drawing.Icon(stream, 32, 32);
        _tray = new Forms.NotifyIcon { Text = "idmLite", Icon = _trayIcon, Visible = !_smoke };
        _tray.DoubleClick += (_, _) => Restore();
        _tray.BalloonTipClicked += (_, _) =>
        {
            Restore();
            if (_reviewBalloon && _proposal != null) ReviewClipboard();
        };
    }

    private void UpdateMenu()
    {
        if (_tray == null) return;
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(Text("TxtShow"), null, (_, _) => Restore());
        menu.Items.Add(Text("TxtAdd"), null, (_, _) => ShowAdd());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(Text("TxtQuit"), null, (_, _) => { if (IsEnabled) Close(); });
        var previous = _tray.ContextMenuStrip;
        _tray.ContextMenuStrip = menu;
        previous?.Dispose();
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (_tray == null || _stopping) return;
        if (WindowState == WindowState.Minimized) Hide();
        else _lastState = WindowState;
    }

    private void Restore()
    {
        if (_stopping) return;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = _lastState;
        Activate();
    }

    private void NotifyError(DownloadSnapshot item)
    {
        _reviewBalloon = false;
        _tray?.ShowBalloonTip(5000, Text("TxtPartError"), item.FileName, Forms.ToolTipIcon.Warning);
    }

    private static string? ReadClipboard()
    {
        try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
        catch (ExternalException) { return null; }
    }

    private void CheckClipboard()
    {
        if (!_settings.MonitorClipboard) return;
        uint current = GetClipboardSequenceNumber();
        if (current == _sequence) return;
        string? value = ReadClipboard();
        if (value == null) return;
        _sequence = current;
        ClearClipboardProposal();
        if (value.Length is 0 or > 131072) return;
        var urls = value.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (urls.Length == 0 || !urls.All(IsLink)) return;
        _proposal = value;
        ClipboardBar.Visibility = Visibility.Visible;
        if (!IsVisible)
        {
            _reviewBalloon = true;
            _tray?.ShowBalloonTip(4000, "idmLite", Text("TxtFound"), Forms.ToolTipIcon.Info);
        }
    }

    private void ClearClipboardProposal()
    {
        _proposal = null;
        _reviewBalloon = false;
        ClipboardBar.Visibility = Visibility.Collapsed;
    }

    private void OnIgnore(object sender, RoutedEventArgs e) => ClearClipboardProposal();
    private void OnReview(object sender, RoutedEventArgs e) => ReviewClipboard();

    private void ReviewClipboard()
    {
        var urls = _proposal;
        ClearClipboardProposal();
        ShowAdd(urls);
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_stopping) return;
        e.Cancel = true;
        Hide();
        // Leave the current Closing event before shutdown closes all owned windows.
        await Dispatcher.Yield(DispatcherPriority.Background);
        try { await StopAsync(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error); }
        Application.Current.Shutdown();
    }

    internal async Task StopAsync()
    {
        _stopping = true;
        _timer.Stop();
        if (_browserServer != null) await _browserServer.DisposeAsync();
        if (_windowServer != null) await _windowServer.DisposeAsync();
        if (_tray != null)
        {
            _tray.Visible = false;
            _tray.ContextMenuStrip?.Dispose();
            _tray.Dispose();
        }
        _trayIcon?.Dispose();
        if (_pendingRemoval != null)
            await _pendingRemoval.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await _registrationTask.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await _manager.DisposeAsync();
        _log.Write(FeedbackEvent.Stopped);
    }

    internal async Task SmokeTestAsync()
    {
        Opacity = 0;
        ShowInTaskbar = false;
        ShowActivated = false;
        Show();
        if (SmartAppControlBanner.IsVisible != App.SmartAppControlEnabled)
            throw new InvalidOperationException("Unexpected Smart App Control startup notice.");
        var example = new DownloadSnapshot(Guid.NewGuid(), "https://example.invalid/demo.zip", "demo.zip",
            Path.Combine(_settings.DownloadDirectory, "demo.zip"), Category.Program, DownloadStatus.Downloading,
            1024 * 1024 * 12, 1024 * 1024 * 4, 1024 * 128, 0, null, null, null, 8, "application/zip",
            [], DateTimeOffset.Now);
        var row = new DownloadRow(example);
        _items.Add(row);
        foreach (bool light in new[] { false, true })
        {
            if (light)
            {
                _settings = _settings with { LightTheme = true, Language = "en" };
                Presentation.Apply(_settings);
                Localize();
            }
            ShowSmartAppControlBanner(true);
            row.Update(example);
            ApplyFilter();
            Transfers.SelectedItem = row;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            if (Transfers.Items.Count != 1 || !PauseButton.IsEnabled ||
                Heading.Text != (light ? "All downloads" : "Tüm indirmeler"))
                throw new InvalidOperationException("Window smoke check failed.");
            if (RowFolderColumn.GetCellContent(row) is not System.Windows.Controls.ContentPresenter cell ||
                System.Windows.Media.VisualTreeHelper.GetChildrenCount(cell) != 1 ||
                System.Windows.Media.VisualTreeHelper.GetChild(cell, 0) is not System.Windows.Controls.Button
                    { IsVisible: true, IsEnabled: true } folder ||
                folder.DataContext != row || !Equals(folder.ToolTip, Text("TxtOpenFolder")))
                throw new InvalidOperationException("Row folder button missing or bound to the wrong item.");
            if (!SmartAppControlBanner.IsVisible || SmartAppControlBannerMessage.Text != Text("TxtSmartAppControlBanner"))
                throw new InvalidOperationException("Missing localized Smart App Control notice.");
            CloseSmartAppControlBanner.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            if (SmartAppControlBanner.IsVisible || _settings.HideSmartAppControlBanner)
                throw new InvalidOperationException("Closing the notice should only hide it for this session.");
            var previousSettings = _settings;
            _settings = _settings with { HideSmartAppControlBanner = true };
            ShowSmartAppControlBanner(true);
            _settings = previousSettings;
            if (SmartAppControlBanner.IsVisible)
                throw new InvalidOperationException("Smart App Control notice preference ignored.");
            ShowSmartAppControlBanner(false);
            if (SmartAppControlBanner.IsVisible)
                throw new InvalidOperationException("Smart App Control notice shown while off.");
            var completed = example with { Status = DownloadStatus.Completed,
                DownloadedBytes = example.TotalBytes!.Value, BytesPerSecond = 0, Sha256 = new string('A', 64) };
            row.Update(completed);
            UpdateSelection();
            if (!DetailsButton.IsEnabled || CancelButton.IsEnabled || PauseButton.IsEnabled)
                throw new InvalidOperationException("Completed download actions failed.");
            CheckRecordActions(row, example, light);
            await CheckSetupAsync();
            await CheckBrowserIntegrationAsync();
            await CheckTransferAsync();
            File.WriteAllText(completed.TargetPath!, "smoke test");
            Window[] dialogs = [new AddDialog(this, _settings), new SettingsDialog(this, _settings),
                new AboutDialog(this), new FeedbackDialog(this, _log, new FeedbackService(new OfflineSender()), light),
                new DetailsDialog(this, example), new DetailsDialog(this, completed),
                new RemoveDialog(this, RemovalScope.List, [example]),
                new RemoveDialog(this, RemovalScope.History, [completed]),
                new RemoveDialog(this, RemovalScope.AllHistory, [completed])];
            foreach (var dialog in dialogs)
            {
                dialog.Opacity = 0;
                dialog.ShowActivated = false;
                dialog.Show();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                if (!dialog.IsLoaded) throw new InvalidOperationException(dialog.Title);
                if (dialog is AddDialog add)
                {
                    add.RequestHeaders.IsExpanded = true;
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    if (!add.SourcePage.IsVisible || add.Agent.Text != _settings.UserAgent)
                        throw new InvalidOperationException("Request header controls failed.");
                }
                if (dialog is RemoveDialog remove)
                {
                    bool list = remove.Title == Text("TxtRemoveList");
                    if (!remove.BackButton.IsDefault || !remove.BackButton.IsCancel || remove.DeleteFiles ||
                        remove.DeleteOption.IsVisible == list || remove.Warning.IsVisible != list)
                        throw new InvalidOperationException("Removal confirmation failed.");
                }
                if (dialog is AboutDialog about &&
                    (!about.ProjectLink.IsEnabled || !about.VersionLabel.Text.Contains(AboutDialog.AppVersion) ||
                     !about.VersionLabel.Text.Contains("MIT") ||
                     !about.CommitLabel.Text.Contains(AboutDialog.ShortCommit ?? Text("TxtLocalBuild")) ||
                     (Environment.GetEnvironmentVariable("GITHUB_SHA") is { Length: 40 } sha &&
                      !about.CommitLabel.Text.Contains(sha[..8], StringComparison.OrdinalIgnoreCase))))
                    throw new InvalidOperationException("About dialog failed.");
                if (dialog is FeedbackDialog feedback) await CheckFeedbackAsync(feedback, light);
                dialog.Close();
            }
        }
    }

    private sealed class OfflineSender : IFeedbackSender
    {
        public Task<bool> SendAsync(FeedbackMessage message, CancellationToken cancellationToken = default) =>
            Task.FromException<bool>(new System.Net.Http.HttpRequestException("Mock network failure"));
    }

    private static async Task CheckFeedbackAsync(FeedbackDialog dialog, bool english)
    {
        if (dialog.Title != (english ? "Feedback" : "Geri bildirim") ||
            dialog.SendButton.IsEnabled || dialog.IncludeSystem.IsChecked != true ||
            dialog.IncludeLog.IsChecked != false || dialog.CategoryBox.Items.Count != 3 ||
            !dialog.Summary.Text.Contains(AboutDialog.AppVersion) || dialog.Summary.Text.Contains("Started"))
            throw new InvalidOperationException("Feedback defaults failed.");
        dialog.DescriptionBox.Text = "Offline check";
        dialog.EmailBox.Text = "bad-address";
        if (dialog.SendButton.IsEnabled)
            throw new InvalidOperationException("Invalid email accepted.");
        dialog.EmailBox.Clear();
        dialog.IncludeSystem.IsChecked = false;
        dialog.IncludeLog.IsChecked = true;
        if (!dialog.SendButton.IsEnabled || !dialog.Summary.Text.Contains("Started") ||
            dialog.Summary.Text.Contains(AboutDialog.AppVersion))
            throw new InvalidOperationException("Feedback selection failed.");
        await dialog.SubmitAsync();
        if (dialog.SendButton.IsEnabled || !dialog.Fallback.IsVisible || dialog.DescriptionBox.Text != "Offline check" ||
            !dialog.Summary.Text.Contains("Offline check") || string.IsNullOrEmpty(dialog.Cooldown.Text))
            throw new InvalidOperationException("Feedback fallback failed.");
    }

    private void CheckRecordActions(DownloadRow row, DownloadSnapshot active, bool light)
    {
        var archived = new DownloadRow(active with
        {
            Id = Guid.NewGuid(), FileName = "cancelled.zip", Status = DownloadStatus.Cancelled,
            TargetPath = Path.Combine(_settings.DownloadDirectory, "cancelled.zip"), HiddenFromList = true
        });
        _items.Add(archived);
        ApplyFilter();
        PrepareRecordMenu();
        if (Transfers.Items.Count != 1 || !RemoveListItem.IsEnabled ||
            RemoveHistoryItem.Visibility != Visibility.Collapsed || ClearHistoryButton.IsVisible)
            throw new InvalidOperationException("List filtering or menu failed.");

        _nav["TxtHistory"].Button.IsChecked = true;
        Transfers.SelectedItem = archived;
        PrepareRecordMenu();
        if (!RetryItem.IsEnabled || RemoveListItem.IsEnabled || !PropertiesItem.IsEnabled ||
            RemoveHistoryItem.Visibility != Visibility.Visible || !ClearHistoryButton.IsEnabled)
            throw new InvalidOperationException("History menu failed.");
        Transfers.SelectedItems.Add(row);
        ApplyFilter();
        PrepareRecordMenu();
        if (RemovalCandidates(RemovalScope.History).Length != 2 || RetryItem.IsEnabled ||
            FolderItem.IsEnabled || PropertiesItem.IsEnabled || !RemoveButton.IsEnabled)
            throw new InvalidOperationException("Multiple selection failed.");
        Search.Text = "cancelled";
        if (Transfers.Items.Count != 1 || RemovalCandidates(RemovalScope.AllHistory).Length != 2)
            throw new InvalidOperationException("Filtered clear history scope failed.");
        Search.Clear();
        _items.Remove(archived);
        row.Update(active);
        ApplyFilter();
        if (Transfers.Items.Count != 0 || ClearHistoryButton.IsEnabled ||
            EmptyTitle.Text != (light ? "No history yet" : "Henüz geçmiş yok"))
            throw new InvalidOperationException("Empty history failed.");
        ResetFilter();
    }
}
