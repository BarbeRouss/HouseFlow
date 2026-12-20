using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace HouseFlow.Contracts;

/// <summary>
/// <c>PUT /maintenances/{id}</c> tells « absent » (unchanged) from an explicit <c>null</c> (« Sans période ») for
/// <c>intervalMonths</c> only, which a generated property cannot express: the converter below records whether the field
/// was in the body (<see cref="IntervalMonthsSpecified"/>); every other field keeps the generated shape.
/// </summary>
[JsonConverter(typeof(UpdateMaintenanceRequestConverter))]
public partial class UpdateMaintenanceRequest : IValidatableObject
{
    /// <summary>True when the body carried <c>intervalMonths</c>, even as <c>null</c>.</summary>
    public bool IntervalMonthsSpecified { get; init; }

    // The global JsonStringEnumConverter also accepts integers: reject a schedule mode outside the contract (e.g. 7).
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ScheduleMode is { } mode && !Enum.IsDefined(mode))
            yield return new ValidationResult("Invalid schedule mode", new[] { nameof(ScheduleMode) });
    }
}

internal sealed class UpdateMaintenanceRequestConverter : JsonConverter<UpdateMaintenanceRequest>
{
    private const string IntervalMonthsName = "intervalMonths";

    /// <summary>The wire shape, read with the default rules; the converter adds what they cannot see.</summary>
    private sealed record Wire(
        [property: JsonPropertyName("anchorDay")] int? AnchorDay,
        [property: JsonPropertyName("anchorMonth")] int? AnchorMonth,
        [property: JsonPropertyName("anchorYear")] int? AnchorYear,
        [property: JsonPropertyName("intervalMonths")] int? IntervalMonths,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("notes")] string? Notes,
        [property: JsonPropertyName("scheduleMode")]
        [property: JsonConverter(typeof(JsonStringEnumConverter<ScheduleMode>))] ScheduleMode? ScheduleMode);

    public override UpdateMaintenanceRequest? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return null;

        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("Expected a JSON object.");

        var wire = root.Deserialize<Wire>(options) ?? throw new JsonException("Expected a JSON object.");
        var specified = root.EnumerateObject()
            .Any(property => string.Equals(property.Name, IntervalMonthsName, StringComparison.OrdinalIgnoreCase));

        return new UpdateMaintenanceRequest(
            wire.AnchorDay, wire.AnchorMonth, wire.AnchorYear, wire.IntervalMonths, wire.Name, wire.Notes, wire.ScheduleMode)
        {
            IntervalMonthsSpecified = specified,
        };
    }

    public override void Write(Utf8JsonWriter writer, UpdateMaintenanceRequest value, JsonSerializerOptions options)
    {
        var wire = new Wire(
            value.AnchorDay, value.AnchorMonth, value.AnchorYear, value.IntervalMonths, value.Name, value.Notes, value.ScheduleMode);
        var node = JsonSerializer.SerializeToNode(wire, options)!.AsObject();
        // Absent stays absent: a null is only written when it was explicit (« Sans période »).
        if (!value.IntervalMonthsSpecified && value.IntervalMonths is null)
            node.Remove(IntervalMonthsName);
        node.WriteTo(writer);
    }
}
