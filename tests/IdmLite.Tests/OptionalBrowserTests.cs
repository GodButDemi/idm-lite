using IdmLite.App;
using Xunit;

namespace IdmLite.Tests;

public sealed class OptionalBrowserTests
{
    [Fact]
    public void PermittedModuleEnablesBrowserSupport() =>
        Assert.Equal(BrowserAvailability.Available, OptionalBrowser.Detect(() => { }));

    [Fact]
    public void MissingModuleKeepsBrowserDisabled() =>
        Assert.Equal(BrowserAvailability.Missing, OptionalBrowser.Detect(() => throw new FileNotFoundException()));

    [Fact]
    public void PolicyBlockIsRecognizedWithoutRetrying()
    {
        int loads = 0;
        var state = OptionalBrowser.Detect(() =>
        {
            loads++;
            throw new FileLoadException("Blocked by application control") { HResult = unchecked((int)0x800711C7) };
        });
        Assert.Equal(BrowserAvailability.PolicyBlocked, state);
        Assert.Equal(1, loads);
    }

    [Fact]
    public void BrokenModuleIsNotReportedAsAWindowsBlock() =>
        Assert.Equal(BrowserAvailability.Unavailable, OptionalBrowser.Detect(() => throw new BadImageFormatException()));

    [Fact]
    public void UnrelatedProgrammingErrorsAreNotSuppressed() =>
        Assert.Throws<InvalidOperationException>(() => OptionalBrowser.Detect(() => throw new InvalidOperationException()));
}
