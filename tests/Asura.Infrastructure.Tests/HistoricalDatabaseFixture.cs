using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Asura.Infrastructure.Tests;

internal static class HistoricalDatabaseFixture
{
    public const string DefinitionId = "layout-existing";
    public const string DefinitionName = "Existing layout";
    public const string InterruptedRunId = "run-interrupted";
    public const string InterruptedSnapshotKey = "desktop.main-window";
    public const string OtherRunId = "run-other";
    public const string RecentSessionId = "session-existing";
    public const string AuditEventId = "event-existing";

    private const string DefinitionPayload =
        """{"id":{"value":"layout-existing"},"schemaVersion":1,"name":"Existing layout","grid":{"columns":1,"rows":1},"slots":[{"id":{"value":"main"},"bounds":{"column":0,"row":0,"columnSpan":1,"rowSpan":1},"minimumSize":{"width":160,"height":100}}]}""";
    private const string RecoveryPayload = "{}";

    private static readonly IReadOnlyDictionary<int, FrozenMigrationReceipt> FrozenMigrations =
        new Dictionary<int, FrozenMigrationReceipt>
        {
            [1] = new(
                "durable-definitions-and-recovery",
                "A50577BDFD6FF8838E9FC23C78FCBC82A7FB0DCA16F9921351336170CA87367C",
                IsDestructive: false),
            [2] = new(
                "bounded-recent-session-history",
                "F44E5718FFA889BD13A89867FF545AFD3BC3B6873BED106772C9A6DC7E460595",
                IsDestructive: false),
            [3] = new(
                "revisioned-recent-session-retention",
                "02BD2F718F1860C3BDA9BC0F864D6009670BAC1CC4CA3D4BDAAD747AF8E60A73",
                IsDestructive: false),
            [4] = new(
                "versioned-first-run-progress",
                "F776BF5851BDF9FB58F4A6AB85F203B582EA8865C87EF4D40B95475194F32325",
                IsDestructive: false),
            [5] = new(
                "durable-agent-action-audit-state",
                "4894FAD84D4564429553057C3AB1C65D0F3E1C3795F40E353A94D3D93BC3A1F1",
                IsDestructive: false),
            [6] = new(
                "indexed-agent-run-audit-reading",
                "D8C1BEDF1C2E218569363632927A1B2CF78E37DA4B88494B853AC28267B9F320",
                IsDestructive: false),
            [7] = new(
                "session-restore-preference",
                "653DC5C26135B69989F1F543AD93AE14971163B11F82B4E1E4BB4708E75F53B7",
                IsDestructive: false),
            [8] = new(
                "file-preview-settings",
                "09E65A4C7D6B42B9398454CB500D9E841591A1A1A83D10DA6B32B200AAEDF33E",
                IsDestructive: false),
            [9] = new(
                "session-history-is-opt-in",
                "E22939EC49C7784C21CF680A1EDC0F09D10349582050D368130C4930DFFAC905",
                IsDestructive: false),
            [10] = new(
                "terminal-multiplexing",
                // Asura starts a separate database lineage. Pin its renamed
                // session-name constraint; previous-product databases are never opened.
                "96E301AD97F8E2B98883FEC8FFE822FF2D22BBF8EC293C90423A585B5CBD530E",
                IsDestructive: false),
            [11] = new(
                "durable-native-agent-checkpoints",
                "1A08829A461F76345327BC3C4138EAB9AF8583382A0E111F6228837D11009E76",
                IsDestructive: false),
            [12] = new(
                "favorite-agent-models",
                "959A4DDE73042D2347FFBB201304C8EDC56D73AA1392CDAB74CBBCA30E122BC3",
                IsDestructive: false),
            [13] = new(
                "default-agent-policy",
                "A44BE322605B06AB5907A7C7F8302B57D9F6D9E81566A9989D33B4F35ADE249C",
                IsDestructive: false),
            [14] = new(
                "workspace-scoped-agent-checkpoints",
                "7ECE2A9184D3EC0A189C45F4C405669B1730BEB80204CADE4E27A8E6DC620334",
                IsDestructive: false),
            [15] = new(
                "browser-profile-preference",
                "F1E0DBBA2A536B0B23F7177DFB8A9A9AF0EE37E079F87DF972B6DD47B585B3C3",
                IsDestructive: false),
            [16] = new(
                "git-panel-preference",
                "AE0074C7A043DD94596610E86285AAA5A19B927C96ADA184AD8B9342F6D95B64",
                IsDestructive: false),
            [17] = new(
                "named-browser-profile-preference",
                "AE3205BDBF925D000BB9041FE7EE4415D0ED5D5399DA5AEEDCC173D7423856B1",
                IsDestructive: false),
            [18] = new(
                "bounded-mcp-diagnostic-summary",
                "0462131CB0ECD8233648B5C50D4A5B4E615F957FF5FBCF4148D31FC8D17D5299",
                IsDestructive: false),
            [19] = new(
                "revisioned-agent-run-history",
                "201C2A62A05649DE083A849A88D5330259D10526BDDC5A7D9F701D9477D9191C",
                IsDestructive: false),
            [20] = new(
                "migrate-durable-definition-payloads",
                "90A375AB80FE3B05EC6346D5E5DFF00A62A91CCC6DEAF3B9F73D935CD05A1CD6",
                IsDestructive: true),
            [21] = new(
                "browser-address-history",
                "F50929DD9BED1361CB7AFC4B0C31B02BB2FD27DC3DABFC1432113A9974E48DAD",
                IsDestructive: false),
            [22] = new(
                "agent-file-attachments",
                "C425AB5BBA89CDAE4AC275628B944EAD2AA70A110117A71009C06B345BD607F7",
                IsDestructive: false),
            [23] = new(
                "git-drafts-and-recent-repositories",
                "BC35FBF46A69AF86FC8636FB56A52F27670DBDCFE0FA07977CC5F84A76207A57",
                IsDestructive: false),
            [24] = new(
                "git-display-and-commit-preferences",
                "0083DB74EAFDE32F2540CC28EA9F111786E8F945ADD56F99316311660A912F81",
                IsDestructive: false),
            [25] = new(
                "quick-terminal-control-grave-hotkey",
                "9E46D482F645831B07A0138905AD3B65A785A0F6E16E84B0EA35B73C92895A5D",
                IsDestructive: false),
            [26] = new(
                "mcp-legacy-trust-review",
                "A1148446CB045EFEF35B3544343F7343A584263D18741E41B86E4C845EA217EB",
                IsDestructive: false),
            [27] = new(
                "agent-auto-route-preference",
                "4E3239E49F6588231A43EE24D6C28D1047E785EBFBEC982B8192E8B38D92E777",
                IsDestructive: false),
            [28] = new(
                "cli-agent-launch-profiles",
                "80EAAFB43294318F15BDEE0429F507CC3C797BD1383F9BA0B251BBF6576B10A6",
                IsDestructive: false),
        };

    public static readonly DateTimeOffset ReferenceTime =
        new(2026, 7, 23, 8, 30, 0, TimeSpan.Zero);

    public static async Task CreateAsync(string databasePath, int schemaVersion)
    {
        var migrations = SqliteSchema.Migrations
            .Where(migration => migration.Version <= schemaVersion)
            .ToArray();
        if (migrations.Length == 0
            || migrations[^1].Version != schemaVersion
            || schemaVersion > SqliteSchema.Migrations[^1].Version)
        {
            throw new ArgumentOutOfRangeException(
                nameof(schemaVersion),
                schemaVersion,
                "The fixture schema version must identify a supported migration.");
        }

        await using var connection = await OpenAsync(databasePath);
        await ExecuteAsync(
            connection,
            """
            CREATE TABLE schema_migrations (
                version INTEGER PRIMARY KEY,
                name TEXT NOT NULL,
                checksum TEXT NOT NULL,
                applied_utc TEXT NOT NULL
            );
            """);

        foreach (var migration in migrations)
        {
            var receipt = RequireFrozenMigration(migration);
            await ApplyMigrationAsync(connection, migration, receipt);
        }

        await InsertSentinelsAsync(connection, schemaVersion);
    }

    public static async Task AddNextMigrationCollisionAsync(
        string databasePath,
        int currentVersion)
    {
        var schemaObjectName = NextMigrationSchemaObject(currentVersion);
        await using var connection = await OpenAsync(databasePath);
        await ExecuteAsync(
            connection,
            currentVersion switch
            {
                5 => $"CREATE INDEX {schemaObjectName} ON audit_events(sequence);",
                13 => "ALTER TABLE agent_session_checkpoints "
                      + "ADD COLUMN workspace_id TEXT;",
                16 => "ALTER TABLE browser_profile_preference "
                      + "ADD COLUMN default_profile_id TEXT;",
                23 => "ALTER TABLE git_panel_preference "
                      + "ADD COLUMN settings_json TEXT;",
                // Migration 9 adds no schema object of its own — it rewrites a
                // row — so there is no name to collide with. A trigger that
                // refuses the write is the same obstruction by other means.
                8 => $"""
                    CREATE TRIGGER {schemaObjectName}
                    BEFORE UPDATE ON recent_session_retention
                    BEGIN
                        SELECT RAISE(ABORT, 'next migration collision');
                    END;
                    """,
                // Migration 25 rewrites the seeded Quick Terminal hotkey. Seed
                // one, then refuse the write.
                24 => $"""
                    INSERT INTO definitions(
                        kind, id, schema_version, revision, name, payload_json,
                        created_utc, updated_utc)
                    VALUES (
                        'quick-terminal-settings',
                        'builtin.quick-terminal.default',
                        2,
                        1,
                        'Quick Terminal',
                        '{QuickTerminalPayload}',
                        '2026-01-01T00:00:00.0000000+00:00',
                        '2026-01-01T00:00:00.0000000+00:00');
                    CREATE TRIGGER {schemaObjectName}
                    BEFORE UPDATE ON definitions
                    WHEN OLD.kind = 'quick-terminal-settings'
                    BEGIN
                        SELECT RAISE(ABORT, 'next migration collision');
                    END;
                    """,
                // Migration 26 denies trust for profiles with no receipt. Seed
                // that legacy payload, then refuse exactly its trust update.
                25 => $"""
                    INSERT INTO definitions(
                        kind, id, schema_version, revision, name, payload_json,
                        created_utc, updated_utc)
                    VALUES (
                        'mcp-server-profile',
                        'mcp.missing-trust',
                        2,
                        1,
                        'Unreviewed MCP',
                        '{LegacyMcpPayload}',
                        '2026-01-01T00:00:00.0000000+00:00',
                        '2026-01-01T00:00:00.0000000+00:00');
                    CREATE TRIGGER {schemaObjectName}
                    BEFORE UPDATE ON definitions
                    WHEN OLD.kind = 'mcp-server-profile'
                        AND json_type(OLD.payload_json, '$.isTrusted') IS NULL
                    BEGIN
                        SELECT RAISE(ABORT, 'next migration collision');
                    END;
                    """,
                _ => $"CREATE TABLE {schemaObjectName} "
                     + "(incompatible_column TEXT NOT NULL);",
            });
    }

    public static async Task RemoveNextMigrationCollisionAsync(
        string databasePath,
        int currentVersion)
    {
        var schemaObjectName = NextMigrationSchemaObject(currentVersion);
        await using var connection = await OpenAsync(databasePath);
        await ExecuteAsync(
            connection,
            currentVersion switch
            {
                5 => $"DROP INDEX {schemaObjectName};",
                13 => "ALTER TABLE agent_session_checkpoints DROP COLUMN workspace_id;",
                16 => "ALTER TABLE browser_profile_preference DROP COLUMN default_profile_id;",
                23 => "ALTER TABLE git_panel_preference DROP COLUMN settings_json;",
                8 or 24 or 25 => $"DROP TRIGGER {schemaObjectName};",
                _ => $"DROP TABLE {schemaObjectName};",
            });
    }

    public static async Task<SqliteConnection> OpenAsync(string databasePath)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
            ForeignKeys = true,
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    public static async Task<string> ScalarAsync(
        SqliteConnection connection,
        string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(
            await command.ExecuteScalarAsync(),
            CultureInfo.InvariantCulture)!;
    }

    private static async Task ApplyMigrationAsync(
        SqliteConnection connection,
        SqliteMigration migration,
        FrozenMigrationReceipt receipt)
    {
        await using var transaction = connection.BeginTransaction();
        await using (var schema = connection.CreateCommand())
        {
            schema.Transaction = transaction;
            schema.CommandText = migration.Sql;
            await schema.ExecuteNonQueryAsync();
        }

        await using (var record = connection.CreateCommand())
        {
            record.Transaction = transaction;
            record.CommandText = """
                INSERT INTO schema_migrations(version, name, checksum, applied_utc)
                VALUES ($version, $name, $checksum, $appliedUtc);
                """;
            record.Parameters.AddWithValue("$version", migration.Version);
            record.Parameters.AddWithValue("$name", receipt.Name);
            record.Parameters.AddWithValue("$checksum", receipt.Checksum);
            record.Parameters.AddWithValue(
                "$appliedUtc",
                ReferenceTime.ToString("O", CultureInfo.InvariantCulture));
            await record.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
    }

    private static async Task InsertSentinelsAsync(
        SqliteConnection connection,
        int schemaVersion)
    {
        await using var transaction = connection.BeginTransaction();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO definitions(
                kind, id, schema_version, revision, name, payload_json,
                created_utc, updated_utc)
            VALUES (
                'layout', $definitionId, 1, 1, $definitionName, $definitionPayload,
                $timestamp, $timestamp);

            UPDATE app_lifecycle
            SET clean_shutdown = 0,
                current_run_id = $interruptedRunId,
                started_utc = $timestamp,
                last_clean_utc = NULL
            WHERE singleton_id = 1;

            INSERT INTO runtime_snapshots(
                run_id, snapshot_key, schema_version, payload_json, updated_utc)
            VALUES
                ($interruptedRunId, $interruptedSnapshotKey, 1,
                    $recoveryPayload, $timestamp),
                ($otherRunId, 'desktop.other-window', 1,
                    $recoveryPayload, $timestamp);

            INSERT INTO audit_events(
                event_id, correlation_id, actor_kind, actor_id, action,
                target_kind, target_id, outcome, details_json, occurred_utc)
            VALUES (
                $auditEventId, 'correlation-existing', 'System', 'system-existing',
                'fixture.created', NULL, NULL, 'Succeeded',
                '{"schemaVersion":1,"kind":"none"}', $timestamp);
            """;
        command.Parameters.AddWithValue("$definitionId", DefinitionId);
        command.Parameters.AddWithValue("$definitionName", DefinitionName);
        command.Parameters.AddWithValue("$definitionPayload", DefinitionPayload);
        command.Parameters.AddWithValue("$interruptedRunId", InterruptedRunId);
        command.Parameters.AddWithValue("$interruptedSnapshotKey", InterruptedSnapshotKey);
        command.Parameters.AddWithValue("$otherRunId", OtherRunId);
        command.Parameters.AddWithValue("$recoveryPayload", RecoveryPayload);
        command.Parameters.AddWithValue("$auditEventId", AuditEventId);
        command.Parameters.AddWithValue(
            "$timestamp",
            ReferenceTime.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();

        if (schemaVersion >= 2)
        {
            command.Parameters.Clear();
            command.CommandText = """
                INSERT INTO recent_sessions(
                    session_id, definition_kind, definition_id, panel_kind, title,
                    started_utc, ended_utc, outcome)
                VALUES (
                    $sessionId, 'layout', $definitionId, 'Terminal',
                    'Existing session', $timestamp, NULL, 'Active');
                """;
            command.Parameters.AddWithValue("$sessionId", RecentSessionId);
            command.Parameters.AddWithValue("$definitionId", DefinitionId);
            command.Parameters.AddWithValue(
                "$timestamp",
                ReferenceTime.ToString("O", CultureInfo.InvariantCulture));
            await command.ExecuteNonQueryAsync();
        }

        if (schemaVersion >= 4)
        {
            command.Parameters.Clear();
            command.CommandText = """
                UPDATE onboarding_progress
                SET completed_version = 1
                WHERE singleton_id = 1;
                """;
            await command.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
    }

    private static async Task ExecuteAsync(SqliteConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static FrozenMigrationReceipt RequireFrozenMigration(SqliteMigration migration)
    {
        var checksum = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(migration.Sql)));
        if (!FrozenMigrations.TryGetValue(migration.Version, out var receipt)
            || !string.Equals(checksum, receipt.Checksum, StringComparison.Ordinal)
            || !string.Equals(migration.Name, receipt.Name, StringComparison.Ordinal)
            || migration.IsDestructive != receipt.IsDestructive)
        {
            throw new InvalidOperationException(
                $"Migration {migration.Version} no longer matches its released fixture receipt. "
                + $"Actual checksum: {checksum}. "
                + "Add a forward migration instead of editing a shipped schema.");
        }

        return receipt;
    }

    private static string NextMigrationSchemaObject(int currentVersion) =>
        currentVersion switch
        {
            1 => "recent_sessions",
            2 => "recent_session_retention",
            3 => "onboarding_progress",
            4 => "agent_action_audit_state",
            5 => "audit_events_agent_run_idx",
            6 => "session_restore_preference",
            7 => "file_preview_settings",
            8 => "session_history_opt_in_collision",
            9 => "terminal_multiplexing_preference",
            10 => "agent_session_checkpoints",
            11 => "agent_model_favorites",
            12 => "agent_policy_preference",
            13 => "agent_session_checkpoints_workspace_updated_idx",
            14 => "browser_profile_preference",
            15 => "git_panel_preference",
            16 => "default_profile_id",
            17 => "mcp_server_diagnostic_summary",
            18 => "agent_run_history_retention",
            19 => "definition_payload_migration_v20_guard",
            20 => "browser_history",
            21 => "agent_file_attachments",
            22 => "git_commit_draft",
            23 => "settings_json",
            24 => "quick_terminal_hotkey_migration_collision",
            25 => "mcp_legacy_trust_migration_collision",
            26 => "agent_auto_route_preference",
            27 => "cli_agent_profiles",
            _ => throw new ArgumentOutOfRangeException(
                nameof(currentVersion),
                currentVersion,
                "Only historical schemas with a later production migration are supported."),
        };

    private const string QuickTerminalPayload =
        """{"id":{"value":"builtin.quick-terminal.default"},"schemaVersion":2,"name":"Quick Terminal","hotkey":{"key":"GRAVE","modifiers":"Meta"},"monitorPolicy":"MainWindow","heightFraction":0.55,"opacity":0.82,"animateSlide":true,"animationDurationMilliseconds":180,"reduceMotion":false,"restoreLastSession":true,"hideOnFocusLoss":true,"isTranslucent":true,"restoreOnStart":true}""";

    private const string LegacyMcpPayload =
        """{"id":{"value":"mcp.missing-trust"},"schemaVersion":2,"name":"Unreviewed MCP","transport":{"$type":"stdio","executable":"example-mcp-server","arguments":[],"workingDirectory":null,"environment":{}},"enabledTools":[],"isEnabled":false}""";

    private sealed record FrozenMigrationReceipt(
        string Name,
        string Checksum,
        bool IsDestructive);
}
