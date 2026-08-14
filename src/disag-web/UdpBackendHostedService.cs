using System.Net;
using System.Net.Sockets;
using System.Text;
using DisagWebsite.UdpCollector.Application;
using DisagWebsite.UdpCollector.Infrastructure;

namespace DisagWebsite;

public sealed class UdpBackendHostedService : BackgroundService
{
    private readonly ILogger<UdpBackendHostedService> _logger;
    private readonly IConfiguration _configuration;
    private readonly IServiceProvider _serviceProvider;

    public UdpBackendHostedService(
        ILogger<UdpBackendHostedService> logger,
        IConfiguration configuration,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _configuration = configuration;
        _serviceProvider = serviceProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var udpPort = _configuration.GetValue("UdpPort", 30169);
        
        _logger.LogInformation("Starting UDP backend on port {UdpPort}", udpPort);

        try
        {
            using var udpClient = new UdpClient(udpPort);
            _logger.LogInformation("UDP backend started successfully on port {UdpPort}", udpPort);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var result = await udpClient.ReceiveAsync(stoppingToken);
                    var rawMessage = Encoding.UTF8.GetString(result.Buffer);

                    // Process the message in a background task to not block UDP reception
                    _ = ProcessMessageAsync(rawMessage, result.RemoteEndPoint, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    // Expected when service is stopping
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error receiving UDP packet");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "UDP backend failed to start on port {UdpPort}", udpPort);
            throw;
        }
    }

    private async Task ProcessMessageAsync(string rawMessage, IPEndPoint remoteEndPoint, CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        
        try
        {
            var parser = scope.ServiceProvider.GetRequiredService<IJsonLiveMessageParser>();
            var laneStateStore = scope.ServiceProvider.GetRequiredService<InMemoryLaneStateStore>();
            var publisher = scope.ServiceProvider.GetRequiredService<ILiveUpdatePublisher>();

            var envelope = parser.ParseEnvelope(rawMessage);

            if (envelope.MessageType != DisagWebsite.UdpCollector.Domain.MessageType.Event ||
                envelope.MessageVerb != DisagWebsite.UdpCollector.Domain.MessageVerb.Shot)
            {
                _logger.LogDebug(
                    "Ignored {MessageType}/{MessageVerb} from {RemoteEndPoint}",
                    envelope.MessageType,
                    envelope.MessageVerb,
                    remoteEndPoint);
                return;
            }

            foreach (var objectElement in envelope.Objects)
            {
                var shot = parser.ParseShot(objectElement);
                var state = laneStateStore.Upsert(shot, DateTime.UtcNow);

                await publisher.PublishShotAsync(state, cancellationToken);

                _logger.LogInformation(
                    "Received shot from {RemoteEndPoint}: Range {Range}, Shot #{ShotCount} ({FullValue}/{DecValue})",
                    remoteEndPoint,
                    state.Range,
                    state.ShotCount,
                    state.LatestShot.FullValue,
                    state.LatestShot.DecValue);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process UDP packet from {RemoteEndPoint}", remoteEndPoint);
        }
    }
}
