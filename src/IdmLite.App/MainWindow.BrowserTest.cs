using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using IdmLite.Browser;
using IdmLite.Core;
using Microsoft.Win32;

namespace IdmLite.App;

public partial class MainWindow
{
    internal async Task CheckInstalledHostAsync()
    {
        Opacity = 0;
        ShowInTaskbar = false;
        ShowActivated = false;
        Show();
        string testKey = @"Software\idmLite-Tests-" + Guid.NewGuid().ToString("N");
        string path = Path.Combine(_settings.DownloadDirectory, "native");
        string sentinel = Path.Combine(_settings.DownloadDirectory, "download.txt");
        File.WriteAllText(sentinel, "unrelated");
        try
        {
            using var root = Registry.CurrentUser.CreateSubKey(testKey);
            var install = new BrowserInstall(root, path);
            try
            {
                await Task.Run(install.Install);
                if (!install.IsRegistered()) throw new InvalidOperationException("Missing registry entry.");
                VerifyManifest("chrome", "allowed_origins", BrowserInstall.Origin);
                VerifyManifest("firefox", "allowed_extensions", BrowserInstall.FirefoxId);
                await CheckBrowserIntegrationAsync(install);
            }
            finally { await Task.Run(install.Uninstall); }
            if (install.IsRegistered() || Directory.Exists(path) || File.ReadAllText(sentinel) != "unrelated")
                throw new InvalidOperationException("Browser uninstall failed.");

            void VerifyManifest(string name, string field, string expected)
            {
                using var json = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(path, name + ".json")));
                var manifest = json.RootElement;
                if (manifest.GetProperty("path").GetString() != install.HostPath ||
                    manifest.GetProperty("type").GetString() != "stdio" ||
                    manifest.GetProperty("name").GetString() != BrowserInstall.HostName ||
                    manifest.GetProperty(field).EnumerateArray().Single().GetString() != expected)
                    throw new InvalidDataException(name + " host manifest mismatch.");
            }
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(testKey, false); }
    }

    // Exercise the packaged native executable, production pipe identity checks, WPF and disk.
    // The only source is the loopback fixture and the only permitted value is its public marker.
    private async Task CheckCookieDownloadAsync(string host, string requestId)
    {
        const string marker = "oturum=ABC123";
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var url = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/echo-cookie";
        var fixture = ServeProofAsync(listener, Encoding.ASCII.GetBytes(marker), timeout.Token, requireMarker: true);
        await VerifyHostProcessAsync(host, new BrowserMessage
        {
            Type = "addDownload", RequestId = requestId, Url = url, FinalUrl = url,
            CookieHeader = marker, CookieTruncated = false, SuggestedFilename = "fixture.txt"
        });
        var form = OwnedWindows.OfType<AddDialog>().Single();
        if (form.Cookie.Password != marker || form.Addresses.Text != url ||
            form.BrowserCookieNotice.Text != Presentation.Text("TxtBrowserCookie") || _manager.GetAll().Any())
            throw new InvalidOperationException("Unexpected cookie preview.");
        form.SubmitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!form.Requests.Single().BrowserCookie) throw new InvalidOperationException("Incorrect cookie scope.");
        await fixture;
        DownloadSnapshot item;
        do
        {
            await Task.Delay(50, timeout.Token);
            item = _manager.GetAll().Single();
            if (item.Status is DownloadStatus.Paused or DownloadStatus.Failed or DownloadStatus.Cancelled)
                throw new IOException("Browser fixture download stopped.");
        } while (item.Status != DownloadStatus.Completed);
        if (File.ReadAllText(item.TargetPath) != marker)
            throw new InvalidDataException("Browser fixture file does not match.");
    }

    private static async Task VerifyHostProcessAsync(string executable, BrowserMessage message)
    {
        using var host = Process.Start(new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true
        }) ?? throw new IOException("Host failed to start.");
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        try
        {
            var token = stop.Token;
            var input = host.StandardInput.BaseStream;
            var output = host.StandardOutput.BaseStream;
            var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            foreach (var request in new[] { new BrowserMessage { Type = "ping", RequestId = message.RequestId },
                         new BrowserMessage { Type = "list", RequestId = message.RequestId }, message })
            {
                var bytes = JsonSerializer.SerializeToUtf8Bytes(request, json);
                var frame = new byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(frame, bytes.Length);
                await input.WriteAsync(frame, token);
                await input.WriteAsync(bytes, token);
                await input.FlushAsync(token);
                await output.ReadExactlyAsync(frame, token);
                int size = BinaryPrimitives.ReadInt32LittleEndian(frame);
                if (size is <= 0 or > BrowserProtocol.MaxBytes) throw new InvalidDataException("Invalid native length.");
                var response = new byte[size];
                await output.ReadExactlyAsync(response, token);
                var reply = JsonSerializer.Deserialize<BrowserReply>(response, json);
                if (reply is not { Ok: true, AppRunning: true } || reply.RequestId != message.RequestId ||
                    reply.ProtocolVersion != BrowserProtocol.Version) throw new IOException("Missing native ACK.");
                if (request.Type == "list" && reply.Downloads is not { Count: 0 })
                    throw new IOException("Unexpected test profile list.");
            }
        }
        finally
        {
            host.StandardInput.Close();
            await host.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }
        if (host.ExitCode != 0) throw new IOException("Native bridge exit code " + host.ExitCode);
    }
}
