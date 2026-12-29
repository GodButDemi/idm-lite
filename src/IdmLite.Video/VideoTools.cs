using System.IO.Compression;
using System.Security.Cryptography;
using IdmLite.Core;

namespace IdmLite.Video;

// Pin both the upstream archives and the files we execute. Never search PATH, use
// a command shell, execute a page-supplied file, or accept update URLs from a page.
public sealed partial class VideoTools : IVideoProvider
{
    private sealed record Binary(string Name, string Digest);
    private sealed record Asset(string Source, int Size, string Digest, params Binary[] Files);
    private static readonly Asset[] Assets =
    [
        new("yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp.exe", 23676803,
            "4ECF269CF8D492DF9A1E5C8B52658A2B531BB18CB7739045229707FA3D8C76B6",
            new Binary("yt-dlp.exe", "4ECF269CF8D492DF9A1E5C8B52658A2B531BB18CB7739045229707FA3D8C76B6")),
        new("GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.zip", 119467219,
            "B9BBBB3ACECE000CBEEC994F856649354E52C773807841E78908374B24D658FD",
            new Binary("ffmpeg.exe", "ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07"),
            new Binary("ffprobe.exe", "DF0199F606FAA88E9AD192732A7C3987ACFB647663534C297772E17730611A08")),
        new("denoland/deno/releases/download/v2.9.10/deno-x86_64-pc-windows-msvc.zip", 44231544,
            "A450F28DE01BCAD49005EB4A1963883E871C19A0A1F642292882E5D079F3482D",
            new Binary("deno.exe", "428008EA031E5DE664A50D321E1F628BDE45D6D40D333E861868B1AF412340B2"))
    ];
    private static readonly HttpClient Client = new(new HttpClientHandler { UseCookies = false })
        { Timeout = TimeSpan.FromMinutes(5) };
    private static readonly SemaphoreSlim InstallLock = new(1);
    public static VideoTools Default { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "idmLite", "VideoTools", "012"));
    internal VideoTools(string root) => Root = Path.GetFullPath(root);
    internal string Root { get; }
    internal static IEnumerable<string> PinnedHashes =>
        Assets.SelectMany(asset => asset.Files.Select(file => file.Digest).Prepend(asset.Digest));
    internal string FilePath(string name) => Path.Combine(Root, name);
    public bool Installed => Assets.SelectMany(a => a.Files).All(f => File.Exists(FilePath(f.Name)));

    internal static async Task<bool> MatchesAsync(string path, string digest, CancellationToken token)
    {
        if (!File.Exists(path)) return false;
        await using var stream = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, token).ConfigureAwait(false)) == digest;
    }

    private async Task<bool> ReadyAsync(Asset asset, CancellationToken token)
    {
        foreach (var binary in asset.Files)
            if (!await MatchesAsync(FilePath(binary.Name), binary.Digest, token).ConfigureAwait(false)) return false;
        return true;
    }

    internal async Task VerifyAsync(CancellationToken token)
    {
        foreach (var asset in Assets)
            if (!await ReadyAsync(asset, token).ConfigureAwait(false))
                throw new IOException("Video araçları eksik veya doğrulanamadı. Video indir penceresinden araçları onarın.");
    }

    // Called by an explicit desktop button only. Download to temporary files, then
    // replace each verified executable atomically in the per-user tool directory.
    public async Task InstallAsync(IProgress<int> progress, CancellationToken token)
    {
        await InstallLock.WaitAsync(token).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(Root);
            int done = 0, total = Assets.Sum(a => a.Size);
            foreach (var asset in Assets)
            {
                if (!await ReadyAsync(asset, token).ConfigureAwait(false))
                {
                    string temp = FilePath(Guid.NewGuid().ToString("N") + ".tmp");
                    try
                    {
                        await FetchAsync(asset, temp, n => progress.Report((int)((done + n) * 100L / total)), token)
                            .ConfigureAwait(false);
                        if (!await MatchesAsync(temp, asset.Digest, token).ConfigureAwait(false))
                            throw new InvalidDataException(Path.GetFileName(asset.Source) + " SHA-256 doğrulamasından geçemedi.");
                        if (asset.Source.EndsWith(".zip", StringComparison.Ordinal))
                        {
                            using var zip = ZipFile.OpenRead(temp);
                            foreach (var file in asset.Files)
                            {
                                string target = FilePath(Guid.NewGuid().ToString("N") + ".tmp");
                                try
                                {
                                    var entry = zip.Entries.Single(e => e.Name == file.Name);
                                    await using (var source = entry.Open())
                                    await using (var output = File.Create(target))
                                        await source.CopyToAsync(output, token).ConfigureAwait(false);
                                    if (!await MatchesAsync(target, file.Digest, token).ConfigureAwait(false))
                                        throw new InvalidDataException("Video aracı doğrulanamadı.");
                                    Commit(target, file.Name);
                                }
                                finally { File.Delete(target); }
                            }
                        }
                        else Commit(temp, asset.Files.Single().Name);
                    }
                    finally { File.Delete(temp); }
                }
                done += asset.Size;
                progress.Report((int)(done * 100L / total));
            }
        }
        finally { InstallLock.Release(); }
    }

    private void Commit(string temp, string name)
    {
        DownloadOrigin.MarkInternet(temp);
        File.Move(temp, FilePath(name), true);
    }

    private static async Task FetchAsync(Asset asset, string temp, Action<int> report, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(20));
        token = timeout.Token;
        using var response = await Client.GetAsync("https://github.com/" + asset.Source,
            HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        await using var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        byte[] buffer = new byte[81920];
        int sum = 0;
        while (await input.ReadAsync(buffer, token).ConfigureAwait(false) is int n && n > 0)
        {
            sum += n;
            if (sum > asset.Size) throw new InvalidDataException("Video aracı boyutu doğrulanamadı.");
            await file.WriteAsync(buffer.AsMemory(0, n), token).ConfigureAwait(false);
            report(sum);
        }
        if (sum != asset.Size) throw new EndOfStreamException("Video aracı eksik indirildi.");
    }
}
