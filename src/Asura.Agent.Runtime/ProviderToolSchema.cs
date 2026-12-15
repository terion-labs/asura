using System.Buffers;
using System.Text.Json;

namespace Asura.Agent.Runtime;

/// <summary>
/// Trims a built-in tool schema to what guides a model. Every bound removed
/// here is still enforced by the tool's own argument parser, so the schema a
/// model reads can stay small without the host accepting more.
/// </summary>
internal static class ProviderToolSchema
{
    private const string IdentifierPattern = "^[A-Za-z0-9_-]+$";
    private const double LargestUsefulBound = 100_000;
    private const int SmallestTextLimit = 512;
    private const int SmallestListLimit = 16;

    public static JsonElement Trim(JsonElement schema)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            WriteSchema(writer, schema, isRoot: true);
        }

        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return document.RootElement.Clone();
    }

    private static void WriteSchema(Utf8JsonWriter writer, JsonElement schema, bool isRoot)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            schema.WriteTo(writer);
            return;
        }

        writer.WriteStartObject();
        foreach (var keyword in schema.EnumerateObject())
        {
            if (IsDropped(keyword, isRoot))
            {
                continue;
            }

            writer.WritePropertyName(keyword.Name);
            switch (keyword.Name)
            {
                case "properties" when keyword.Value.ValueKind == JsonValueKind.Object:
                    writer.WriteStartObject();
                    foreach (var property in keyword.Value.EnumerateObject())
                    {
                        writer.WritePropertyName(property.Name);
                        WriteSchema(writer, property.Value, isRoot: false);
                    }

                    writer.WriteEndObject();
                    break;
                case "items":
                    WriteSchema(writer, keyword.Value, isRoot: false);
                    break;
                case "oneOf" or "anyOf" when keyword.Value.ValueKind == JsonValueKind.Array:
                    writer.WriteStartArray();
                    foreach (var alternative in keyword.Value.EnumerateArray())
                    {
                        WriteSchema(writer, alternative, isRoot: false);
                    }

                    writer.WriteEndArray();
                    break;
                default:
                    keyword.Value.WriteTo(writer);
                    break;
            }
        }

        writer.WriteEndObject();
    }

    private static bool IsDropped(JsonProperty keyword, bool isRoot) =>
        keyword.Name switch
        {
            "minLength" or "minItems" or "uniqueItems" or "maxProperties" => true,
            // An identifier's length says nothing; how much text or how many
            // items a call may carry is a limit a model can plan around.
            "maxLength" => IsBelow(keyword.Value, SmallestTextLimit),
            "maxItems" => IsBelow(keyword.Value, SmallestListLimit),
            "additionalProperties" => keyword.Value.ValueKind == JsonValueKind.False,
            "required" => keyword.Value.ValueKind == JsonValueKind.Array
                && keyword.Value.GetArrayLength() == 0,
            // Which fields go together is stated once in the description; a
            // root alternative list repeats it and several providers reject it.
            "oneOf" => isRoot,
            "minimum" => keyword.Value.ValueKind == JsonValueKind.Number
                && keyword.Value.GetDouble() is 0 or 1 or <= -LargestUsefulBound,
            "maximum" => keyword.Value.ValueKind == JsonValueKind.Number
                && keyword.Value.GetDouble() >= LargestUsefulBound,
            "default" => keyword.Value.ValueKind == JsonValueKind.False
                || (keyword.Value.ValueKind == JsonValueKind.Number
                    && keyword.Value.GetDouble() == 0),
            "pattern" => keyword.Value.ValueKind == JsonValueKind.String
                && string.Equals(
                    keyword.Value.GetString(),
                    IdentifierPattern,
                    StringComparison.Ordinal),
            _ => false,
        };

    private static bool IsBelow(JsonElement value, int limit) =>
        value.ValueKind != JsonValueKind.Number || value.GetDouble() < limit;
}
