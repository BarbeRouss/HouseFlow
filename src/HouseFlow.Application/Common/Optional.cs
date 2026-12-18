using System.Text.Json;
using System.Text.Json.Serialization;

namespace HouseFlow.Application.Common;

/// <summary>
/// A request field that tells « absent » (<see cref="IsSet"/> false: keep the stored value) from an explicit JSON
/// <c>null</c> (<see cref="IsSet"/> true, <see cref="Value"/> null: clear it). A plain <c>int?</c> cannot: both read as
/// null. Used where null is a legitimate value to store, e.g. <c>intervalMonths: null</c> = « Sans période » on a partial
/// update. Declare the property with <c>[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]</c>
/// so an unset value is also left out when the request is serialized.
/// </summary>
[JsonConverter(typeof(OptionalConverterFactory))]
public readonly record struct Optional<T>(bool IsSet, T? Value)
{
    /// <summary>The field was sent with this value (null included).</summary>
    public static Optional<T> Of(T? value) => new(true, value);

    public static implicit operator Optional<T>(T? value) => Of(value);
}

internal sealed class OptionalConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(Optional<>);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(
            typeof(OptionalConverter<>).MakeGenericType(typeToConvert.GetGenericArguments()[0]))!;
}

internal sealed class OptionalConverter<T> : JsonConverter<Optional<T>>
{
    // Without this a JSON null would never reach the converter and would read as « not set ».
    public override bool HandleNull => true;

    public override Optional<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        Optional<T>.Of(JsonSerializer.Deserialize<T>(ref reader, options));

    public override void Write(Utf8JsonWriter writer, Optional<T> value, JsonSerializerOptions options)
    {
        if (value.Value is null) writer.WriteNullValue();
        else JsonSerializer.Serialize(writer, value.Value, options);
    }
}
