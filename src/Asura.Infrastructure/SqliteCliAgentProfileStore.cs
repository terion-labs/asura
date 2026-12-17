using Asura.Application;
using Asura.Core;

namespace Asura.Infrastructure;

public sealed class SqliteCliAgentProfileStore(AsuraDatabase database) : ICliAgentProfileStore
{
    public async ValueTask<IReadOnlyList<CliAgentProfile>> LoadAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, connection_id, name, executable, arguments, directory
            FROM cli_agent_profiles ORDER BY name COLLATE NOCASE;
            """;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var profiles = new List<CliAgentProfile>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            profiles.Add(new CliAgentProfile(Guid.Parse(reader.GetString(0)), new ConnectionId(reader.GetString(1)),
                reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5)));
        }

        return profiles;
    }

    public async ValueTask SaveAsync(CliAgentProfile profile, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);
        await using var connection = await database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO cli_agent_profiles (id, connection_id, name, executable, arguments, directory)
            VALUES ($id, $connection, $name, $executable, $arguments, $directory)
            ON CONFLICT(id) DO UPDATE SET name=excluded.name, executable=excluded.executable,
                arguments=excluded.arguments, directory=excluded.directory
            WHERE connection_id=excluded.connection_id;
            """;
        command.Parameters.AddWithValue("$id", profile.Id.ToString("D"));
        command.Parameters.AddWithValue("$connection", profile.Connection.Value);
        command.Parameters.AddWithValue("$name", profile.Name);
        command.Parameters.AddWithValue("$executable", profile.Executable);
        command.Parameters.AddWithValue("$arguments", profile.Arguments);
        command.Parameters.AddWithValue("$directory", profile.Directory);
        if (await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) != 1)
        {
            throw new InvalidOperationException("The launch profile belongs to a different connection.");
        }
    }

    public async ValueTask DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM cli_agent_profiles WHERE id=$id;";
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
