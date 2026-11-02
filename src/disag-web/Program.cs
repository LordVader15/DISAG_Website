using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using DisagWebsite.UdpCollector.Application;
using DisagWebsite.UdpCollector.Domain;
using DisagWebsite.UdpCollector.Infrastructure;
using System.Net;

var builder = WebApplication.CreateBuilder(args);

// Load appsettings.json from src folder (from project directory, go up one level)
var srcDirectory = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), ".."));
var appSettingsPath = Path.Combine(srcDirectory, "appsettings.json");
builder.Configuration.SetBasePath(srcDirectory);
builder.Configuration.AddJsonFile(appSettingsPath, optional: false, reloadOnChange: true);

Console.WriteLine($"[Config] Source directory: {srcDirectory}");
Console.WriteLine($"[Config] AppSettings path: {appSettingsPath}");

var webPort = builder.Configuration.GetValue("WebPort", 5080);
var databasePath = builder.Configuration.GetValue("DatabasePath", "udp_collector.db") ?? "udp_collector.db";
var customTargetsDirectory = Path.Combine(srcDirectory, "custom-targets");

// Resolve relative database path relative to src directory
if (!Path.IsPathRooted(databasePath))
{
    databasePath = Path.GetFullPath(Path.Combine(srcDirectory, databasePath));
}

Console.WriteLine($"[Config] Database path from config: {databasePath}");
Console.WriteLine($"[Config] Resolved database path: {databasePath}");

// Override the configuration with the resolved path
builder.Configuration["DatabasePath"] = databasePath;

builder.WebHost.UseUrls($"http://localhost:{webPort}");

builder.Services.AddSingleton<InMemoryLaneStateStore>();
builder.Services.AddSingleton(new CustomTargetCatalog(customTargetsDirectory));
builder.Services.AddSingleton<LiveStateBroadcaster>();
builder.Services.AddSingleton<ILiveUpdatePublisher, BroadcastingLiveUpdatePublisher>();
builder.Services.AddSingleton<IJsonLiveMessageParser, JsonLiveMessageParser>();
builder.Services.AddHostedService<UdpBackendHostedService>();

var app = builder.Build();

Console.WriteLine($"Web UI listening on http://localhost:{webPort}");

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/state", (InMemoryLaneStateStore stateStore) => Results.Ok(stateStore.GetAll()));

app.MapGet("/api/targets", (CustomTargetCatalog catalog) => Results.Ok(catalog.GetAll()));
app.MapGet("/api/targets/templates/tic-tac-toe", () => Results.Ok(CustomTargetTemplates.TicTacToe()));
app.MapGet("/api/targets/templates/random-numbers", (int? count, int? seed) =>
    Results.Ok(CustomTargetTemplates.RandomNumbers(count ?? 16, seed ?? 12345)));
app.MapGet("/api/targets/{id}/pdf", (string id, CustomTargetCatalog catalog) =>
{
    var target = catalog.Find(id);
    return target is null
        ? Results.NotFound()
        : Results.File(CustomTargetPdf.Render(target), "application/pdf", $"{target.Name}.pdf");
});
app.MapPost("/api/targets", (CustomTargetDefinition target, CustomTargetCatalog catalog) =>
{
    try
    {
        var saved = catalog.Save(target);
        return Results.Ok(saved);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapGet("/api/live", async (HttpContext context, InMemoryLaneStateStore stateStore, LiveStateBroadcaster broadcaster) =>
{
    context.Response.Headers.CacheControl = "no-cache";
    context.Response.Headers.Connection = "keep-alive";
    context.Response.Headers["X-Accel-Buffering"] = "no";
    context.Response.ContentType = "text/event-stream";

    await WriteEventAsync(context.Response, "snapshot", stateStore.GetAll(), context.RequestAborted);

    await foreach (var laneState in broadcaster.Subscribe(context.RequestAborted).WithCancellation(context.RequestAborted))
    {
        await WriteEventAsync(context.Response, "lane", laneState, context.RequestAborted);
    }
});

app.MapFallbackToFile("index.html");

app.Run();

static async Task WriteEventAsync<T>(HttpResponse response, string eventName, T payload, CancellationToken cancellationToken)
{
    var json = JsonSerializer.Serialize(payload);
    await response.WriteAsync($"event: {eventName}\n", cancellationToken);
    await response.WriteAsync($"data: {json}\n\n", cancellationToken);
    await response.Body.FlushAsync(cancellationToken);
}

public sealed class LiveStateBroadcaster
{
    private readonly ConcurrentDictionary<Guid, Channel<LaneStateSnapshot>> _subscribers = new();

    public IAsyncEnumerable<LaneStateSnapshot> Subscribe(CancellationToken cancellationToken)
    {
        var channel = Channel.CreateUnbounded<LaneStateSnapshot>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

        var subscriptionId = Guid.NewGuid();
        _subscribers[subscriptionId] = channel;

        cancellationToken.Register(() =>
        {
            _subscribers.TryRemove(subscriptionId, out _);
            channel.Writer.TryComplete();
        });

        return ReadAsync(channel.Reader, subscriptionId, cancellationToken);
    }

    public ValueTask PublishAsync(LaneStateSnapshot laneState, CancellationToken cancellationToken)
    {
        foreach (var subscriber in _subscribers.Values)
        {
            subscriber.Writer.TryWrite(laneState);
        }

        return ValueTask.CompletedTask;
    }

    private async IAsyncEnumerable<LaneStateSnapshot> ReadAsync(
        ChannelReader<LaneStateSnapshot> reader,
        Guid subscriptionId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        try
        {
            while (await reader.WaitToReadAsync(cancellationToken))
            {
                while (reader.TryRead(out var laneState))
                {
                    yield return laneState;
                }
            }
        }
        finally
        {
            _subscribers.TryRemove(subscriptionId, out _);
        }
    }
}

public sealed class BroadcastingLiveUpdatePublisher : ILiveUpdatePublisher
{
    private readonly LiveStateBroadcaster _broadcaster;

    public BroadcastingLiveUpdatePublisher(LiveStateBroadcaster broadcaster)
    {
        _broadcaster = broadcaster;
    }

    public Task PublishShotAsync(LaneStateSnapshot state, CancellationToken cancellationToken)
    {
        return _broadcaster.PublishAsync(state, cancellationToken).AsTask();
    }
}

public sealed class UdpBackendHostedService : BackgroundService
{
    private readonly IConfiguration _configuration;
    private readonly IJsonLiveMessageParser _parser;
    private readonly InMemoryLaneStateStore _laneStateStore;
    private readonly ILiveUpdatePublisher _publisher;

    public UdpBackendHostedService(
        IConfiguration configuration,
        IJsonLiveMessageParser parser,
        InMemoryLaneStateStore laneStateStore,
        ILiveUpdatePublisher publisher)
    {
        _configuration = configuration;
        _parser = parser;
        _laneStateStore = laneStateStore;
        _publisher = publisher;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var port = _configuration.GetValue("UdpPort", 30169);
        var databasePath = _configuration.GetValue<string?>("DatabasePath") ?? "udp_collector.db";

        Console.WriteLine($"Starting web backend on UDP port {port}");

        await using var repository = new SqliteShotRepository(databasePath);
        await repository.InitializeAsync(stoppingToken);

        var workflow = new ShotWorkflow(_parser, _laneStateStore, repository, _publisher);

        using var udp =  new UdpClient(
            new IPEndPoint(IPAddress.Any, port));;

        while (!stoppingToken.IsCancellationRequested)
        {
            UdpReceiveResult received;

            try
            {
                received = await udp.ReceiveAsync().WaitAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            var rawMessage = Encoding.UTF8.GetString(received.Buffer);

            try
            {
                await workflow.HandleAsync(rawMessage, received.RemoteEndPoint, stoppingToken);
            }
            catch (Exception exception)
            {
                Console.WriteLine($"[{DateTime.UtcNow:O}] Failed to process UDP packet: {exception.Message}");
                Console.WriteLine($"Raw payload: {rawMessage}");
            }
        }
    }
}
