using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using IdmLite.Browser;

namespace IdmLite.App;

public partial class MainWindow
{
    // Opening another copy of the desktop app must never count as a browser heartbeat.
    private IAsyncDisposable? _browserServer, _windowServer;
    private BrowserTransfers? _browserTransfers;

    internal void StartBrowserServers()
    {
        // The optional bridge must not close the main window if its configuration
        // cannot be loaded. The independent single-instance pipe remains available.
        try
        {
            var activation = new PipeServer(OptionalBrowser.WindowPipe, message => Dispatcher.InvokeAsync(() =>
            {
                if (_stopping || message.Type != "ping") return false;
                Restore();
                if (message.OpenSetup) RequestBrowserSetup();
                return true;
            }).Task);
            activation.Start();
            _windowServer = activation;
            _browserTransfers = new BrowserTransfers(_manager);
            var bridge = new PipeServer(BrowserProtocol.PipeName, DispatchBrowserMessage,
                BrowserRegistration.InstalledHostPath, BrowserInstall.ShippedHostPath);
            bridge.Start();
            _browserServer = bridge;
        }
        catch (Exception ex) when (ex is ArgumentException or System.IO.IOException or
            NotSupportedException or UnauthorizedAccessException or TypeInitializationException
            or System.Security.SecurityException)
        {
            _browserServer = null;
        }
    }

    private async Task<BrowserReply> DispatchBrowserMessage(BrowserMessage message)
    {
        if (_stopping) return new BrowserReply(false, true, message.RequestId);
        if (message.Type is "list" or "action" or "queueVideo")
            return await (_browserTransfers ??= new BrowserTransfers(_manager)).HandleAsync(message);
        var received = Environment.TickCount64;
        bool accepted = await Dispatcher.InvokeAsync(() =>
        {
            if (_stopping || Environment.TickCount64 - received > 4000) return false;
            if (message.Type == "ping")
            {
                if (message.OpenSetup) Restore();
                OnExtensionPing(message.OpenSetup);
                return true;
            }
            if (message.Type != "addDownload" || !IsEnabled ||
                OwnedWindows.Cast<System.Windows.Window>().Count(w => w is AddDialog or VideoDialog) >= 8) return false;

            if (!_smoke) Restore();
            if (message.Video)
            {
                if (!OptionalVideo.Available)
                {
                    if (!_smoke) Dispatcher.BeginInvoke(() => OnVideoClick(this, new System.Windows.RoutedEventArgs()));
                    return false;
                }
                return ShowVideo(message.Url!, message.SuggestedFilename);
            }
            var dialog = new AddDialog(this, _settings, new AddDialog.Suggestion(message.Url, message.FinalUrl,
                message.SuggestedFilename, message.ContentType, message.TotalBytes, message.Referrer,
                message.UserAgent, message.CookieHeader, message.CookieTruncated == true));
            if (_smoke)
            {
                dialog.Opacity = 0;
                dialog.ShowActivated = false;
                dialog.ShowInTaskbar = false;
            }
            dialog.Closed += (_, _) =>
            {
                if (!_stopping && dialog.Requests.Count != 0) SubmitDownloads(dialog);
            };
            dialog.Show();
            if (!_smoke) dialog.Activate();
            // The browser must retain its download if the window cannot be displayed.
            return dialog.IsVisible;
        }).Task;
        return new BrowserReply(accepted, true, message.RequestId);
    }

    private async Task CheckBrowserIntegrationAsync(BrowserInstall? installation = null)
    {
        var pipe = installation == null ? "idmLite-smoke-" + Guid.NewGuid().ToString("N") : BrowserProtocol.PipeName;
        var sample = new BrowserMessage
        {
            Type = "addDownload", RequestId = Guid.NewGuid().ToString("N"), Url = "https://example.invalid/item",
            FinalUrl = "https://cdn.example.invalid/file", SuggestedFilename = "Örnek.zip",
            ContentType = "application/zip", TotalBytes = 2097152,
            Referrer = "https://example.invalid/page", UserAgent = "Test/1",
            CookieHeader = "sample=" + new string('a', 4500), CookieTruncated = true
        };
        await using var server = new PipeServer(pipe, message =>
            message.RequestId == sample.RequestId ? DispatchBrowserMessage(message) :
                Task.FromResult(new BrowserReply(false, true, message.RequestId)),
            installation?.HostPath, installation == null ? null : BrowserInstall.ShippedHostPath);
        server.Start();
        if (installation != null) await VerifyHostProcessAsync(installation.HostPath, sample);
        else if (!await PipeClient.SendAsync(pipe, sample)) throw new InvalidOperationException("No dialog ACK.");
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var form = OwnedWindows.OfType<AddDialog>().Single();
        if (!form.IsVisible || form.Addresses.Text != sample.FinalUrl || form.OriginalLink.Text != sample.Url ||
            form.SourcePage.Text != sample.Referrer || form.Cookie.Password != sample.CookieHeader ||
            !form.BrowserCookieNotice.IsVisible || form.BrowserCookieNotice.Text != Presentation.Text("TxtBrowserCookieTruncated") ||
            form.Agent.Text != sample.UserAgent || form.SuggestedName.Text != sample.SuggestedFilename ||
            !form.FileInfo.Text.Contains(sample.ContentType) ||
            !form.FileInfo.Text.Contains(Presentation.Size(sample.TotalBytes.Value)) || !form.RequestHeaders.IsExpanded)
            throw new InvalidOperationException("Incorrect browser download fields.");
        string manual = "demo=1; sample=" + new string('a', 8192);
        form.Cookie.Password = manual;
        if (form.BrowserCookieNotice.IsVisible || !form.CookieWarning.IsVisible || form.Cookie.Password != manual)
            throw new InvalidOperationException("Long manual input should be preserved with a warning.");
        form.Cookie.Password = "demo=1; test=2";
        if (form.CookieWarning.IsVisible || form.Cookie.Password != "demo=1; test=2")
            throw new InvalidOperationException("Manual cookie correction was not reflected in the form.");
        form.Addresses.Text = "https://another.invalid/test";
        if (form.Cookie.Password.Length != 0) throw new InvalidOperationException("Header retained after edit.");
        form.Close();
        sample = sample with { Url = "https://example.invalid/clip", FinalUrl = null, Video = true,
            SuggestedFilename = "Deneme", CookieHeader = null, CookieTruncated = null };
        if (installation != null) await VerifyHostProcessAsync(installation.HostPath, sample);
        else if (!await PipeClient.SendAsync(pipe, sample)) throw new InvalidOperationException("No video dialog ACK.");
        var video = OwnedWindows.OfType<VideoDialog>().Single();
        if (!video.IsVisible || video.Address.Text != sample.Url || video.Caption.Text != "Deneme")
            throw new InvalidOperationException("Incorrect video fields.");
        video.Close();
        if (_manager.GetAll().Any()) throw new InvalidOperationException("Unexpected automatic download.");
        if (installation != null && _smoke)
            await CheckCookieDownloadAsync(installation.HostPath, sample.RequestId!);
    }
}
