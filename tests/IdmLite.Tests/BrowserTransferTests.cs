using IdmLite.App;
using IdmLite.Browser;
using IdmLite.Core;
using Xunit;

namespace IdmLite.Tests;

public sealed class BrowserTransferTests
{
    [Fact]
    public async Task LiveListAndActionsUseRealJobsAndPreserveHistory()
    {
        var root = Directory.CreateTempSubdirectory("idmLite-browser-");
        try
        {
            await using var server = new LocalServer(1024) { HoldHead = true };
            await using var manager = new DownloadManager(root.FullName, new AppSettings { DownloadDirectory = root.FullName });
            var service = new BrowserTransfers(manager);
            var id = manager.Add(new DownloadRequest(server.Url));
            Task<BrowserReply> Action(Guid key, string name) =>
                service.HandleAsync(new BrowserMessage { Type = "action", Id = key, Action = name });
            Task<BrowserReply> List() => service.HandleAsync(new BrowserMessage { Type = "list" });
            Assert.False((await Action(Guid.NewGuid(), "pause")).Ok);
            Assert.False((await Action(id, "delete")).Ok);
            Assert.True((await Action(id, "pause")).Ok);
            var job = Assert.Single((await List()).Downloads!);
            Assert.Equal("paused", job.State);
            Assert.Equal("file.bin", job.Filename);
            Assert.Equal(id, job.Id);
            Assert.True((await Action(id, "resume")).Ok);
            Assert.True((await Action(id, "cancel")).Ok);
            Assert.Equal("cancelled", Assert.Single((await List()).Downloads!).State);
            Assert.True((await Action(id, "remove")).Ok);
            Assert.Empty((await List()).Downloads!);
            Assert.True(Assert.Single(manager.GetAll()).IsInHistory);
            Assert.False((await Action(id, "resume")).Ok);
            server.Release();
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public async Task ListsOnlyFiftyNewestEntries()
    {
        var root = Directory.CreateTempSubdirectory("idmLite-list-");
        try
        {
            await using var server = new LocalServer(1024) { HoldHead = true };
            await using var manager = new DownloadManager(root.FullName, new AppSettings { DownloadDirectory = root.FullName });
            var ids = Enumerable.Range(0, 54).Select(i => manager.Add(new DownloadRequest(server.Url + "?i=" + i))).ToList();
            var reply = await new BrowserTransfers(manager).HandleAsync(new BrowserMessage { Type = "list" });
            Assert.Equal(ids.AsEnumerable().Reverse().Take(50), reply.Downloads!.Select(row => row.Id));
            server.Release();
        }
        finally { root.Delete(true); }
    }
}