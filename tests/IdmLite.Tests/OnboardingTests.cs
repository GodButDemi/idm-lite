using IdmLite.Browser;
using IdmLite.Core;
using Xunit;

namespace IdmLite.Tests;

public sealed class OnboardingTests
{
    private const string Version = "0.10.0";
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    [Fact]
    public void FirstRunAndFirstPingAreIndependentAndPersistPerVersion()
    {
        var directory = Directory.CreateTempSubdirectory("idmLite-onboarding-");
        try
        {
            var store = new ConfigStore(directory.FullName, directory.FullName);
            var first = new OnboardingState(Version);
            Assert.True(first.ShouldOpen(downloading: false));
            first.MarkShown();
            Save(first);
            var second = Load(Version);
            Assert.False(second.ShouldOpen(false));
            second.Ping(Now);
            Assert.True(second.ShouldOpen(false));
            second.MarkShown();
            Save(second);
            var third = Load(Version);
            third.Ping(Now);
            Assert.False(third.ShouldOpen(false));
            var upgraded = Load("0.11.0");
            Assert.True(upgraded.ShouldOpen(false));
            upgraded.MarkShown();
            upgraded.Ping(Now);
            Assert.True(upgraded.ShouldOpen(false));

            OnboardingState Load(string version)
            {
                var settings = store.Load();
                return new(version, settings.OnboardingShownVersion, settings.OnboardingPingVersion,
                    settings.HideOnboarding);
            }

            void Save(OnboardingState state) => store.Save(new AppSettings
            {
                OnboardingShownVersion = state.ShownVersion,
                OnboardingPingVersion = state.PingVersion,
                HideOnboarding = state.Hidden
            });
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void DontShowAgainSuppressesFutureVersionsAndPingsButAllowsManualSetup()
    {
        var state = new OnboardingState(Version, "0.9.0", hidden: true);
        Assert.False(state.ShouldOpen(false));
        state.Ping(Now);
        Assert.False(state.ShouldOpen(false));
        state.Request();
        Assert.False(state.ShouldOpen(downloading: true));
        Assert.True(state.ShouldOpen(downloading: false));
        state.MarkShown();
        Assert.False(state.ShouldOpen(false));
        Assert.True(state.Hidden);
    }

    [Fact]
    public void SimultaneousTriggersAreDeferredAndCoalescedDuringTransfers()
    {
        var state = new OnboardingState(Version);
        Assert.False(state.ShouldOpen(downloading: true));
        state.Ping(Now);
        Assert.False(state.ShouldOpen(downloading: true));
        Assert.True(state.ShouldOpen(downloading: false));
        state.MarkShown();
        state.Ping(Now.AddSeconds(5));
        Assert.False(state.ShouldOpen(false));
    }

    [Fact]
    public void ChecklistReflectsRegistrationLivePingTimeoutReconnectAndRemoval()
    {
        var state = new OnboardingState(Version);
        Assert.Equal(new BrowserStatus(false, false, false), state.Status(false, Now));
        Assert.Equal(new BrowserStatus(true, false, false), state.Status(true, Now));
        state.Ping(Now);
        Assert.Equal(new BrowserStatus(true, true, true), state.Status(true, Now.AddSeconds(10)));
        Assert.Equal(new BrowserStatus(true, true, false), state.Status(true, Now.AddSeconds(15)));
        state.Ping(Now.AddSeconds(16));
        Assert.True(state.Status(true, Now.AddSeconds(17)).Connected);
        state.Unregistered();
        Assert.Equal(new BrowserStatus(false, false, false), state.Status(false, Now.AddSeconds(18)));
    }
}
