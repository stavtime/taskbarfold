using System.Net;
using System.Text.Json;
using FluentAssertions;
using TaskbarFold.Core.Services;
using Xunit;

namespace TaskbarFold.Tests;

public sealed class UsageStatsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("yes")]
    [InlineData("yes:abc")]
    [InlineData("yes:1234567890ABCDEF1234567890ABCDEF")]
    [InlineData("yes:1234567890abcdef1234567890abcdex")]
    public void NoValidConsent_NoTimerOrCollectionBeforeOptIn(string? choice)
    {
        var profile = new Profile { Saved = choice };
        using var stats = profile.Open();
        stats.Start();
        stats.Track(UsageEvent.Pin);
        stats.Consent.Should().BeNull();
        profile.Clock.Timers.Should().BeEmpty();
        profile.Saved.Should().Be(choice);

        stats.SetConsent(true);
        profile.Clock.Tick();
        profile.Http.Bodies.Should().ContainSingle();
        profile.Http.Packet(0).GetProperty("events").EnumerateObject().Should().BeEmpty();
    }

    [Fact]
    public void DecliningPersistsAndNeverActivates()
    {
        var profile = new Profile();
        using (var first = profile.Open())
        {
            first.SetConsent(false);
            first.Start();
        }

        using var second = profile.Open();
        second.Start();
        second.Track(UsageEvent.GroupOpen);
        second.Consent.Should().BeFalse();
        profile.Saved.Should().Be("no");
        profile.Clock.Timers.Should().BeEmpty();
        profile.Http.Bodies.Should().BeEmpty();
    }

    [Fact]
    public void ProfileSurvivesAnUpdate_SessionAndSequenceRestart()
    {
        var profile = new Profile();
        using (var first = profile.Open())
        {
            first.SetConsent(true);
            profile.Clock.Timers.Should().BeEmpty();
            first.Start();
            profile.Clock.Tick();
        }

        using var second = profile.Open(installed: true);
        second.Consent.Should().BeTrue();
        second.Start();
        profile.Clock.Tick();
        var a = profile.Http.Packet(0);
        var b = profile.Http.Packet(1);
        var install = a.GetProperty("install").GetString();
        install.Should().MatchRegex("^[a-f0-9]{32}$");
        profile.Saved.Should().Be("yes:" + install);
        b.GetProperty("install").GetString().Should().Be(install);
        b.GetProperty("session").GetString().Should().MatchRegex("^[a-f0-9]{32}$")
            .And.NotBe(a.GetProperty("session").GetString()).And.NotBe(install);
        a.GetProperty("kind").GetString().Should().Be("portable");
        b.GetProperty("kind").GetString().Should().Be("setup");
        a.GetProperty("seq").GetInt32().Should().Be(1);
        b.GetProperty("seq").GetInt32().Should().Be(1);
    }

    [Fact]
    public void StartIsIdempotent_OnlyOneHeartbeatPerIdleMinute()
    {
        var profile = new Profile();
        using var stats = profile.Open();
        stats.Start();
        stats.SetConsent(true);
        stats.Start();
        stats.SetConsent(true);
        profile.Clock.Timers.Should().ContainSingle();
        profile.Clock.Tick(); // Immediately
        profile.Clock.Tick(); // 15 s
        profile.Clock.Tick(); // 30 s
        profile.Clock.Tick(); // 45 s
        profile.Http.Bodies.Should().ContainSingle();
        profile.Clock.Tick(); // 60 s
        profile.Http.Bodies.Should().HaveCount(2);
        profile.Http.Packet(1).GetProperty("seq").GetInt32().Should().Be(2);
    }

    [Fact]
    public void WireFormat_HasOnlyAllowlistedFieldsAndBoundedCounters()
    {
        var profile = new Profile();
        using var stats = profile.Open();
        stats.SetConsent(true);
        stats.Start();
        profile.Clock.Tick();
        foreach (var e in Enum.GetValues<UsageEvent>()) stats.Track(e);
        stats.Track((UsageEvent)9999);
        for (var i = 0; i < 1500; i++) stats.Track(UsageEvent.Launch);
        stats.Track(UsageEvent.Pin);
        profile.Clock.Tick();

        var packet = profile.Http.Packet(1);
        packet.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(
            "install", "session", "kind", "version", "seq", "events");
        packet.GetProperty("version").GetString().Should().MatchRegex(@"^\d+\.\d+\.\d+$");
        var counts = packet.GetProperty("events").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
        counts.Keys.Should().BeEquivalentTo("group_open", "hotkey", "launch", "quick_launch", "search",
            "reorder", "settings", "group_create", "shortcut_add", "pin", "customize", "theme", "update_check");
        counts["launch"].Should().Be(1000);
        counts["pin"].Should().Be(2);
        counts.Values.Should().OnlyContain(n => n >= 1 && n <= 1000);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(408)]
    [InlineData(429)]
    [InlineData(503)]
    public void LostResponse_RetriesIdenticalPacketBeforeNewEvents(int status)
    {
        var profile = new Profile();
        using var stats = profile.Open();
        stats.Start();
        stats.SetConsent(true);
        stats.Track(UsageEvent.Launch);
        profile.Http.Response = _ => status == 0
            ? Task.FromException<HttpResponseMessage>(new HttpRequestException())
            : Task.FromResult(new HttpResponseMessage((HttpStatusCode)status));
        profile.Clock.Tick();
        stats.Track(UsageEvent.Search);
        profile.Http.Response = null;
        profile.Clock.Tick();
        profile.Clock.Tick();
        profile.Http.Bodies.Should().HaveCount(3);
        profile.Http.Bodies[1].Should().Be(profile.Http.Bodies[0]);
        profile.Http.Packet(1).GetProperty("events").GetRawText().Should().Be("{\"launch\":1}");
        profile.Http.Packet(2).GetProperty("seq").GetInt32().Should().Be(2);
        profile.Http.Packet(2).GetProperty("events").GetRawText().Should().Be("{\"search\":1}");
    }

    [Fact]
    public void Revocation_CancelsInFlightAndDropsAllDataIncludingOldIdentity()
    {
        var profile = new Profile();
        using var stats = profile.Open();
        stats.Start();
        stats.SetConsent(true);
        var previous = profile.Saved;
        profile.Http.Response = async token =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage();
        };
        stats.Track(UsageEvent.Launch);
        profile.Clock.Tick();
        stats.Track(UsageEvent.Settings);
        profile.Clock.Tick();
        profile.Http.Bodies.Should().ContainSingle();
        var inFlight = profile.Http.LastToken;
        stats.SetConsent(false);
        inFlight.IsCancellationRequested.Should().BeTrue();
        profile.Saved.Should().Be("no");
        stats.Track(UsageEvent.Theme);
        profile.Clock.Tick();
        profile.Http.Bodies.Should().ContainSingle();

        profile.Http.Response = null;
        stats.SetConsent(true);
        profile.Clock.Tick();
        profile.Saved.Should().NotBe(previous);
        profile.Http.Packet(1).GetProperty("events").GetRawText().Should().Be("{}");
        profile.Http.Packet(1).GetProperty("seq").GetInt32().Should().Be(1);
        profile.Http.Packet(1).GetProperty("session").GetString().Should()
            .NotBe(profile.Http.Packet(0).GetProperty("session").GetString());
    }

    [Fact]
    public void ReadOrWriteFailure_DoesNotEnableOrKeepCollecting()
    {
        var profile = new Profile { BlockStorage = true };
        using var stats = profile.Open();
        stats.Start();
        stats.SetConsent(true);
        stats.Consent.Should().BeNull();
        profile.Clock.Timers.Should().BeEmpty();

        profile.BlockStorage = false;
        stats.SetConsent(true);
        profile.Clock.Tick();
        profile.BlockStorage = true;
        stats.SetConsent(false);
        stats.Consent.Should().BeNull();
        stats.Track(UsageEvent.GroupOpen);
        profile.Clock.Tick();
        profile.Http.Bodies.Should().ContainSingle();
    }

    private sealed class Profile
    {
        public string? Saved;
        public bool BlockStorage;
        public readonly ManualClock Clock = new();
        public readonly FakeHttp Http = new();

        public UsageStats Open(bool installed = false) => new(Http,
            () => BlockStorage ? throw new UnauthorizedAccessException() : Saved,
            value => Saved = BlockStorage ? throw new IOException() : value,
            Clock, installed);
    }

    private sealed class ManualClock : TimeProvider
    {
        public readonly List<ManualTimer> Timers = new();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            dueTime.Should().Be(TimeSpan.Zero);
            period.Should().Be(TimeSpan.FromSeconds(15));
            var timer = new ManualTimer(() => callback(state));
            Timers.Add(timer);
            return timer;
        }

        public void Tick() => Timers.ForEach(timer => timer.Fire());
    }

    private sealed class ManualTimer(Action fire) : ITimer
    {
        private bool _disposed;

        public void Fire() { if (!_disposed) fire(); }
        public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();
        public void Dispose() => _disposed = true;
        public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
    }

    private sealed class FakeHttp : HttpMessageHandler
    {
        public readonly List<string> Bodies = new();
        public Func<CancellationToken, Task<HttpResponseMessage>>? Response;
        public CancellationToken LastToken;

        public JsonElement Packet(int index) => JsonSerializer.Deserialize<JsonElement>(Bodies[index]);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            request.RequestUri!.AbsoluteUri.Should().Be("https://mindsell.ru/api/taskbarfold/v1/pulse/");
            request.Method.Should().Be(HttpMethod.Post);
            request.Headers.Should().BeEmpty();
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            LastToken = token;
            Bodies.Add(await request.Content.ReadAsStringAsync(token));
            return Response is null ? new HttpResponseMessage(HttpStatusCode.NoContent) : await Response(token);
        }
    }
}
