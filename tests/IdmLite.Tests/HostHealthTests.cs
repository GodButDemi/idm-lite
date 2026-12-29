using System.Buffers.Binary;
using IdmLite.App;
using IdmLite.Browser;
using Xunit;

namespace IdmLite.Tests;

public sealed class HostHealthTests
{
    [Fact]
    public void PolicyErrorsAreDistinctFromOtherStartupFailures()
    {
        Assert.Equal(HostHealth.PolicyBlocked, HostHealthProbe.LaunchFailure(4551));
        Assert.Equal(HostHealth.PolicyBlocked, HostHealthProbe.LaunchFailure(1260));
        Assert.Equal(HostHealth.PolicyBlocked, HostHealthProbe.LaunchFailure(577));
        Assert.Equal(HostHealth.Error, HostHealthProbe.LaunchFailure(2));
        Assert.Equal(HostHealth.Error, HostHealthProbe.LaunchFailure(5));
    }

    [Fact]
    public async Task EarlyEofAndMalformedResponseAreDifferent()
    {
        using var empty = new MemoryStream();
        Assert.Equal(HostHealth.EarlyExit, await HostHealthProbe.ExchangeAsync(Stream.Null, empty, default));
        using var invalid = new MemoryStream([1, 0, 0, 0, 123]);
        Assert.Equal(HostHealth.Error, await HostHealthProbe.ExchangeAsync(Stream.Null, invalid, default));
    }

    [Fact]
    public async Task ProbeUsesNativeFramingWithoutSendingAHeartbeatOrOpeningTheApp()
    {
        using var request = new MemoryStream();
        using var reply = new MemoryStream();
        Assert.Equal(HostHealth.EarlyExit, await HostHealthProbe.ExchangeAsync(request, Stream.Null, default));
        var frame = request.ToArray();
        Assert.Equal(frame.Length - 4, BinaryPrimitives.ReadInt32LittleEndian(frame));
        Assert.False(BrowserProtocol.TryParse(frame.AsMemory(4), out _, out var id));
        Assert.Equal("local-check", id);
        request.Position = 0;
        var bridge = new NativeBridge(Path.GetTempPath(), launchApp: _ => throw new Exception("Unexpected launch"));
        await bridge.RunAsync(request, reply);
        reply.Position = 0;
        Assert.Equal(HostHealth.Ready, await HostHealthProbe.ExchangeAsync(Stream.Null, reply, default));
    }
}
