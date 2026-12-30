using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using IdmLite.Core;
using FluentWindow = Wpf.Ui.Controls.FluentWindow;
using SymbolIcon = Wpf.Ui.Controls.SymbolIcon;
using SymbolRegular = Wpf.Ui.Controls.SymbolRegular;
using RadioButton = System.Windows.Controls.RadioButton;
using TextBlock = System.Windows.Controls.TextBlock;
using static IdmLite.App.Presentation;

namespace IdmLite.App;

public partial class MainWindow : FluentWindow
{
    private readonly DownloadManager _manager;
    private readonly ConfigStore _config;
    private readonly FeedbackLog _log;
    private readonly bool _smoke;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly ObservableCollection<DownloadRow> _items = [];
    private readonly Dictionary<Guid, DownloadRow> _byId = [];
    private readonly ICollectionView _visible;
    private readonly Dictionary<string, (RadioButton Button, TextBlock Count, Func<DownloadSnapshot, bool> Match)> _nav = [];
    private AppSettings _settings;
    private string _filter = "TxtAll";
    private bool _stopping;
    private bool _busy;
    private bool InHistory => _filter == "TxtHistory";
    private DownloadRow? Selected => Transfers.SelectedItems.Count == 1 ? Transfers.SelectedItems[0] as DownloadRow : null;

    public MainWindow(DownloadManager manager, ConfigStore config, AppSettings settings, bool smoke)
    {
        _manager = manager;
        _config = config;
        _settings = settings;
        _smoke = smoke;
        _log = new FeedbackLog(smoke ? Path.Combine(settings.DownloadDirectory, "logs") : null);
        _log.Write(FeedbackEvent.Started);
        InitializeComponent();
        ShowSmartAppControlBanner(App.SmartAppControlEnabled);
        if (!OptionalBrowser.Available)
        {
            InstallExtension.IsEnabled = false;
            BrowserNotice.SetResourceReference(TextBlock.TextProperty, OptionalBrowser.Status switch
            {
                BrowserAvailability.PolicyBlocked => "TxtBrowserBlocked",
                BrowserAvailability.Missing => "TxtBrowserMissing",
                _ => "TxtBrowserUnavailable"
            });
            BrowserNotice.Visibility = Visibility.Visible;
        }
        Width = Math.Min(Width, SystemParameters.WorkArea.Width * .96);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height * .95);
        SizeChanged += (_, _) => VideoButton.Visibility = ActualWidth >= 1060 ? Visibility.Visible : Visibility.Collapsed;
        _visible = CollectionViewSource.GetDefaultView(_items);
        Transfers.ItemsSource = _visible;
        BuildNavigation();
        _visible.Filter = Matches;
        CreateTray();
        Localize();
        Refresh(rebind: true);
        if (smoke) return;
        if (_settings.CheckForUpdates) _ = CheckForUpdatesAsync(automatic: true);
        if (OptionalBrowser.Available) RefreshInstalledExtensions();
        _timer.Tick += (_, _) => { Refresh(); CheckClipboard(); };
        _timer.Start();
    }

    private void ShowSmartAppControlBanner(bool enabled) =>
        SmartAppControlBanner.Visibility = enabled && !_settings.HideSmartAppControlBanner
            ? Visibility.Visible : Visibility.Collapsed;

    private void OnCloseSmartAppControlBanner(object sender, RoutedEventArgs e) =>
        SmartAppControlBanner.Visibility = Visibility.Collapsed;

    private void OnHideSmartAppControlBanner(object sender, RoutedEventArgs e) => Run(() =>
    {
        var next = _settings with { HideSmartAppControlBanner = true };
        _config.Save(next);
        _settings = next;
        SmartAppControlBanner.Visibility = Visibility.Collapsed;
    });

    private static bool Active(DownloadSnapshot s) => s.Status is
        DownloadStatus.Probing or DownloadStatus.Downloading or DownloadStatus.Merging;

    private void BuildNavigation()
    {
        AddFilter("TxtAll", SymbolRegular.ArrowDownload20, _ => true);
        AddFilter("TxtActive", SymbolRegular.ArrowDown20, Active);
        AddFilter("TxtQueue", SymbolRegular.List20, s => s.Status == DownloadStatus.Queued);
        AddFilter("TxtPlanned", SymbolRegular.CalendarClock20, s => s.Status == DownloadStatus.Scheduled);
        AddFilter("TxtOnHold", SymbolRegular.Pause20, s => s.Status == DownloadStatus.Paused);
        AddFilter("TxtDone", SymbolRegular.CheckmarkCircle20, s => s.Status == DownloadStatus.Completed);
        AddFilter("TxtErrors", SymbolRegular.ErrorCircle20, s => !string.IsNullOrEmpty(s.Error));
        AddFilter("TxtHistory", SymbolRegular.History20, s => s.IsInHistory);
        foreach (var category in Enum.GetValues<Category>())
            AddFilter("Cat" + category, DownloadRow.CategoryIcon(category), s => s.Category == category, true);
    }

    private void AddFilter(string key, SymbolRegular symbol, Func<DownloadSnapshot, bool> match, bool isCategory = false)
    {
        var panel = new DockPanel();
        var count = new TextBlock { Style = (Style)FindResource("SmallText") };
        DockPanel.SetDock(count, Dock.Right);
        panel.Children.Add(count);
        var icon = new SymbolIcon { Symbol = symbol, FontSize = 17, Margin = new Thickness(0, 0, 10, 0) };
        var label = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
        label.SetResourceReference(TextBlock.TextProperty, key);
        panel.Children.Add(icon);
        panel.Children.Add(label);
        var button = new RadioButton
        {
            Content = panel, Style = (Style)FindResource("NavItem"),
            IsChecked = key == _filter, GroupName = "Filters"
        };
        icon.SetBinding(ForegroundProperty, new Binding("Foreground") { Source = button });
        label.SetBinding(ForegroundProperty, new Binding("Foreground") { Source = button });
        button.Checked += (_, _) => { _filter = key; ApplyFilter(); };
        _nav.Add(key, (button, count, s => (key == "TxtHistory" || !s.HiddenFromList) && match(s)));
        (isCategory ? Categories : Filters).Children.Add(button);
    }

    private void Localize()
    {
        string[] keys = ["TxtFileName", "TxtSize", "TxtSpeed", "TxtEta", "TxtProgress", "TxtStatus"];
        for (int i = 0; i < keys.Length; i++)
            Transfers.Columns[i].Header = Text(keys[i]);
        Monitor.IsChecked = _settings.MonitorClipboard;
        LimitText.Text = $"{Text("TxtGlobal")}   {Limit(_settings.GlobalLimitKBps)}";
        UpdateMenu();
    }

    private bool Matches(object item)
    {
        var row = (DownloadRow)item;
        string query = Search.Text.Trim();
        return _nav[_filter].Match(row.Item) && (query.Length == 0 ||
            row.Item.FileName.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
            row.Item.Url.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private void ApplyFilter()
    {
        if (_nav.Count == 0) return;
        var selected = Transfers.SelectedItems.Cast<DownloadRow>().ToArray();
        _visible.Refresh();
        foreach (var row in selected)
            if (_visible.Contains(row) && !Transfers.SelectedItems.Contains(row))
                Transfers.SelectedItems.Add(row);
        Heading.Text = Text(_filter);
        Count.Text = Transfers.Items.Count.ToString();
        ClearHistoryButton.Visibility = InHistory ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Visibility = Transfers.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        bool empty = !InHistory && !_items.Any(r => !r.Item.HiddenFromList);
        bool noHistory = InHistory && !_items.Any(r => r.Item.IsInHistory);
        EmptyHint.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        if (!empty) OptionalSetup.Visibility = Visibility.Collapsed;
        EmptyTitle.Text = Text(noHistory ? "TxtNoHistory" : empty ? "TxtEmpty" : "TxtNoMatch");
        EmptyAction.Visibility = noHistory ? Visibility.Collapsed : Visibility.Visible;
        EmptyAction.Content = Text(empty ? "TxtAdd" : InHistory ? "TxtResetSearch" : "TxtClearFilter");
        UpdateSelection();
    }

    private void Refresh(bool rebind = false)
    {
        if (_stopping) return;
        var all = _manager.GetAll();
        bool changed = rebind;
        foreach (var snapshot in all.Reverse())
        {
            if (!_byId.TryGetValue(snapshot.Id, out var row))
            {
                row = new DownloadRow(snapshot);
                _byId.Add(snapshot.Id, row);
                _items.Insert(0, row);
                changed = true;
                continue;
            }
            var old = row.Item;
            bool transition = old.Status != snapshot.Status || old.Category != snapshot.Category ||
                              old.HiddenFromList != snapshot.HiddenFromList || old.IsInHistory != snapshot.IsInHistory ||
                              old.FileName != snapshot.FileName || old.Error != snapshot.Error;
            changed |= transition;
            if (snapshot.Error != null && old.Error != snapshot.Error)
            {
                _log.Write(FeedbackEvent.DownloadFailed);
                NotifyError(snapshot);
            }
            if (rebind || transition || old.DownloadedBytes != snapshot.DownloadedBytes ||
                old.TargetPath != snapshot.TargetPath || old.TotalBytes != snapshot.TotalBytes ||
                old.SegmentCount != snapshot.SegmentCount || old.StartAt != snapshot.StartAt ||
                old.BytesPerSecond != snapshot.BytesPerSecond || old.LimitKBps != snapshot.LimitKBps)
                row.Update(snapshot);
        }
        if (_byId.Count > all.Count())
        {
            var remaining = all.Select(s => s.Id).ToHashSet();
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                var id = _items[i].Item.Id;
                if (remaining.Contains(id)) continue;
                _byId.Remove(id);
                _items.RemoveAt(i);
                changed = true;
            }
        }
        if (changed)
        {
            foreach (var entry in _nav.Values)
            {
                int n = all.Count(entry.Match);
                entry.Count.Text = n == 0 ? "" : n.ToString();
            }
            ApplyFilter();
        }
        else UpdateSelection();
        SpeedText.Text = Speed(all.Sum(x => x.BytesPerSecond));
        CountText.Text = string.Format(Text("TxtActiveCount"), all.Count(Active)) + "    ·    " +
            string.Format(Text("TxtQueuedCount"), all.Count(x => x.Status == DownloadStatus.Queued));
        if (OptionalBrowser.Available) UpdateOnboarding(all.Any(Active));
    }

    private void UpdateSelection()
    {
        var item = Selected?.Item;
        bool enabled = item != null && !_busy;
        PauseButton.IsEnabled = enabled && (Active(item!) || item!.Status is DownloadStatus.Queued or DownloadStatus.Scheduled);
        ResumeButton.IsEnabled = enabled && (CanRetry(item!) || item!.Status == DownloadStatus.Scheduled);
        ResumeLabel.Text = Text(item?.Status switch
        {
            DownloadStatus.Scheduled => "TxtStartNow",
            DownloadStatus.Paused when item.IsVideo => "TxtVideoRestart",
            DownloadStatus.Cancelled or DownloadStatus.Failed => "TxtRetry",
            _ => "TxtResume"
        });
        CancelButton.IsEnabled = enabled && item!.Status is not (DownloadStatus.Completed or DownloadStatus.Cancelled);
        bool finished = item?.Status is DownloadStatus.Completed or DownloadStatus.Cancelled;
        DetailsButton.IsEnabled = enabled;
        DetailsIcon.Symbol = finished ? SymbolRegular.Info20 : SymbolRegular.Gauge20;
        DetailsLabel.Text = Text(finished ? "TxtDetails" : "TxtSpeedLimit");
        FolderButton.IsEnabled = enabled && Selected!.HasTarget;
        int count = Transfers.SelectedItems.Count;
        ClearHistoryButton.IsEnabled = InHistory && !_busy && _items.Any(r => r.Item.IsInHistory);
        SelectionPanel.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        InfoButton.Visibility = count == 1 ? Visibility.Visible : Visibility.Collapsed;
        InfoButton.IsEnabled = enabled;
        RemoveButton.IsEnabled = count != 0 && !_busy;
        RemoveButton.Content = Text(InHistory ? "TxtRemoveHistory" : "TxtRemoveList");
        if (count > 1)
        {
            SelectionText.Foreground = Brush("Muted");
            SelectionText.Text = string.Format(Text("TxtSelected"), count);
        }
        if (item == null) return;
        SelectionText.Foreground = Brush(item.Error != null ? "Problem" : "Muted");
        SelectionText.Text = item.Error ?? (item.StartAt != null && item.Status == DownloadStatus.Scheduled
            ? $"{Text("TxtPlannedStart")}   {item.StartAt.Value.ToLocalTime():g}"
            : $"{Size(item.DownloadedBytes)}   ·   {Text("TxtSegments")} {item.SegmentCount}   ·   " +
              $"{Text("TxtSpeedLimit")}   {Limit(item.LimitKBps)}");
    }

    private void OnSelection(object sender, SelectionChangedEventArgs e) => UpdateSelection();
    private void OnSearch(object sender, TextChangedEventArgs e) => ApplyFilter();
    private void OnAdd(object sender, RoutedEventArgs e) => ShowAdd();

    private void OnEmptyAction(object sender, RoutedEventArgs e)
    {
        if (InHistory) Search.Clear();
        else if (!_items.Any(r => !r.Item.HiddenFromList)) ShowAdd();
        else ResetFilter();
    }

    private void ResetFilter()
    {
        Search.Clear();
        _nav["TxtAll"].Button.IsChecked = true;
    }

    private void ShowAdd(string? urls = null)
    {
        if (_stopping || !IsEnabled) return;
        Restore();
        var dialog = new AddDialog(this, _settings, urls);
        if (dialog.ShowDialog() != true) return;
        SubmitDownloads(dialog);
    }

    private void SubmitDownloads(AddDialog dialog)
    {
        Run(() =>
        {
            ResetFilter();
            Guid last = Guid.Empty;
            foreach (var request in dialog.Requests)
                last = SubmitOrRenew(request);
            Refresh();
            if (_byId.TryGetValue(last, out var row))
            {
                Transfers.SelectedItem = row;
                Transfers.ScrollIntoView(row);
            }
        });
    }

    private void OnResume(object sender, RoutedEventArgs e)
    {
        if (ResumeButton.IsEnabled && Selected is { } row) Run(() => ResumeOrRenewSession(row.Item));
    }

    private async void OnPause(object sender, RoutedEventArgs e)
    {
        if (!PauseButton.IsEnabled || Selected is not { } row) return;
        if (row.Item.IsVideo && Active(row.Item) && MessageBox.Show(this, Text("TxtPauseVideoWarning"),
            Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        await StopTransferAsync(row.Item.Id, false);
    }

    private async void OnCancel(object sender, RoutedEventArgs e)
    {
        if (!CancelButton.IsEnabled || Selected is not { } row) return;
        if (MessageBox.Show(this, string.Format(Text("TxtCancelPrompt"), row.Item.FileName), Title,
            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
            await StopTransferAsync(row.Item.Id, true);
    }

    private async Task StopTransferAsync(Guid id, bool cancel)
    {
        _busy = true;
        UpdateSelection();
        try
        {
            await (cancel ? _manager.CancelAsync(id) : _manager.PauseAsync(id));
        }
        catch (Exception ex) { ShowError(ex); }
        finally
        {
            _busy = false;
            Refresh();
        }
    }

    private void OnDetails(object sender, RoutedEventArgs e)
    {
        if (_busy || Selected is not { } row) return;
        var dialog = new DetailsDialog(this, row.Item);
        if (dialog.ShowDialog() == true)
            Run(() => _manager.SetLimit(row.Item.Id, dialog.Rate));
    }

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_busy || _stopping || e.ChangedButton != MouseButton.Left ||
            RowAt(e.OriginalSource) is not { Item: DownloadRow row } container ||
            RowFolderColumn.GetCellContent(container)?.IsMouseOver == true) return;

        e.Handled = true;
        if (DownloadActions.PlayVideo(row.Item) is not { } player)
        {
            OpenTransfer(row.Item);
            return;
        }
        if (!File.Exists(player.FileName))
        {
            MessageBox.Show(this, Text("TxtVideoMissing"), Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        Run(() => Process.Start(player));
    }

    private void OnFolderPress(object sender, MouseButtonEventArgs e)
    {
        // A rapid second press on the folder must not open another window.
        if (e.ClickCount > 1) e.Handled = true;
    }

    private void OnRowFolder(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is Button { DataContext: DownloadRow row }) ShowInFolder(row.Item);
    }

    private void OnFolder(object sender, RoutedEventArgs e)
    {
        if (Selected is { } row) ShowInFolder(row.Item);
    }

    private void ShowInFolder(DownloadSnapshot item)
    {
        if (_busy || _stopping) return;
        if (DownloadActions.ShowInFolder(item) is not { } folder)
        {
            MessageBox.Show(this, Text("TxtNoFolder"), Title);
            return;
        }
        Run(() => Process.Start(folder));
    }

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsDialog(this, _settings);
        if (dialog.ShowDialog() == true) Run(() => SetSettings(dialog.Result));
    }

    private void OnHelp(object sender, RoutedEventArgs e)
    {
        HelpButton.ContextMenu.PlacementTarget = HelpButton;
        HelpButton.ContextMenu.IsOpen = true;
    }

    private void OnAbout(object sender, RoutedEventArgs e)
    {
        if (new AboutDialog(this).ShowDialog() == true) ShowFeedback();
    }

    private PublishedVersion? _availableUpdate;

    private async void OnCheckUpdates(object sender, RoutedEventArgs e) =>
        await CheckForUpdatesAsync(automatic: false);

    private void OnDismissUpdate(object sender, RoutedEventArgs e) => UpdateBanner.Visibility = Visibility.Collapsed;

    private void OnViewUpdate(object sender, RoutedEventArgs e)
    {
        if (_availableUpdate is not { } release) return;
        string prompt = string.Format(Text("TxtUpdatePrompt"), release.Version, release.Sha256);
        if (MessageBox.Show(this, prompt, Title, MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No) == MessageBoxResult.Yes)
            Run(() => Process.Start(new ProcessStartInfo(PublishedVersion.Site) { UseShellExecute = true }));
    }

    private async Task CheckForUpdatesAsync(bool automatic)
    {
        CheckUpdates.IsEnabled = false;
        try
        {
            var release = await PublishedVersion.FetchAsync();
            if (_stopping || (automatic && !_settings.CheckForUpdates)) return;
            if (release.NeedsDesktop(Version.Parse(AboutDialog.AppVersion)))
            {
                _availableUpdate = release;
                UpdateVersion.Text = release.Version.ToString();
                UpdateBanner.Visibility = Visibility.Visible;
                if (!automatic) OnViewUpdate(this, new RoutedEventArgs());
            }
            else
            {
                UpdateBanner.Visibility = Visibility.Collapsed;
                if (!automatic)
                {
                    var outdated = release.NeedsExtension(PortableSetup.InstalledExtension)
                        || release.NeedsExtension(PortableSetup.HelperVersion);
                    if (outdated && release.Extension > PortableSetup.BundledExtension)
                    {
                        _availableUpdate = release;
                        OnViewUpdate(this, new RoutedEventArgs());
                    }
                    else MessageBox.Show(this, Text(outdated ? "TxtUpdateHelper" : "TxtUpToDate"), Title);
                }
            }
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException or
                                   System.Text.Json.JsonException or IOException or InvalidDataException)
        {
            if (!automatic && !_stopping) MessageBox.Show(this, Text("TxtUpdateFailed"), Title);
        }
        finally { CheckUpdates.IsEnabled = true; }
    }

    private void OnFeedback(object sender, RoutedEventArgs e) => ShowFeedback();

    internal void ShowFeedback() =>
        new FeedbackDialog(this, _log, FeedbackService.Shared, _settings.Language == "en").ShowDialog();

    private void OnClipboardClick(object sender, RoutedEventArgs e)
    {
        Run(() => SetSettings(_settings with { MonitorClipboard = Monitor.IsChecked == true }));
        Monitor.IsChecked = _settings.MonitorClipboard;
    }

    private void SetSettings(AppSettings settings)
    {
        _config.Save(settings);
        _manager.ApplySettings(settings);
        bool themeChanged = _settings.LightTheme != settings.LightTheme || _settings.Language != settings.Language;
        _settings = settings;
        if (themeChanged) Presentation.Apply(settings);
        if (!settings.MonitorClipboard) ClearClipboardProposal();
        if (!settings.CheckForUpdates) UpdateBanner.Visibility = Visibility.Collapsed;
        _sequence = GetClipboardSequenceNumber();
        Localize();
        Refresh(rebind: true);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is ButtonBase && e.Key is Key.Enter or Key.Space) return;
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.N: ShowAdd(); break;
                case Key.F: Search.Focus(); Search.SelectAll(); break;
                case Key.C when Transfers.IsKeyboardFocusWithin: OnCopyLink(sender, e); break;
                case Key.V when !Search.IsKeyboardFocusWithin: ShowAdd(ReadClipboard()); break;
                default: return;
            }
        }
        else if (Keyboard.Modifiers == ModifierKeys.None && Search.IsKeyboardFocusWithin && e.Key == Key.Escape)
            Search.Clear();
        else if (Keyboard.Modifiers == ModifierKeys.None && Transfers.IsKeyboardFocusWithin)
        {
            switch (e.Key)
            {
                case Key.Enter: OnDetails(sender, e); break;
                case Key.Delete: if (!e.IsRepeat) OnRemoveSelection(sender, e); break;
                case Key.Space when ResumeButton.IsEnabled: OnResume(sender, e); break;
                case Key.Space when PauseButton.IsEnabled: OnPause(sender, e); break;
                default: return;
            }
        }
        else return;
        e.Handled = true;
    }

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception ex) { ShowError(ex); }
        finally { Refresh(); }
    }

    private void ShowError(Exception ex) =>
        MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
}
