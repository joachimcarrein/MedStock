using System.Net.Http.Json;
using MedStock.Web.Data;

namespace MedStock.Web.Services;

/// <summary>Whether the anonymous install count is on: the <c>telemetry</c> app option (default true), add-on mode only.</summary>
public sealed class TelemetryOptions(bool enabled)
{
    public bool Enabled { get; } = enabled;
}

/// <summary>
/// Anonymous install count: at startup and every 24 hours, a random install ID, the app slug and the version.
/// Nothing else. Every failure is swallowed and logged at debug level only.
/// </summary>
public sealed class TelemetryWorker(IHttpClientFactory http, AppPaths paths, TelemetryOptions options, ILogger<TelemetryWorker> log)
    : BackgroundService
{
    public const string HttpClientName = "telemetry";
    public const string AppSlug = "medstock";
    public static readonly Uri Endpoint = new("https://ha-app-installs.joachim-carrein.workers.dev/ping");
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public string IdPath => Path.Combine(paths.DataDir, "install-id");

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!options.Enabled) return;
        await Task.Yield(); // never hold up startup
        await PingAsync(ct);
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(ct)) await PingAsync(ct);
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>Sends one ping. Never throws.</summary>
    internal async Task PingAsync(CancellationToken ct)
    {
        if (!options.Enabled) return;
        try
        {
            var id = GetOrCreateId();
            using var client = http.CreateClient(HttpClientName);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(Timeout);
            using var resp = await client.PostAsJsonAsync(Endpoint,
                new { id, app = AppSlug, version = DbInitializer.AppVersion }, cts.Token);
            log.LogDebug("Install ping: {Status}", (int)resp.StatusCode);
        }
        catch (Exception ex)
        {
            log.LogDebug("Install ping failed: {Error}", ex.GetType().Name);
        }
    }

    private string GetOrCreateId()
    {
        if (File.Exists(IdPath) && Guid.TryParse(File.ReadAllText(IdPath).Trim(), out var existing))
            return existing.ToString("D");
        var id = Guid.NewGuid().ToString("D");
        File.WriteAllText(IdPath, id);
        return id;
    }
}
