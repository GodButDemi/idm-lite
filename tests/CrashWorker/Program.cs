using IdmLite.Core;

// Intentionally exit without disposing the manager. The parent process recovers
// the SQLite database and partial files just like a new instance of the app.
var manager = new DownloadManager(args[0], new AppSettings { DownloadDirectory = args[1] });
manager.Add(new DownloadRequest(args[2]));
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
while (true)
{
    var item = manager.GetAll().Single();
    if (item.Status is DownloadStatus.Failed or DownloadStatus.Paused or DownloadStatus.Completed)
        throw new InvalidOperationException(item.ToString());

    if (item.TotalBytes is > 0 && item.DownloadedBytes * 100 >= item.TotalBytes.Value * 40)
    {
        Console.WriteLine(item.DownloadedBytes);
        Environment.Exit(42);
    }
    await Task.Delay(10, timeout.Token);
}
