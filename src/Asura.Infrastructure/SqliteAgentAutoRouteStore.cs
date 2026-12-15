using System.Buffers;
using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Asura.Application;
using Asura.Core;
using Microsoft.Data.Sqlite;

namespace Asura.Infrastructure;

public sealed class SqliteAgentAutoRouteStore : IAgentAutoRouteStore
{
    private const int SchemaVersion = 1;

    private readonly AsuraDatabase _database;

    public SqliteAgentAutoRouteStore(AsuraDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public event EventHandler? Changed;

    public async ValueTask<ApplicationRunResult<AgentAutoRoute?>> ReadAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = await _database.OpenConnectionAsync(cancellationToken)
                .ConfigureAwait(false);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT route_json
                FROM agent_auto_route_preference
                WHERE singleton_id = 1;
                """;
            var value = await command.ExecuteScalarAsync(cancellationToken)
                .ConfigureAwait(false);
            if (value is DBNull or null)
            {
                return ApplicationRunResult<AgentAutoRoute?>.Success(null);
            }

            return Deserialize((string)value) is { } route
                ? ApplicationRunResult<AgentAutoRoute?>.Success(route)
                : Failure<AgentAutoRoute?>("The stored Auto route is invalid.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Failure<AgentAutoRoute?>(
                "Loading the Auto route was canceled.",
                ApplicationRunErrorCode.Cancelled);
        }
        catch (JsonException)
        {
            return Failure<AgentAutoRoute?>("The stored Auto route is unreadable.");
        }
        catch (SqliteException exception)
        {
            return Failure<AgentAutoRoute?>(
                "The Auto route could not be loaded.",
                MapSqliteError(exception));
        }
    }

    public async ValueTask<ApplicationRunResult<Unit>> WriteAsync(
        AgentAutoRoute? route,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = await _database.OpenConnectionAsync(cancellationToken)
                .ConfigureAwait(false);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE agent_auto_route_preference
                SET route_json = $routeJson
                WHERE singleton_id = 1;
                """;
            command.Parameters.AddWithValue(
                "$routeJson",
                route is null ? DBNull.Value : Serialize(route));
            if (await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) != 1)
            {
                return Failure<Unit>("The Auto route row is missing.");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Failure<Unit>(
                "Saving the Auto route was canceled.",
                ApplicationRunErrorCode.Cancelled);
        }
        catch (SqliteException exception)
        {
            return Failure<Unit>(
                "The Auto route could not be saved.",
                MapSqliteError(exception));
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return ApplicationRunResult<Unit>.Success(Unit.Value);
    }

    internal static string Serialize(AgentAutoRoute route)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", SchemaVersion);
            writer.WriteBoolean("enabled", route.IsEnabled);
            writer.WriteString("protocol", route.Protocol.ToString());
            WriteSelection(writer, "decisionModel", route.DecisionModel);
            writer.WriteStartArray("candidates");
            foreach (var candidate in route.Candidates)
            {
                writer.WriteStartObject();
                writer.WriteString("provider", candidate.Model.Provider);
                writer.WriteString("model", candidate.Model.Model);
                writer.WriteString("effort", candidate.Effort.ToString());
                writer.WriteString("useFor", candidate.UseFor);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>Reads a stored route, or null when it is not one this version wrote.</summary>
    internal static AgentAutoRoute? Deserialize(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("schemaVersion", out var version)
            || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt32(out var schemaVersion)
            || schemaVersion != SchemaVersion
            || !root.TryGetProperty("enabled", out var enabled)
            || enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
            || !TryReadEnum<AgentDecisionProtocol>(root, "protocol", out var protocol)
            || !root.TryGetProperty("decisionModel", out var decisionModel)
            || ReadSelection(decisionModel) is not { } decision
            || !root.TryGetProperty("candidates", out var candidates)
            || candidates.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var parsed = ImmutableArray.CreateBuilder<AgentRouteCandidate>();
        foreach (var candidate in candidates.EnumerateArray())
        {
            if (ReadSelection(candidate) is not { } selection
                || !TryReadEnum<AgentReasoningEffort>(candidate, "effort", out var effort)
                || ReadString(candidate, "useFor") is not { } useFor)
            {
                return null;
            }

            try
            {
                parsed.Add(new AgentRouteCandidate(selection, effort, useFor));
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        try
        {
            return new AgentAutoRoute(decision, protocol, parsed.ToImmutable())
            {
                IsEnabled = enabled.GetBoolean(),
            };
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static void WriteSelection(
        Utf8JsonWriter writer,
        string name,
        AgentModelSelection selection)
    {
        writer.WriteStartObject(name);
        writer.WriteString("provider", selection.Provider);
        writer.WriteString("model", selection.Model);
        writer.WriteEndObject();
    }

    private static AgentModelSelection? ReadSelection(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || ReadString(element, "provider") is not { } provider
            || ReadString(element, "model") is not { } model)
        {
            return null;
        }

        var selection = new AgentModelSelection(provider, model);
        return selection.IsStructurallyValid() ? selection : null;
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool TryReadEnum<T>(JsonElement element, string name, out T value)
        where T : struct, Enum
    {
        value = default;
        // Enum.TryParse also accepts numbers and flag lists; only a declared name is a stored value.
        return element.ValueKind == JsonValueKind.Object
            && ReadString(element, name) is { } text
            && Enum.GetNames<T>().Contains(text, StringComparer.Ordinal)
            && Enum.TryParse(text, ignoreCase: false, out value);
    }

    private static ApplicationRunResult<T> Failure<T>(
        string message,
        ApplicationRunErrorCode code = ApplicationRunErrorCode.StorageFailure) =>
        ApplicationRunResult<T>.Failure(new ApplicationRunError(code, message));

    private static ApplicationRunErrorCode MapSqliteError(SqliteException exception) =>
        exception.SqliteErrorCode is 5 or 6
            ? ApplicationRunErrorCode.StorageUnavailable
            : ApplicationRunErrorCode.StorageFailure;
}
