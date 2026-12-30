using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using IdmLite.Core;

namespace IdmLite.App;

public partial class AddDialog : Window
{
    public List<DownloadRequest> Requests { get; } = [];
    private readonly bool _fromBrowser;
    private bool _browserCookie;
    private readonly bool _english;
    private readonly string _defaultFolder;
    private string? _chosenFolder;

    internal sealed record Suggestion(string? Url, string? FinalUrl, string? SuggestedFilename,
        string? ContentType, long? TotalBytes, string? Referrer, string? UserAgent, string? CookieHeader,
        bool CookieTruncated)
    {
        public override string ToString() => nameof(Suggestion);
    }

    internal AddDialog(Window parent, AppSettings settings, Suggestion message)
        : this(parent, settings, string.IsNullOrEmpty(message.FinalUrl) ? message.Url : message.FinalUrl)
    {
        _fromBrowser = true;
        CancelButton.Click += (_, _) => Close();
        BrowserInfo.Visibility = Visibility.Visible;
        SuggestedName.Text = message.SuggestedFilename ?? "";
        FileInfo.Text = string.Join("   ·   ", new[] { message.ContentType,
            message.TotalBytes is >= 0 ? Presentation.Size(message.TotalBytes.Value) : null }
            .Where(value => !string.IsNullOrEmpty(value)));
        OriginalLink.Text = message.Url;
        OriginalLink.Visibility = message.Url == Addresses.Text ? Visibility.Collapsed : Visibility.Visible;
        SourcePage.Text = message.Referrer ?? "";
        if (!string.IsNullOrWhiteSpace(message.UserAgent)) Agent.Text = message.UserAgent;
        Cookie.Password = message.CookieHeader ?? "";
        _browserCookie = Cookie.Password.Length > 0;
        if (_browserCookie || message.CookieTruncated)
        {
            BrowserCookieNotice.Text = Presentation.Text(message.CookieTruncated
                ? "TxtBrowserCookieTruncated" : "TxtBrowserCookie");
            BrowserCookieNotice.Visibility = Visibility.Visible;
        }
        Cookie.PasswordChanged += (_, _) => BrowserCookieNotice.Visibility = Visibility.Collapsed;
        Addresses.TextChanged += (_, _) =>
        {
            Cookie.Clear();
            _browserCookie = false;
            BrowserCookieNotice.Visibility = Visibility.Collapsed;
        };
        RequestHeaders.IsExpanded = true;
    }

    public AddDialog(Window parent, AppSettings settings, string? urls = null)
    {
        Owner = parent;
        MaxHeight = SystemParameters.WorkArea.Height - 30;
        InitializeComponent();
        _english = settings.Language == "en";
        _defaultFolder = settings.DownloadDirectory;
        ResetFolder.Content = _english ? "Reset" : "Sıfırla";
        UpdateDestination(null);
        Addresses.TextChanged += (_, _) => UpdateSaveName();
        Cookie.PasswordChanged += (_, _) => CookieWarning.Visibility =
            ManualCookieInput.IsTooLong(Cookie.Password) ? Visibility.Visible : Visibility.Collapsed;
        SizeChanged += KeepActionsVisible;
        Addresses.Text = urls ?? "";
        UpdateSaveName();
        Agent.Text = settings.UserAgent;
        var later = DateTime.Now.AddHours(1);
        Day.SelectedDate = later.Date;
        Day.DisplayDateStart = DateTime.Today;
        Time.Text = later.ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    private void UpdateSaveName()
    {
        bool single = Addresses.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length <= 1;
        SaveAsName.IsEnabled = single;
        if (!single) SaveAsName.Clear();
        SaveAsName.PlaceholderText = single
            ? (_english ? "File name with extension (optional)" : "Uzantısıyla dosya adı (isteğe bağlı)")
            : (_english ? "Automatic names for multiple links" : "Çoklu bağlantıda adlar otomatik belirlenir");
        System.Windows.Automation.AutomationProperties.SetName(SaveAsName, SaveAsName.PlaceholderText);
    }

    private void UpdateDestination(string? chosen)
    {
        _chosenFolder = chosen;
        Destination.Text = chosen ?? _defaultFolder;
        ResetFolder.Visibility = chosen == null ? Visibility.Collapsed : Visibility.Visible;
        FolderHint.Text = chosen == null
            ? (_english ? "Saved in a category subfolder. Browse to choose a different destination."
                : "Kategori alt klasörüne kaydedilir. Başka bir hedef için klasör seçin.")
            : (_english ? "Saved directly in this folder. Existing files are kept."
                : "Doğrudan bu klasöre kaydedilir. Mevcut dosyaların üzerine yazılmaz.");
    }

    private void OnChooseFolder(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFolderDialog { Title = Presentation.Text("TxtFolder") };
        if (Directory.Exists(Destination.Text)) picker.InitialDirectory = Destination.Text;
        if (picker.ShowDialog(this) == true) UpdateDestination(picker.FolderName);
    }

    private void OnResetFolder(object sender, RoutedEventArgs e) => UpdateDestination(null);

    private void KeepActionsVisible(object sender, SizeChangedEventArgs e)
    {
        if (!IsLoaded || !e.HeightChanged) return;
        // The header section grows downward after the dialog has already been centered.
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        var area = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
        double scale = System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleY;
        MaxHeight = area.Height / scale - 30;
        double bottom = area.Bottom / scale - 10;
        if (Top + ActualHeight > bottom)
            Top = Math.Max(area.Top / scale + 10, bottom - ActualHeight);
    }

    private void OnSubmit(object sender, RoutedEventArgs e)
    {
        var links = new List<string>();
        var lines = Addresses.Text.Split('\n', StringSplitOptions.TrimEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length == 0)
                continue;
            if (!Presentation.IsLink(lines[i]))
            {
                Warn("TxtBadUrl", i + 1);
                return;
            }
            links.Add(lines[i]);
        }
        if (links.Count == 0) { Warn("TxtRequiredUrl"); return; }
        if (!Presentation.ReadLimit(Limit.Text, out int limit)) { Warn("TxtBadLimit"); return; }
        string cookie = Cookie.Password.Trim();
        string agent = Agent.Text.Trim();
        string referer = SourcePage.Text.Trim();
        if (referer.Length > 0 && (referer.Any(char.IsControl) || !Presentation.IsLink(referer)))
        {
            Warn("TxtBadReferer");
            SourcePage.Focus();
            return;
        }
        if (cookie.Any(char.IsControl) || agent.Any(char.IsControl)) { Warn("TxtBadHeaders"); return; }
        if (cookie.Length > 0 && links.Count != 1) { Warn("TxtCookieHint"); return; }

        DateTimeOffset? scheduled = null;
        if (Schedule.IsChecked == true)
        {
            if (Day.SelectedDate is not DateTime date ||
                !TimeOnly.TryParseExact(Time.Text.Trim(), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var clock) ||
                TimeZoneInfo.Local.IsInvalidTime(date.Date + clock.ToTimeSpan()) ||
                date.Date + clock.ToTimeSpan() <= DateTime.Now)
            {
                Warn("TxtBadTime");
                return;
            }
            scheduled = new DateTimeOffset(date.Date + clock.ToTimeSpan());
        }
        if (ManualCookieInput.IsTooLong(cookie))
        {
            string limited = ManualCookieInput.Fit(cookie);
            var prompt = limited.Length == 0 ? "TxtCookieOmit" : "TxtCookieShorten";
            if (MessageBox.Show(this, Presentation.Text(prompt), Title, MessageBoxButton.YesNo,
                    MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            {
                Cookie.Focus();
                return;
            }
            cookie = limited;
        }
        foreach (var link in links)
            Requests.Add(new DownloadRequest(link, cookie.Length == 0 ? null : cookie,
                agent.Length == 0 ? null : agent, limit, scheduled, Referer: referer.Length == 0 ? null : referer)
                {
                    BrowserCookie = _browserCookie && cookie.Length > 0,
                    SaveDirectory = _chosenFolder,
                    SaveName = links.Count == 1 && !string.IsNullOrWhiteSpace(SaveAsName.Text)
                        ? SaveAsName.Text.Trim() : null
                });

        if (_fromBrowser) Close();
        else DialogResult = true;
    }

    private void Warn(string key, params object[] args) =>
        MessageBox.Show(this, string.Format(Presentation.Text(key), args), Title,
            MessageBoxButton.OK, MessageBoxImage.Warning);
}
