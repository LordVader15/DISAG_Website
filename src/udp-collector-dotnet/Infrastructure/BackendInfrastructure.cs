using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using DisagWebsite.UdpCollector.Application;
using DisagWebsite.UdpCollector.Domain;
using Microsoft.Data.Sqlite;

namespace DisagWebsite.UdpCollector.Infrastructure;

public sealed class JsonLiveMessageParser : IJsonLiveMessageParser
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    public LiveMessageEnvelope ParseEnvelope(string rawMessage)
    {
        var envelope = JsonSerializer.Deserialize<LiveMessageEnvelope>(rawMessage, Options);
        if (envelope is null)
        {
            throw new JsonException("Message envelope could not be parsed.");
        }

        return envelope;
    }

    public Shot ParseShot(JsonElement shotElement)
    {
        var shot = shotElement.Deserialize<Shot>(Options);
        if (shot is null)
        {
            throw new JsonException("Shot payload could not be parsed.");
        }

        return shot;
    }

    private static JsonSerializerOptions CreateOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
    }

    static JsonLiveMessageParser()
    {
        Options.Converters.Add(new JsonStringEnumConverter());
    }
}

public sealed record ShotRecord(
    Guid EnvelopeUuid,
    DateTime ReceivedAtUtc,
    IPEndPoint RemoteEndPoint,
    Shot Shot,
    string RawPayload);

public sealed record LaneStateSnapshot(
    int Range,
    Shot LatestShot,
    DateTime ReceivedAtUtc,
    int ShotCount,
    IReadOnlyList<Shot> Shots);

public sealed class InMemoryLaneStateStore : ILaneStateStore
{
    private readonly ConcurrentDictionary<int, LaneStateSnapshot> _laneStates = new();

    public LaneStateSnapshot Upsert(Shot shot, DateTime receivedAtUtc)
    {
        var snapshot = _laneStates.AddOrUpdate(
            shot.Range,
            _ => new LaneStateSnapshot(shot.Range, shot, receivedAtUtc, 1, [shot]),
            (_, existing) =>
            {
                var shots = existing.Shots.ToList();
                shots.Add(shot);
                return new LaneStateSnapshot(shot.Range, shot, receivedAtUtc, existing.ShotCount + 1, shots);
            });

        return snapshot;
    }

    public IReadOnlyCollection<LaneStateSnapshot> GetAll()
    {
        return _laneStates.Values.OrderBy(state => state.Range).ToArray();
    }
}

public sealed class ConsoleLiveUpdatePublisher : ILiveUpdatePublisher
{
    public Task PublishShotAsync(LaneStateSnapshot state, CancellationToken cancellationToken)
    {
        Console.WriteLine($"[{state.ReceivedAtUtc:O}] Range {state.Range} -> shot #{state.ShotCount} ({state.LatestShot.FullValue}/{state.LatestShot.DecValue:0.0})");
        return Task.CompletedTask;
    }
}

public sealed class SqliteShotRepository : IShotRepository, IAsyncDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteShotRepository(string databasePath)
    {
        // Ensure the directory exists
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var fullPath = Path.GetFullPath(databasePath);
        Console.WriteLine($"[Database] Using database at: {fullPath}");
        
        _connection = new SqliteConnection($"Data Source={fullPath}");
    }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await _connection.OpenAsync(cancellationToken);

        await using var command = _connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS shots (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                received_at_utc TEXT NOT NULL,
                envelope_uuid TEXT NOT NULL,
                remote_endpoint TEXT NOT NULL,
                range_number INTEGER NOT NULL,
                shot_uuid TEXT NOT NULL,
                message_type TEXT NOT NULL,
                message_verb TEXT NOT NULL,
                payload_json TEXT NOT NULL
            )
            """;

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task SaveShotAsync(ShotRecord record, CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = """
            INSERT INTO shots (
                received_at_utc,
                envelope_uuid,
                remote_endpoint,
                range_number,
                shot_uuid,
                message_type,
                message_verb,
                payload_json)
            VALUES ($received_at_utc, $envelope_uuid, $remote_endpoint, $range_number, $shot_uuid, $message_type, $message_verb, $payload_json)
            """;

        command.Parameters.AddWithValue("$received_at_utc", record.ReceivedAtUtc.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$envelope_uuid", record.EnvelopeUuid.ToString());
        command.Parameters.AddWithValue("$remote_endpoint", record.RemoteEndPoint.ToString());
        command.Parameters.AddWithValue("$range_number", record.Shot.Range);
        command.Parameters.AddWithValue("$shot_uuid", record.Shot.UUID.ToString());
        command.Parameters.AddWithValue("$message_type", MessageType.Event.ToString());
        command.Parameters.AddWithValue("$message_verb", MessageVerb.Shot.ToString());
        command.Parameters.AddWithValue("$payload_json", JsonSerializer.Serialize(record.Shot, CreateOptions()));

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}