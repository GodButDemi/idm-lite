using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using IdmLite.Core;

namespace IdmLite.App;

public partial class MainWindow
{
    // Runs only in the isolated --manual-smoke-test profile. Use the actual
    // buttons, modal form, manager and file on disk, with a loopback-only source.
    internal async Task CheckManualDownloadAsync()
    {
        ShowActivated = false;
        ShowInTaskbar = false;
        Show();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (!IsLoaded || !IsVisible || !AddUrlButton.IsEnabled || !AddUrlButton.IsVisible ||
            SmartAppControlBanner.IsVisible != App.SmartAppControlEnabled ||
            BrowserNotice.IsVisible == OptionalBrowser.Available ||
            InstallExtension.IsEnabled != OptionalBrowser.Available)
            throw new InvalidOperationException("Unexpected startup or extension controls.");

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var bytes = new byte[128 * 1024];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)(i % 251);
        string expected = Convert.ToHexString(SHA256.HashData(bytes));
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var url = $"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/manual-proof.bin";
        Task fixture = ServeProofAsync(server, bytes, timeout.Token);

        var submit = Dispatcher.InvokeAsync(() =>
        {
            var form = OwnedWindows.OfType<AddDialog>().Single();
            try
            {
                if (!form.IsVisible || form.BrowserInfo.IsVisible)
                    throw new InvalidOperationException("Expected the manual URL dialog.");
                form.Addresses.Text = url;
                form.SubmitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            finally { if (form.IsVisible) form.Close(); }
        }, DispatcherPriority.ApplicationIdle);
        AddUrlButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await submit.Task;

        DownloadSnapshot item;
        do
        {
            await Task.Delay(100, timeout.Token);
            Refresh();
            item = _manager.GetAll().Single();
            if (item.Status is DownloadStatus.Failed or DownloadStatus.Cancelled or DownloadStatus.Paused)
                throw new InvalidOperationException("Manual download stopped: " + item.Error);
        } while (item.Status != DownloadStatus.Completed);
        await fixture;
        if (item.DownloadedBytes != bytes.Length || !expected.Equals(item.Sha256, StringComparison.OrdinalIgnoreCase) ||
            !bytes.AsSpan().SequenceEqual(File.ReadAllBytes(item.TargetPath)) || Transfers.Items.Count != 1)
            throw new InvalidDataException("Local download differs from the source.");
        File.Copy(item.TargetPath, Path.Combine(AppContext.BaseDirectory, "manual-proof.bin"));
        await SaveWindowImageAsync(Path.Combine(AppContext.BaseDirectory, "idmLite-manual.png"));
        using var output = File.Open(Path.Combine(AppContext.BaseDirectory, "manual-smoke.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            browserAvailable = OptionalBrowser.Available,
            browserStatus = OptionalBrowser.Status.ToString(),
            windowVisible = IsVisible,
            smartAppControlBanner = SmartAppControlBanner.IsVisible,
            browserNoticeVisible = BrowserNotice.IsVisible,
            commit = AboutDialog.ShortCommit,
            downloadedBytes = item.DownloadedBytes,
            sha256 = expected
        });
    }

    private static async Task ServeProofAsync(TcpListener server, byte[] bytes, CancellationToken token,
        bool requireMarker = false)
    {
        var path = requireMarker ? "/echo-cookie" : "/manual-proof.bin";
        bool sawHead = false;
        while (true)
        {
            using var client = await server.AcceptTcpClientAsync(token).ConfigureAwait(false);
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true);
            string? line = await reader.ReadLineAsync(token).ConfigureAwait(false);
            if (line != $"HEAD {path} HTTP/1.1" && line != $"GET {path} HTTP/1.1")
                throw new InvalidDataException("Unexpected loopback request.");
            bool marker = false;
            while (await reader.ReadLineAsync(token).ConfigureAwait(false) is { Length: > 0 } field)
            {
                if (!field.StartsWith("Cookie:", StringComparison.OrdinalIgnoreCase)) continue;
                if (marker || !requireMarker || field[7..].Trim() != "oturum=ABC123")
                    throw new InvalidDataException("Unexpected loopback header.");
                marker = true;
            }
            sawHead |= line.StartsWith("HEAD ", StringComparison.Ordinal);
            if (requireMarker && (!marker || !sawHead))
                throw new InvalidDataException("Missing synthetic marker or HEAD.");
            var header = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {bytes.Length}\r\n" +
                "Content-Type: application/octet-stream\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(header, token).ConfigureAwait(false);
            if (line.StartsWith("GET ", StringComparison.Ordinal))
            {
                await stream.WriteAsync(bytes, token).ConfigureAwait(false);
                return;
            }
        }
    }
}
