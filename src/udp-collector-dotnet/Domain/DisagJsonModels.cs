using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DisagWebsite.UdpCollector.Domain;

public enum MessageType
{
    Command,
    Event
}

public enum MessageVerb
{
    Shot,
    Series,
    Result,
    TLightSequence,
    Competition,
    CompetitionContext,
    Unknown
}

public enum DiscType
{
    LG,
    LGA,
    LP,
    LPA,
    KK,
    KKA,
    KYFFH,
    ZS,
    ZSA,
    ZSTRD,
    LPS,
    LPI
}

public enum TrafficLightStatus
{
    Off,
    Red,
    Green
}

public enum SourceType
{
    OpticScore,
    RedDot
}

public enum CompetitionStatus
{
    Unknown,
    Planned,
    Running,
    Finished,
    Paused
}

public sealed record LiveMessageEnvelope
{
    public Guid UUID { get; init; }
    public MessageType MessageType { get; init; }
    public MessageVerb MessageVerb { get; init; }
    public int[] Ranges { get; init; } = [];
    public bool Sequential { get; init; }
    public JsonElement[] Objects { get; init; } = [];
}

public sealed record Shot
{
    [JsonConverter(typeof(DisagDateTimeConverter))]
    public DateTime ShotDateTime { get; init; }

    public Guid UUID { get; init; }
    public TrafficLightStatus TLStatus { get; init; }
    public int LastTLChange { get; init; }
    public SourceType Source { get; init; }
    public int Range { get; init; }
    public Shooter? Shooter { get; init; }
    public DiscType DiscType { get; init; }
    public int X { get; init; }
    public int Y { get; init; }
    public double Distance { get; init; }
    public int Count { get; init; }
    public int FullValue { get; init; }
    public double DecValue { get; init; }
    public int Run { get; init; }
    public bool IsValid { get; init; }
    public bool IsWarmup { get; init; }
    public bool IsHot { get; init; }
    public bool IsDummy { get; init; }
    public bool IsInnerten { get; init; }
    public bool IsShootoff { get; init; }
    public MenuItem? MenuItem { get; init; }
    public string? Remark { get; init; }
}

public sealed record Shooter
{
    public Guid UUID { get; init; }
    public string? Firstname { get; init; }
    public string? Lastname { get; init; }
    public int? Birthyear { get; init; }
    public string? InternalID { get; init; }
    public string? Identification { get; init; }
    public JsonElement? Team { get; init; }
    public Club? Club { get; init; }
}

public sealed record Club
{
    public Guid UUID { get; init; }
    public string? Name { get; init; }
    public string? ShortName { get; init; }
    public string? ID { get; init; }
}

public sealed record Team
{
    public Guid UUID { get; init; }
    public string? Name { get; init; }
    public string? ShortName { get; init; }
    public string? ID { get; init; }
}

public sealed record MenuItem
{
    public Guid UUID { get; init; }
    public string? MenuID { get; init; }
    public string? MenuPointName { get; init; }
    public string? MenuItemName { get; init; }
}

public sealed record TLightSequence
{
    public long DelayBeforeStart { get; init; }
    public TrafficLightStatus FirstStatus { get; init; }
    public long FirstStatusDuration { get; init; }
    public TrafficLightStatus SecondStatus { get; init; }
    public long SecondStatusDuration { get; init; }
    public int Loops { get; init; }
}

public sealed record Series
{
    public Guid UUID { get; init; }
    public int? Number { get; init; }
    public string? Name { get; init; }
    public List<Result>? Results { get; init; }
}

public sealed record Result
{
    public Guid UUID { get; init; }
    public int? FullValue { get; init; }
    public double? DecValue { get; init; }
    public bool? IsValid { get; init; }
}

public sealed record RangeSettings
{
    public Guid UUID { get; init; }
    public string? Name { get; init; }
    public string? Description { get; init; }
}

public sealed record Competition
{
    public Guid UUID { get; init; }
    public string? Name { get; init; }
    public CompetitionStatus Status { get; init; }
    public RangeSettings? RangeSettings { get; init; }
}

public sealed record CompetitionContext
{
    public Guid UUID { get; init; }
    public Competition? Competition { get; init; }
    public string? ContextName { get; init; }
}

public sealed class DisagDateTimeConverter : JsonConverter<DateTime>
{
    private const string DisagFormat = "yyyy-MM-dd HH:mm:ss.fff";

    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetString();
        if (string.IsNullOrWhiteSpace(value))
        {
            return default;
        }

        return DateTime.ParseExact(value, DisagFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToUniversalTime().ToString(DisagFormat, CultureInfo.InvariantCulture));
    }
}