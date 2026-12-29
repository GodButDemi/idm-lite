using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using IdmLite.Core;
using IdmLite.Video;

var temp = Directory.CreateTempSubdirectory("idmLite-video-");
var tools = new VideoTools(args.Length == 0 ? temp.CreateSubdirectory("tools").FullName : args[0]);
using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
try
{
    if (args.Length == 0)
    {
        Console.WriteLine("Video araçları geçici klasöre indirilecek. Test videosu bu bilgisayarda üretilecek.");
        await tools.InstallAsync(new Progress<int>(), CancellationToken.None);
    }
    await tools.VerifyAsync(CancellationToken.None);
    Console.WriteLine($"Araçların SHA-256 değerleri doğrulandı. {tools.Root}");
    timeout.CancelAfter(TimeSpan.FromMinutes(2));
    string fixture = temp.CreateSubdirectory("hls").FullName;
    foreach (var (name, size) in new[] { ("low", "320x180"), ("high", "640x360") })
    {
        await RunAsync("ffmpeg.exe", fixture, "-v", "error", "-nostdin",
            "-f", "lavfi", "-i", $"testsrc2=size={size}:rate=12", "-f", "lavfi", "-i", "anullsrc",
            "-t", "3", "-c:v", "libx264", "-preset", "ultrafast", "-g", "12", "-sc_threshold", "0",
            "-c:a", "aac", "-f", "hls", "-hls_time", "1", "-hls_playlist_type", "vod",
            "-hls_segment_filename", $"{name}-%02d.ts", $"{name}.m3u8");
    }
    await File.WriteAllTextAsync(Path.Combine(fixture, "master.m3u8"), """
        #EXTM3U
        #EXT-X-STREAM-INF:BANDWIDTH=300000,RESOLUTION=320x180
        low.m3u8
        #EXT-X-STREAM-INF:BANDWIDTH=1200000,RESOLUTION=640x360
        high.m3u8

        """);

    int port;
    using (var reservation = new TcpListener(IPAddress.Loopback, 0))
    {
        reservation.Start();
        port = ((IPEndPoint)reservation.LocalEndpoint).Port;
    }
    string prefix = $"http://localhost:{port}/";
    using var server = new HttpListener();
    server.Prefixes.Add(prefix);
    server.Start();
    var serving = ServeAsync(server, fixture, timeout.Token);
    try
    {
        var settings = new AppSettings { DownloadDirectory = temp.CreateSubdirectory("downloads").FullName };
        string stateDir = temp.CreateSubdirectory("state").FullName;
        await using var manager = new DownloadManager(stateDir, settings, tools);
        var id = manager.AddVideo(prefix + "master.m3u8", "Örnek");
        Console.WriteLine("Yerel HLS yayını indiriliyor. 320×180 ve 640×360 seçenekleri sunuldu.");
        DownloadSnapshot item;
        while ((item = manager.GetAll().Single(x => x.Id == id)).Status != DownloadStatus.Completed)
        {
            if (item.Status is DownloadStatus.Paused or DownloadStatus.Failed or DownloadStatus.Cancelled)
                throw new InvalidOperationException($"İndirme durdu ({item.Status}). {item.Error}");
            await Task.Delay(100, timeout.Token);
        }
        var file = new FileInfo(item.TargetPath);
        if (!file.Exists || file.Length == 0 || file.Length != item.TotalBytes || file.Length != item.DownloadedBytes)
            throw new InvalidDataException("Çıktı boyutu indirme kaydıyla uyuşmuyor.");
        await using var input = file.OpenRead();
        string hash = Convert.ToHexString(await SHA256.HashDataAsync(input, timeout.Token));
        if (hash != item.Sha256) throw new InvalidDataException("SHA-256 doğrulanamadı.");
        string size = await RunAsync("ffprobe.exe", fixture, "-v", "error", "-select_streams", "v:0",
            "-show_entries", "stream=width,height", "-of", "csv=s=x:p=0", item.TargetPath);
        // MPEG-TS may report the same video under both a program and the main stream list.
        if (!size.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct().SequenceEqual(new[] { "640x360" }))
            throw new InvalidDataException($"Beklenen 640x360, alınan {size.Trim()}.");
        if (Directory.EnumerateFiles(settings.DownloadDirectory, "*", SearchOption.AllDirectories)
                .Any(path => !path.Equals(item.TargetPath, StringComparison.OrdinalIgnoreCase)) ||
            Directory.Exists(Path.Combine(settings.DownloadDirectory, ".idmLite", id.ToString("N"))))
            throw new InvalidDataException("İndirme klasöründe geçici dosya kaldı.");
        Console.WriteLine($"Başarılı. 640×360, {file.Length} bayt, SHA-256 {hash}. Geçici dosya kalmadı.");
    }
    finally
    {
        timeout.Cancel();
        await serving;
    }
}
finally { temp.Delete(recursive: true); }

async Task<string> RunAsync(string name, string directory, params string[] arguments)
{
    var start = new ProcessStartInfo(tools.FilePath(name))
    {
        WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
        RedirectStandardOutput = true
    };
    foreach (string argument in arguments) start.ArgumentList.Add(argument);
    using var process = Process.Start(start) ?? throw new IOException($"{name} başlatılamadı.");
    var output = process.StandardOutput.ReadToEndAsync();
    try { await process.WaitForExitAsync(timeout.Token); }
    catch (OperationCanceledException)
    {
        if (!process.HasExited) process.Kill(entireProcessTree: true);
        await process.WaitForExitAsync();
        throw;
    }
    if (process.ExitCode != 0) throw new IOException($"{name} çıkış kodu {process.ExitCode}.");
    return await output;
}

static async Task ServeAsync(HttpListener listener, string fixture, CancellationToken token)
{
    // Only serve the in-memory fixture, never a client-supplied filesystem path.
    var assets = Directory.GetFiles(fixture).ToDictionary(p => "/" + Path.GetFileName(p), File.ReadAllBytes);
    try
    {
        while (true)
        {
            var context = await listener.GetContextAsync().WaitAsync(token);
            var request = context.Request;
            using var response = context.Response;
            string path = request.Url!.AbsolutePath;
            if (!IPAddress.IsLoopback(request.RemoteEndPoint.Address) ||
                request.HttpMethod is not ("GET" or "HEAD") || !assets.TryGetValue(path, out var data))
            {
                response.StatusCode = 404;
                continue;
            }
            response.ContentType = path.EndsWith(".ts", StringComparison.Ordinal) ? "video/mp2t" : "application/vnd.apple.mpegurl";
            response.ContentLength64 = data.Length;
            if (request.HttpMethod == "GET") await response.OutputStream.WriteAsync(data, token);
        }
    }
    catch (OperationCanceledException) when (token.IsCancellationRequested) { }
}
