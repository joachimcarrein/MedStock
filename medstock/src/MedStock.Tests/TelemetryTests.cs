using System.Net;
using System.Text.Json.Nodes;
using MedStock.Web.Data;
using MedStock.Web.Services;
using Microsoft.Extensions.Logging;

namespace MedStock.Tests;

public sealed class TelemetryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "medstock-tests", Guid.NewGuid().ToString("N"));
    private readonly LogSink _logs = new();

    public TelemetryTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private TelemetryWorker Worker(bool enabled, Func<HttpRequestMessage, Task<HttpResponseMessage>> send) =>
        new(new Factory(new Handler(send)), new AppPaths(_dir), new TelemetryOptions(enabled),
            new LoggerFactory([_logs]).CreateLogger<TelemetryWorker>());

    [Fact]
    public async Task Telemetry_off_sends_nothing_and_creates_no_id_file()
    {
        var calls = 0;
        var worker = Worker(enabled: false, _ => { calls++; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)); });

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!;
        await worker.PingAsync(CancellationToken.None);

        Assert.Equal(0, calls);
        Assert.False(File.Exists(worker.IdPath));
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task Failed_ping_never_throws_and_logs_at_debug_only()
    {
        var worker = Worker(enabled: true, _ => throw new HttpRequestException("no network"));

        await worker.PingAsync(CancellationToken.None); // must not throw

        Assert.All(_logs.Lines, l => Assert.True(l.Level <= LogLevel.Debug, $"{l.Level}: {l.Message}"));
        Assert.Contains(_logs.Lines, l => l.Message.Contains("HttpRequestException"));
    }

    [Fact]
    public async Task Ping_sends_only_id_app_and_version_and_reuses_the_id()
    {
        var bodies = new List<JsonObject>();
        var worker = Worker(enabled: true, async r =>
        {
            Assert.Equal(HttpMethod.Post, r.Method);
            Assert.Equal(TelemetryWorker.Endpoint, r.RequestUri);
            bodies.Add(JsonNode.Parse(await r.Content!.ReadAsStringAsync())!.AsObject());
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await worker.PingAsync(CancellationToken.None);
        await worker.PingAsync(CancellationToken.None);

        Assert.Equal(2, bodies.Count);
        Assert.Equal(new[] { "app", "id", "version" },bodies[0].Select(p => p.Key).Order());
        Assert.Equal("medstock", (string?)bodies[0]["app"]);
        Assert.Equal(DbInitializer.AppVersion, (string?)bodies[0]["version"]);
        Assert.True(Guid.TryParse((string?)bodies[0]["id"], out _));
        Assert.Equal((string?)bodies[0]["id"], (string?)bodies[1]["id"]);
        Assert.Equal((string?)bodies[0]["id"], File.ReadAllText(worker.IdPath));
    }

    [Fact]
    public void Version_is_the_plain_release_version_from_config_yaml()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "config.yaml"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var configured = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(dir.FullName, "config.yaml")),
            "^version: *\"?([^\"\\r\\n]+)\"?", System.Text.RegularExpressions.RegexOptions.Multiline).Groups[1].Value;

        Assert.Equal(configured, DbInitializer.AppVersion); // no "+<git hash>" build metadata
        Assert.Matches("^[A-Za-z0-9.+-]{1,32}$", DbInitializer.AppVersion); // what the counting service accepts
    }

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request);
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
