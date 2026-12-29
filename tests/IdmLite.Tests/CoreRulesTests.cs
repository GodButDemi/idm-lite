using IdmLite.Core;
using Xunit;

namespace IdmLite.Tests;

public sealed class CoreRulesTests
{
    private const int MiB = 1024 * 1024;

    [Theory]
    [InlineData(0, true, 8, 1)]
    [InlineData(MiB, true, 8, 1)]
    [InlineData(2 * MiB - 1, true, 8, 1)]
    [InlineData(2 * MiB, true, 8, 2)]
    [InlineData(7 * MiB + 53, true, 8, 7)]
    [InlineData(100 * MiB, false, 8, 1)]
    [InlineData(100 * MiB + 7, true, 0, 1)]
    [InlineData(100 * MiB + 7, true, 8, 8)]
    [InlineData(100 * MiB + 7, true, 64, 32)]
    [InlineData(25L * 1024 * MiB + 1, true, 12, 12)]
    public void SegmentBoundariesCoverEachByteExactlyOnce(long size, bool ranges, int connections, int count)
    {
        var parts = FileLayout.Plan(size, ranges, connections);
        Assert.Equal(count, parts.Length);
        long next = 0;
        foreach (var part in parts)
        {
            Assert.Equal(next, part.Start);
            Assert.NotNull(part.Length);
            if (count > 1) Assert.True(part.Length >= MiB);
            next = part.End!.Value + 1;
        }
        Assert.Equal(size, next);
    }

    [Fact]
    public void UnknownLengthGetsOneOpenEndedStream()
    {
        var part = Assert.Single(FileLayout.Plan(null, ranges: true, connections: 8));
        Assert.Equal(0, part.Start);
        Assert.Null(part.End);
    }

    [Theory]
    [InlineData("CON.txt")]
    [InlineData("lpt9.docx")]
    [InlineData("com1.zip")]
    [InlineData("NUL")]
    [InlineData("..\\folder/file?.txt")]
    [InlineData("name:stream")]
    [InlineData("report\u202Eexe.txt")]
    [InlineData("...")]
    public void RemoteNamesCannotSelectDevicesOrEscapeTheirDirectory(string unsafeName)
    {
        var name = FileLayout.Sanitize(unsafeName);
        Assert.NotEmpty(name);
        Assert.NotEqual(unsafeName, name);
        Assert.Equal(name, name.TrimEnd(' ', '.'));
        Assert.Equal(-1, name.IndexOfAny("<>:\"/\\|?*\u202E".ToCharArray()));
        Assert.Equal(name, Path.GetFileName(name));
    }

    [Fact]
    public void PortableSettingsTakePrecedenceAndKeepUserSettingsIntact()
    {
        var root = Directory.CreateTempSubdirectory("idmLite-config-");
        try
        {
            string app = Directory.CreateDirectory(Path.Combine(root.FullName, "app")).FullName;
            string user = Path.Combine(root.FullName, "profile");
            var standard = new ConfigStore(app, user);
            Assert.Equal(user, standard.StateDirectory);
            Assert.Equal(8, standard.Load().Connections);
            standard.Save(new AppSettings { Connections = 12, MonitorClipboard = true });
            File.WriteAllText(Path.Combine(app, "config.json"), """{"Connections":50,"Language":"en"}""");

            var portable = new ConfigStore(app, user);
            Assert.Equal(app, portable.StateDirectory);
            Assert.Equal(32, portable.Load().Connections);
            Assert.Equal("en", portable.Load().Language);
            Assert.False(portable.Load().HideSmartAppControlBanner);
            portable.Save(portable.Load() with { Connections = 0, HideSmartAppControlBanner = true });
            Assert.Equal(1, portable.Load().Connections);
            var reopened = new ConfigStore(app, user).Load();
            Assert.True(reopened.HideSmartAppControlBanner);
            Assert.False(reopened.HideOnboarding);
            Assert.False(standard.Load().HideSmartAppControlBanner);
            Assert.Equal(12, standard.Load().Connections);
            Assert.True(standard.Load().MonitorClipboard);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
