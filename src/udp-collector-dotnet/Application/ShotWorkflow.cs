using System.Net;
using System.Text.Json;
using DisagWebsite.UdpCollector.Domain;
using DisagWebsite.UdpCollector.Infrastructure;

namespace DisagWebsite.UdpCollector.Application;

public interface IShotWorkflow
{
    Task HandleAsync(string rawMessage, IPEndPoint remoteEndPoint, CancellationToken cancellationToken);
}

public sealed class ShotWorkflow : IShotWorkflow
{
    private readonly IJsonLiveMessageParser _parser;
    private readonly ILaneStateStore _laneStateStore;
    private readonly IShotRepository _repository;
    private readonly ILiveUpdatePublisher _publisher;

    public ShotWorkflow(
        IJsonLiveMessageParser parser,
        ILaneStateStore laneStateStore,
        IShotRepository repository,
        ILiveUpdatePublisher publisher)
    {
        _parser = parser;
        _laneStateStore = laneStateStore;
        _repository = repository;
        _publisher = publisher;
    }

    public async Task HandleAsync(string rawMessage, IPEndPoint remoteEndPoint, CancellationToken cancellationToken)
    {
        var receivedAtUtc = DateTime.UtcNow;
        var envelope = _parser.ParseEnvelope(rawMessage);

        if (envelope.MessageType != MessageType.Event || envelope.MessageVerb != MessageVerb.Shot)
        {
            Console.WriteLine($"[{receivedAtUtc:O}] Ignored non-shot envelope {envelope.UUID} ({envelope.MessageType}/{envelope.MessageVerb}) from {remoteEndPoint} with {envelope.Objects.Length} object(s)");
            return;
        }

        foreach (var objectElement in envelope.Objects)
        {
            var shot = _parser.ParseShot(objectElement);
            var state = _laneStateStore.Upsert(shot, receivedAtUtc);

            await _repository.SaveShotAsync(new ShotRecord(
                EnvelopeUuid: envelope.UUID,
                ReceivedAtUtc: receivedAtUtc,
                RemoteEndPoint: remoteEndPoint,
                Shot: shot,
                RawPayload: rawMessage), cancellationToken);

            Console.WriteLine($"[{receivedAtUtc:O}] Collected shot {shot.UUID} for range {shot.Range} from {remoteEndPoint} (envelope {envelope.UUID})");

            await _publisher.PublishShotAsync(state, cancellationToken);
        }
    }
}

public interface IJsonLiveMessageParser
{
    LiveMessageEnvelope ParseEnvelope(string rawMessage);
    Shot ParseShot(JsonElement shotElement);
}

public interface ILaneStateStore
{
    LaneStateSnapshot Upsert(Shot shot, DateTime receivedAtUtc);
    IReadOnlyCollection<LaneStateSnapshot> GetAll();
}

public interface IShotRepository
{
    Task InitializeAsync(CancellationToken cancellationToken);
    Task SaveShotAsync(ShotRecord record, CancellationToken cancellationToken);
}

public interface ILiveUpdatePublisher
{
    Task PublishShotAsync(LaneStateSnapshot state, CancellationToken cancellationToken);
}
