using System.Net;
using System.Text;
using System.Text.Json;
using IdmLite.Core;
using Xunit;

namespace IdmLite.Tests;

public sealed class FeedbackTests
{
    private static readonly FeedbackMessage Example = new("Hata", "İndirme ekranı örneği");

    [Fact]
    public async Task SuccessfulSubmissionUsesThePreviewAndWaitsForTheSender()
    {
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fake = new FakeSender(_ => gate.Task);
        var clock = new TestClock();
        var service = new FeedbackService(fake, clock);

        var pending = service.SendAsync(Example);
        Assert.False(pending.IsCompleted);
        Assert.Same(Example, fake.Last);
        clock.Advance(TimeSpan.FromSeconds(31));
        Assert.Equal(FeedbackResult.Blocked, await service.SendAsync(Example));
        Assert.Equal(1, fake.Calls);
        gate.SetResult(true);
        Assert.Equal(FeedbackResult.Sent, await pending);
    }

    [Fact]
    public async Task NetworkErrorPreservesTheSubmittedMessageForClipboardAndMailto()
    {
        var message = new FeedbackMessage("Öneri", "A&B? #ö + dosya", "user@example.org",
            "0.9.0", "Windows 11", "17:28:01 Started");
        var service = new FeedbackService(new FakeSender(_ => throw new HttpRequestException()));
        Assert.Equal(FeedbackResult.Failed, await service.SendAsync(message));

        string? clipboard = null;
        message.CopyTo(text => clipboard = text);
        Assert.Equal(message.Summary, clipboard);
        Assert.Contains(message.Description, clipboard);
        Assert.Contains("user@example.org", clipboard);
        Assert.Contains("0.9.0", clipboard);
        Assert.Contains("Windows 11", clipboard);
        Assert.Contains("17:28:01 Started", clipboard);
        Assert.StartsWith($"mailto:{FeedbackConfig.Recipient}?subject=", message.Mailto);
        Assert.Equal(clipboard, Uri.UnescapeDataString(message.Mailto.Split("&body=")[1]));

        message.CopyTo(text => clipboard = text, english: true);
        Assert.Equal(message.FormatSummary(true), clipboard);
        Assert.Equal(clipboard, Uri.UnescapeDataString(message.GetMailto(true).Split("&body=")[1]));
    }

    // Keep theory data primitive so discovery can enumerate every case before the
    // product assembly loads. Execution still requires and checks the real enum.
    [Theory]
    [InlineData(true, nameof(FeedbackResult.Sent))]
    [InlineData(false, nameof(FeedbackResult.Failed))]
    public async Task ThirtySecondCooldownAppliesEvenAfterFailedAttempt(bool accepted, string expectedName)
    {
        var expected = Enum.Parse<FeedbackResult>(expectedName);
        var clock = new TestClock();
        var fake = new FakeSender(_ => Task.FromResult(accepted));
        var service = new FeedbackService(fake, clock);
        Assert.Equal(expected, await service.SendAsync(Example));
        clock.Advance(TimeSpan.FromMilliseconds(29999));
        Assert.Equal(TimeSpan.FromMilliseconds(1), service.RetryAfter);
        Assert.Equal(FeedbackResult.Blocked, await service.SendAsync(Example with { Description = "Yeni" }));
        Assert.Equal(1, fake.Calls);

        clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(TimeSpan.Zero, service.RetryAfter);
        Assert.Equal(expected, await service.SendAsync(Example));
        Assert.Equal(2, fake.Calls);
    }

    [Fact]
    public async Task TimeoutKeepsTheMessageAndReleasesTheSenderAfterCooldown()
    {
        var clock = new TestClock();
        var fake = new FakeSender(_ => Task.FromCanceled<bool>(new CancellationToken(true)));
        var service = new FeedbackService(fake, clock);
        Assert.Equal(FeedbackResult.Failed, await service.SendAsync(Example));
        Assert.Equal(Example.Summary, fake.Last!.Summary);
        Assert.Equal(FeedbackResult.Blocked, await service.SendAsync(Example));
        clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(FeedbackResult.Failed, await service.SendAsync(Example));
        Assert.Equal(2, fake.Calls);
    }

    [Fact]
    public async Task InvalidInputDoesNotSendOrStartCooldown()
    {
        var fake = new FakeSender(_ => Task.FromResult(true));
        var service = new FeedbackService(fake);
        Assert.Equal(FeedbackResult.Invalid, await service.SendAsync(Example with { Email = "wrong" }));
        Assert.Equal(FeedbackResult.Invalid, await service.SendAsync(Example with { Email = "user@example.org\r\nBcc: extra@example.org" }));
        Assert.Equal(FeedbackResult.Invalid, await service.SendAsync(Example with { Description = new string('x', 4001) }));
        Assert.Equal(FeedbackResult.Invalid, await service.SendAsync(Example with { Description = "  " }));
        Assert.Equal(0, fake.Calls);
        Assert.Equal(FeedbackResult.Sent, await service.SendAsync(Example));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task JsonPostIncludesOnlyConsentedOptionalFields(bool include)
    {
        var message = include ? Example with
        {
            Version = "0.9.0", Windows = "Windows 11", Email = "user@example.org", Log = "10:00:01 Started"
        } : Example;
        using var client = new HttpClient(new TestHandler(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https", request.RequestUri!.Scheme);
            Assert.Equal("formsubmit.co", request.RequestUri.Host);
            Assert.StartsWith("/ajax/", request.RequestUri.AbsolutePath);
            Assert.Equal("application/json", request.Headers.Accept.Single().MediaType);
            Assert.Equal("application/json", request.Content!.Headers.ContentType!.MediaType);
            var json = await request.Content.ReadAsStringAsync();
            var data = JsonSerializer.Deserialize<Dictionary<string, string>>(json)!;
            Assert.Equal(message.Description, data["message"]);
            Assert.Equal(message.Category, data["category"]);
            Assert.Equal(include ? 7 : 3, data.Count);
            foreach (string key in new[] { "version", "windows", "email", "log" })
                Assert.Equal(include, data.ContainsKey(key));
            foreach (var value in data.Values)
                Assert.Contains(value, message.Summary);

            return new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new StringContent("{\"success\":\"true\"}") };
        }));

        var service = new FeedbackService(new FormSubmitSender(client));
        Assert.Equal(FeedbackResult.Sent, await service.SendAsync(message));
    }

    [Theory]
    [InlineData(200, "{\"success\":true}", nameof(FeedbackResult.Sent))]
    [InlineData(500, "{\"success\":true}", nameof(FeedbackResult.Failed))]
    [InlineData(200, "{\"success\":\"false\"}", nameof(FeedbackResult.Failed))]
    [InlineData(200, "{}", nameof(FeedbackResult.Failed))]
    [InlineData(200, "<html>error</html>", nameof(FeedbackResult.Failed))]
    public async Task OnlyAnExplicitAcceptanceIsSuccessful(int status, string body, string expectedName)
    {
        var expected = Enum.Parse<FeedbackResult>(expectedName);
        using var client = new HttpClient(new TestHandler(_ => Task.FromResult(
            new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) })));
        var service = new FeedbackService(new FormSubmitSender(client));
        Assert.Equal(expected, await service.SendAsync(Example));
    }

    [Fact]
    public void KeepsSevenDailyLogsAndOnlyOffersRecentKnownEvents()
    {
        var root = Directory.CreateTempSubdirectory("idmLite-feedback-");
        try
        {
            var clock = new TestClock();
            var log = new FeedbackLog(root.FullName, clock);
            Assert.Empty(log.ReadToday());
            File.WriteAllText(Path.Combine(root.FullName, "other.log"), "leave this alone");
            for (int i = 0; i < 9; i++)
            {
                log.Write(FeedbackEvent.Started);
                clock.Advance(TimeSpan.FromDays(1));
            }
            log.Write(FeedbackEvent.DownloadFailed);
            var names = Directory.GetFiles(root.FullName, "idmLite-*.log").Select(Path.GetFileName).Order().ToArray();
            Assert.Equal(7, names.Length);
            Assert.Equal("idmLite-2026-01-04.log", names[0]);
            Assert.Equal("idmLite-2026-01-10.log", names[^1]);
            Assert.True(File.Exists(Path.Combine(root.FullName, "other.log")));
            Assert.Equal("08:15:00 DownloadFailed", log.ReadToday());

            var path = Path.Combine(root.FullName, names[^1]!);
            File.AppendAllText(path, new string('x', 10000) + "\r\n08:15:01 sensitive-data\r\n");
            log.Write(FeedbackEvent.FeedbackFailed);
            string preview = log.ReadToday();
            Assert.InRange(Encoding.UTF8.GetByteCount(preview), 1, 8192);
            Assert.Equal("08:15:00 FeedbackFailed", preview);
        }
        finally { root.Delete(recursive: true); }
    }

    private sealed class FakeSender(Func<FeedbackMessage, Task<bool>> send) : IFeedbackSender
    {
        public int Calls { get; private set; }
        public FeedbackMessage? Last { get; private set; }

        public Task<bool> SendAsync(FeedbackMessage message, CancellationToken cancellationToken = default)
        {
            Calls++;
            Last = message;
            return send(message);
        }
    }

    private sealed class TestHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            => respond(request);
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 1, 1, 8, 15, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _now.Ticks;
        public void Advance(TimeSpan span) => _now += span;
    }
}
