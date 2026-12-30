using IdmLite.App;
using IdmLite.Core;
using Xunit;

namespace IdmLite.Tests;

public sealed class DownloadActionsTests
{
    private static DownloadSnapshot Video(string path, DownloadStatus status = DownloadStatus.Completed) =>
        new(Guid.NewGuid(), "https://example.org/watch", Path.GetFileName(path), path, Category.Video,
            status, 1024, 1024, 0, 0, null, null, null, 1, "video/mp4", [], DateTimeOffset.UtcNow);

    [Theory]
    [InlineData("Sokrates, video (1).mkv", true)]
    [InlineData("Örnek video.MP4", false)]
    [InlineData("Film.webm", false)]
    public void PlaybackUsesTheDownloadedFileAndItsWindowsAssociation(string name, bool fromHelper)
    {
        var item = Video(Path.Combine(Path.GetTempPath(), name)) with { IsVideo = fromHelper };
        var action = DownloadActions.PlayVideo(item);
        Assert.NotNull(action);
        Assert.Equal(item.TargetPath, action.FileName);
        Assert.True(action.UseShellExecute);
        Assert.Equal("open", action.Verb);
        Assert.Empty(action.Arguments);
    }

    [Fact]
    public void UnfinishedTransfersNeverLaunchFiles()
    {
        foreach (var status in Enum.GetValues<DownloadStatus>().Except([DownloadStatus.Completed]))
            Assert.Null(DownloadActions.PlayVideo(Video(Path.Combine(Path.GetTempPath(), "clip.mkv"), status)));
    }

    [Theory]
    [InlineData("clip.mp4.exe")]
    [InlineData("movie.lnk")]
    [InlineData("video.mp4.cmd")]
    [InlineData("file.zip")]
    [InlineData("movie.url")]
    [InlineData("clip.mkv.part")]
    public void ServerMetadataCannotMakeAnArbitraryFilePlayable(string name)
    {
        var item = Video(Path.Combine(Path.GetTempPath(), name)) with { IsVideo = true, FileName = "movie.mp4" };
        Assert.Null(DownloadActions.PlayVideo(item));
    }

    [Fact]
    public void NoRelativeOrMissingDirectoryIsOpened()
    {
        Assert.Null(DownloadActions.PlayVideo(Video("relative.mp4")));
        Assert.Null(DownloadActions.ShowInFolder(Video("relative.mp4")));
        Assert.Null(DownloadActions.ShowInFolder(Video(Path.Combine(Path.GetTempPath(),
            Guid.NewGuid().ToString("N"), "test.mkv"))));
    }

    [Fact]
    public void ExplorerSelectsOnlyAnExistingCompletedFileAndFallsBackToItsDirectory()
    {
        var dir = Directory.CreateTempSubdirectory("idmLite row ");
        var item = Video(Path.Combine(dir.FullName, "Kayıt, iki (1).mkv"));
        try
        {
            File.WriteAllText(item.TargetPath, "test");
            var action = DownloadActions.ShowInFolder(item);
            Assert.NotNull(action);
            Assert.Equal("explorer.exe", Path.GetFileName(action.FileName));
            Assert.False(action.UseShellExecute);
            Assert.Equal($"/select,\"{item.TargetPath}\"", action.Arguments);
            Assert.Equal(dir.FullName, DownloadActions.ShowInFolder(item with { Status = DownloadStatus.Paused })?.FileName);
            File.Delete(item.TargetPath);
            Assert.Equal(dir.FullName, DownloadActions.ShowInFolder(item)?.FileName);
        }
        finally
        {
            File.Delete(item.TargetPath);
            dir.Delete();
        }
    }
}
