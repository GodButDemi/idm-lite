using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using IdmLite.Core;
using static IdmLite.App.Presentation;

namespace IdmLite.App;

public partial class FeedbackDialog : Window
{
    private const int MaxMailtoLength = 1800;
    private readonly FeedbackService _service;
    private readonly FeedbackLog _log;
    private readonly bool _english;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private FeedbackMessage _message = new("", "");
    private CancellationTokenSource? _sending;
    private string? _logText;

    internal FeedbackDialog(Window owner, FeedbackLog log, FeedbackService service, bool english)
    {
        Owner = owner;
        MaxHeight = SystemParameters.WorkArea.Height - 30;
        InitializeComponent();
        _log = log;
        _service = service;
        _english = english;
        Delivery.Text = string.Format(Text("TxtDelivery"), FeedbackConfig.Recipient);
        LogPath.Text = log.DirectoryPath;
        CategoryBox.ItemsSource = new[] { Text("TxtBug"), Text("TxtSuggestion"), Text("CatOther") };
        CategoryBox.SelectedIndex = 0;
        CategoryBox.SelectionChanged += OnEdit;
        DescriptionBox.TextChanged += OnEdit;
        EmailBox.TextChanged += OnEdit;
        IncludeSystem.Checked += OnEdit;
        IncludeSystem.Unchecked += OnEdit;
        IncludeLog.Checked += OnEdit;
        IncludeLog.Unchecked += OnEdit;
        _timer.Tick += (_, _) => RefreshSendButton();
        Loaded += (_, _) => _timer.Start();
        UpdatePreview();
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        _sending?.Cancel();
        base.OnClosed(e);
    }

    private void OnEdit(object sender, RoutedEventArgs e)
    {
        Outcome.Visibility = Visibility.Collapsed;
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        bool system = IncludeSystem.IsChecked == true;
        bool log = IncludeLog.IsChecked == true;
        if (log) _logText ??= _log.ReadToday();
        else _logText = null;
        bool unavailable = log && string.IsNullOrEmpty(_logText);
        LogHint.Text = Text(unavailable ? "TxtNoLog" : "TxtLogNote");
        LogHint.Foreground = Brush(unavailable ? "Waiting" : "Muted");
        _message = new FeedbackMessage(CategoryBox.SelectedItem as string ?? "", DescriptionBox.Text,
            EmailBox.Text, system ? AboutDialog.AppVersion : null,
            system ? RuntimeInformation.OSDescription : null, _logText);
        Counter.Text = $"{DescriptionBox.Text.Length} / {DescriptionBox.MaxLength}";
        Summary.Text = _message.FormatSummary(_english);
        InvalidEmail.Visibility = !string.IsNullOrWhiteSpace(_message.Description) && !_message.IsValid
            ? Visibility.Visible : Visibility.Collapsed;
        if (Fallback.Visibility == Visibility.Visible) RefreshMailLabel();
        RefreshSendButton();
    }

    private void RefreshSendButton()
    {
        int remaining = (int)Math.Ceiling(_service.RetryAfter.TotalSeconds);
        bool busy = _sending != null;
        SendButton.IsEnabled = !busy && remaining == 0 && _message.IsValid;
        Cooldown.Text = busy || remaining == 0 ? "" : string.Format(Text("TxtCooldown"), remaining);
    }

    private void SetStatus(string key, string color)
    {
        Outcome.Foreground = Brush(color);
        Outcome.Text = Text(key);
        Outcome.Visibility = Visibility.Visible;
    }

    private async void OnSend(object sender, RoutedEventArgs e) => await SubmitAsync();

    internal async Task SubmitAsync()
    {
        if (!SendButton.IsEnabled || _sending != null) return;
        using var cancellation = new CancellationTokenSource();
        _sending = cancellation;
        Editor.IsEnabled = false;
        Fallback.Visibility = Outcome.Visibility = Visibility.Collapsed;
        SendButton.Content = Text("TxtSending");
        RefreshSendButton();
        FeedbackResult result;
        try { result = await _service.SendAsync(_message, cancellation.Token); }
        finally
        {
            _sending = null;
            Editor.IsEnabled = true;
            SendButton.Content = Text("TxtSend");
            RefreshSendButton();
        }
        if (cancellation.IsCancellationRequested) return;

        switch (result)
        {
            case FeedbackResult.Sent:
                _log.Write(FeedbackEvent.FeedbackSent);
                SetStatus("TxtFeedbackAccepted", "Accent");
                break;
            case FeedbackResult.Failed:
                _log.Write(FeedbackEvent.FeedbackFailed);
                SetStatus("TxtFeedbackFailed", "Problem");
                Fallback.Visibility = Visibility.Visible;
                RefreshMailLabel();
                break;
            case FeedbackResult.Blocked:
                SetStatus("TxtWaitSend", "Waiting");
                break;
            case FeedbackResult.Invalid:
                SetStatus("TxtBadEmail", "Problem");
                break;
        }
    }

    private void OnOpenLog(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(_log.DirectoryPath) { UseShellExecute = true }); }
        catch (Win32Exception) { SetStatus("TxtLogFolderMissing", "Problem"); }
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (CopyMessage()) SetStatus("TxtMessageCopied", "Accent");
    }

    private bool CopyMessage()
    {
        try
        {
            _message.CopyTo(Clipboard.SetText, _english);
            return true;
        }
        catch (ExternalException)
        {
            SetStatus("TxtCopyFailed", "Problem");
            return false;
        }
    }

    private void RefreshMailLabel() =>
        MailButton.Content = Text(_message.GetMailto(_english).Length > MaxMailtoLength ? "TxtCopyAndMail" : "TxtMail");

    private void OnMail(object sender, RoutedEventArgs e)
    {
        string uri = _message.GetMailto(_english);
        // Long mailto URIs can be truncated by the mail client. Offer the full text via clipboard.
        if (uri.Length > MaxMailtoLength)
        {
            if (!CopyMessage()) return;
            uri = uri.Split("&body=", 2)[0];
            SetStatus("TxtPasteMessage", "Accent");
        }
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch (Win32Exception) { SetStatus("TxtMailFailed", "Problem"); }
    }
}
