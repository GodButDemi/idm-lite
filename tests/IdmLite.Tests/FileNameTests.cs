using System.Net.Http.Headers;
using IdmLite.Core;
using Xunit;

namespace IdmLite.Tests;

public sealed class FileNameTests
{
    [Theory]
    [InlineData("filename=legacy.zip; filename*=UTF-8''T%C3%BCrk%C3%A7e%20dosya.7z", "Türkçe dosya.7z")]
    [InlineData("filename=\"setup 1.2.exe\"", "setup 1.2.exe")]
    [InlineData("filename=archive.rar; filename*=UTF-8''index.php", "archive.rar")]
    [InlineData("filename*=UTF-8''..%2Fsubdir%5CCON.zip", "_CON.zip")]
    public void DispositionOverridesTypeAndUrl(string parameters, string expected)
    {
        var disposition = ContentDispositionHeaderValue.Parse("attachment; " + parameters);
        Assert.Equal(expected, FileLayout.Name(new Uri("https://example.invalid/page.asp"), disposition,
            "application/pdf"));
    }

    [Theory]
    [InlineData("filename=\"\"")]
    [InlineData("filename=\"..\"")]
    [InlineData("filename=\"download.AsPx. \"")]
    [InlineData("filename*=UTF-8''%2e%2e%2fdownload%2ePHP")]
    public void InvalidDispositionFallsBackToMediaType(string parameters)
    {
        var disposition = ContentDispositionHeaderValue.Parse("attachment; " + parameters);
        Assert.Null(FileLayout.DispositionName(disposition));
        Assert.Equal("download.zip", FileLayout.Name(new Uri("https://example.invalid/get.php?id=1"),
            disposition, "application/zip"));
    }

    [Theory]
    [InlineData("indir.php?id=42", "application/x-msdownload", "download.exe")]
    [InlineData("download.asp", "application/x-7z-compressed", "download.7z")]
    [InlineData("download.aspx", "application/octet-stream", "download.bin")]
    [InlineData("download.ASHX", null, "download.bin")]
    [InlineData("index%2EPHP%20", null, "download.bin")]
    [InlineData("get.jsp;jsessionid=123", null, "download.bin")]
    [InlineData("downloads/", "audio/mpeg", "download.mp3")]
    [InlineData("kitap.dat", "APPLICATION/PDF; charset=UTF-8", "kitap.pdf")]
    [InlineData("dosya", "video/mp4", "dosya.mp4")]
    [InlineData("ar%C5%9Fiv%20dosyas%C4%B1.zip?id=1#chapter", "application/octet-stream", "arşiv dosyası.zip")]
    [InlineData("path%2F..%5Clpt1.zip", null, "_lpt1.zip")]
    [InlineData("backup.tar.gz", "application/gzip", "backup.tar.gz")]
    public void MediaTypePrecedesUrlWithoutExposingScriptOrDirectoryNames(string path, string? type, string expected)
    {
        var uri = new Uri("https://example.invalid/" + path);
        Assert.Equal(expected, FileLayout.Name(uri, contentType: type));
    }
}
