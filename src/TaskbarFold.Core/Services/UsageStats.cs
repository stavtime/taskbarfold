using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TaskbarFold.Core.Services;

public enum UsageEvent
{
    GroupOpen, Hotkey, Launch, QuickLaunch, Search, Reorder, Settings,
    GroupCreate, ShortcutAdd, Pin, Customize, Theme, UpdateCheck,
}

/// <summary>
/// Optional, per-profile activity counters. No event arguments, window titles, group
/// names, file paths or search text can enter this API. Counts live only in memory.
/// </summary>
public sealed class UsageStats : IDisposable
{
    private const string Endpoint = "https://mindsell.ru/api/taskbarfold/v1/pulse/";
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);
    private static readonly Lazy<UsageStats> Shared = new(() => new UsageStats(
        new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            ActivityHeadersPropagator = null,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        },
        ReadChoice, WriteChoice, TimeProvider.System,
        File.Exists(Path.Combine(AppContext.BaseDirectory, "TaskbarFold.installed"))));

    public static UsageStats Current => Shared.Value;

    private readonly object _gate = new();
    private readonly HttpClient _client;
    private readonly Action<string> _writeChoice;
    private readonly TimeProvider _clock;
    private readonly string _kind;
    private readonly string _version =
        (Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0)).ToString(3);
    private bool? _consent;
    private string? _install;
    private Session? _session;
    private bool _started;
    private bool _disposed;

    internal UsageStats(HttpMessageHandler handler, Func<string?> readChoice, Action<string> writeChoice,
        TimeProvider clock, bool installed)
    {
        _client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(8) };
        _writeChoice = writeChoice;
        _clock = clock;
        _kind = installed ? "setup" : "portable";
        try
        {
            var choice = readChoice();
            if (choice == "no")
            {
                _consent = false;
            }
            else if (choice is { Length: 36 } && choice.StartsWith("yes:", StringComparison.Ordinal)
                     && choice.AsSpan(4).IndexOfAnyExcept("0123456789abcdef") < 0)
            {
                _install = choice[4..];
                _consent = true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Missing, unreadable or malformed preferences are never consent.
        }
    }

    /// <summary>Null until a choice has been saved successfully.</summary>
    public bool? Consent
    {
        get { lock (_gate) return _consent; }
    }

    public void SetConsent(bool enabled)
    {
        lock (_gate)
        {
            if (_disposed || _consent == enabled)
            {
                return;
            }

            // Stop even if the disk is full or we no longer have write permission.
            StopSession();
            _consent = null;
            _install = null;
            var install = enabled ? Guid.NewGuid().ToString("N") : null;
            try
            {
                _writeChoice(enabled ? "yes:" + install : "no");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return;
            }

            _consent = enabled;
            _install = install;
            StartIfEnabled();
        }
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _started = true;
            StartIfEnabled();
        }
    }

    private void StartIfEnabled()
    {
        if (!_started || _install is null || _session is not null) return;

        var session = _session = new Session();
        session.Timer = _clock.CreateTimer(state => _ = SendAsync(session), null, TimeSpan.Zero, Interval);
    }

    public void Track(UsageEvent e)
    {
        lock (_gate)
        {
            if (_session is null) return;

            var key = e switch
            {
                UsageEvent.GroupOpen => "group_open",
                UsageEvent.Hotkey => "hotkey",
                UsageEvent.Launch => "launch",
                UsageEvent.QuickLaunch => "quick_launch",
                UsageEvent.Search => "search",
                UsageEvent.Reorder => "reorder",
                UsageEvent.Settings => "settings",
                UsageEvent.GroupCreate => "group_create",
                UsageEvent.ShortcutAdd => "shortcut_add",
                UsageEvent.Pin => "pin",
                UsageEvent.Customize => "customize",
                UsageEvent.Theme => "theme",
                UsageEvent.UpdateCheck => "update_check",
                _ => null,
            };
            if (key is not null)
            {
                var counts = _session.Counts;
                counts[key] = Math.Min(1000, counts.GetValueOrDefault(key) + 1);
            }
        }
    }

    private async Task SendAsync(Session session)
    {
        UsagePulse pulse;
        CancellationToken token;
        lock (_gate)
        {
            if (_session != session || session.Sending) return;
            if (session.Pending is null)
            {
                // Send on start, every minute while idle, or on the next tick after an action.
                if (session.Sequence > 0 && session.Counts.Count == 0 && ++session.IdleTicks < 4) return;

                session.Pending = new UsagePulse(_install!, session.Id, _kind, _version,
                    ++session.Sequence, session.Counts);
                session.Counts = new();
            }

            session.IdleTicks = 0;
            session.Sending = true;
            pulse = session.Pending;
            token = session.Stop.Token;
        }

        var done = false;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(pulse, UsageJsonContext.Default.UsagePulse),
                    Encoding.UTF8, "application/json"),
            };
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
                .ConfigureAwait(false);
            done = (int)response.StatusCode < 500
                   && response.StatusCode is not (HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or ObjectDisposedException)
        {
            // Retry the same (session, seq) and the exact same counters if the response
            // was lost. Later actions belong to the next batch, even during a retry.
        }
        finally
        {
            lock (_gate)
            {
                if (done) session.Pending = null;
                session.Sending = false;
            }
        }
    }

    private void StopSession()
    {
        if (_session is not { } session) return;
        _session = null;
        session.Timer?.Dispose();
        session.Counts.Clear();
        session.Pending = null;
        session.Stop.Cancel();
        session.Stop.Dispose();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            StopSession();
            _client.Dispose();
        }
    }

    private sealed class Session
    {
        public readonly string Id = Guid.NewGuid().ToString("N");
        public readonly CancellationTokenSource Stop = new();
        public ITimer? Timer;
        public Dictionary<string, int> Counts = new();
        public UsagePulse? Pending;
        public int Sequence;
        public int IdleTicks;
        public bool Sending;
    }

    private static string ChoicePath()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(root)) throw new DirectoryNotFoundException();
        return Path.Combine(root, AppPaths.FolderName, "usage-consent");
    }

    private static string? ReadChoice()
    {
        using var stream = File.OpenRead(ChoicePath());
        if (stream.Length is not (2 or 36)) return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static void WriteChoice(string choice)
    {
        var path = ChoicePath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // A truncated file is invalid, so an interrupted write fails closed. No
        // temporary file or backup can retain an old identifier after revocation.
        try
        {
            File.WriteAllText(path, choice);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            File.Delete(path);
            throw;
        }
    }
}

internal sealed record UsagePulse(string Install, string Session, string Kind, string Version, int Seq,
    Dictionary<string, int> Events);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(UsagePulse))]
internal sealed partial class UsageJsonContext : JsonSerializerContext;
