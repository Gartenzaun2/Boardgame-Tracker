using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using BoardgameTracker.Application.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Persistence.SQLite;

/// <summary>Adds pause tracking to the supported local schema without rewriting the existing rows.</summary>
public sealed class GameSessionPauseSchemaUpgrade(ILogger<GameSessionPauseSchemaUpgrade> logger) : IDatabaseInitializationStep {
    private const string PauseStartColumn = """
        "PausedAt" TEXT NULL
        """;
    private const string PauseDurationColumn = """
        "PausedDuration" INTEGER NOT NULL DEFAULT 0
        """;

    public async Task ExecuteAsync(BoardgameTrackerDbContext dbContext, CancellationToken cancellationToken = default) {
        bool openedHere = dbContext.Database.GetDbConnection().State != ConnectionState.Open;
        if (openedHere)
            await dbContext.Database.OpenConnectionAsync(cancellationToken);
        try {
            if (dbContext.Database.GetDbConnection() is not SqliteConnection connection)
                throw Refused("The upgrade requires SQLite.");

            string script = dbContext.Database.GenerateCreateScript();
            string current = Shape(GetTableDdl(script, "GameSessions"));
            string legacy = Shape(GetTableDdl(script, "GameSessions")
                .Replace(PauseStartColumn + ",", "", StringComparison.Ordinal)
                .Replace(PauseDurationColumn + ",", "", StringComparison.Ordinal));

            string schema = Shape(await ReadTableDdlAsync(connection, null, "GameSessions", cancellationToken));
            if (schema == current)
                return;
            if (schema != legacy)
                throw Refused("The GameSessions table has an unsupported schema.");

            // Hold the writer lock from source validation through the schema change.
            using SqliteTransaction transaction = connection.BeginTransaction(deferred: false);
            schema = Shape(await ReadTableDdlAsync(connection, transaction, "GameSessions", cancellationToken));
            if (schema == current)
                return;
            if (schema != legacy)
                throw Refused("The GameSessions schema changed while acquiring the write lock.");
            foreach (string table in new[] { "ManualGames", "ManualGameSessions", "ManualGameSessionPlayers" }) {
                string ddl = await ReadTableDdlAsync(connection, transaction, table, cancellationToken);
                if (Shape(ddl) != Shape(GetTableDdl(script, table)))
                    throw Refused("The database must already use the current ManualGames schema.");
            }

            await CheckIntegrityAsync(connection, transaction, cancellationToken);
            string preserved = await FingerprintAsync(connection, transaction, true, cancellationToken);
            string completeBefore = await FingerprintAsync(connection, transaction, false, cancellationToken);
            string backupPath = await BackupAsync(connection, completeBefore, cancellationToken);

            await ExecuteAsync(connection, transaction, "ALTER TABLE GameSessions ADD COLUMN " + PauseStartColumn, cancellationToken);
            await ExecuteAsync(connection, transaction, "ALTER TABLE GameSessions ADD COLUMN " + PauseDurationColumn, cancellationToken);

            if (Shape(await ReadTableDdlAsync(connection, transaction, "GameSessions", cancellationToken)) != current)
                throw Refused("The upgraded table does not match the EF model.");
            await CheckIntegrityAsync(connection, transaction, cancellationToken);
            if (preserved != await FingerprintAsync(connection, transaction, true, cancellationToken))
                throw Refused("An existing row or database object changed; the transaction will roll back.");

            await transaction.CommitAsync(cancellationToken);
            logger.LogInformation("Added GameSession pause tracking. Verified backup: {BackupFile}", Path.GetFileName(backupPath));
        }
        finally {
            if (openedHere)
                await dbContext.Database.CloseConnectionAsync();
        }
    }

    private static string GetTableDdl(string script, string table) {
        string ddl = Regex.Match(script, "CREATE TABLE \"" + table + "\"[\\s\\S]*?;").Value;
        return ddl.Length > 0 ? ddl : throw Refused("Could not obtain the table definition from EF.");
    }

    private static async Task<string> ReadTableDdlAsync(SqliteConnection connection, SqliteTransaction? transaction,
        string table, CancellationToken token) {
        using SqliteCommand command = Command(connection, transaction, "SELECT sql FROM sqlite_schema WHERE type = 'table' AND name = $table");
        command.Parameters.AddWithValue("$table", table);
        return (string?)await command.ExecuteScalarAsync(token) ?? throw Refused("A required table is missing.");
    }

    private static string Shape(string sql) {
        // EF can reorder columns. Compare every full column/constraint clause, not just column names.
        // Accepted DDL contains no quoted string literals; spelling and all CHECK/FK clauses must match.
        string body = sql[(sql.IndexOf('(') + 1)..sql.LastIndexOf(')')];
        List<string> clauses = [];
        int depth = 0;
        int start = 0;
        for (int index = 0; index < body.Length; index++) {
            if (body[index] == '(')
                depth++;
            if (body[index] == ')')
                depth--;
            if (body[index] == ',' && depth == 0) {
                clauses.Add(body[start..index]);
                start = index + 1;
            }
        }
        clauses.Add(body[start..]);
        string suffix = sql[(sql.LastIndexOf(')') + 1)..];
        return string.Join("|", clauses.Select(clause => Regex.Replace(clause, "[\\s\"]", string.Empty).ToUpperInvariant()).Order(StringComparer.Ordinal)) + suffix.Trim().TrimEnd(';');
    }

    private static async Task<string> BackupAsync(SqliteConnection connection, string expected, CancellationToken token) {
        string sourcePath = connection.DataSource;
        if (!Path.IsPathFullyQualified(sourcePath) || !File.Exists(sourcePath))
            throw Refused("A persistent database file is required for a durable backup.");
        string backupPath = sourcePath + ".before-pause-0.25.0.0-" + Guid.NewGuid().ToString("N") + ".db";
        using (FileStream reserved = new(backupPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        SqliteConnectionStringBuilder sourceOptions = new(connection.ConnectionString) { Mode = SqliteOpenMode.ReadOnly, Pooling = false };
        SqliteConnectionStringBuilder backupOptions = new() { DataSource = backupPath, Pooling = false, ForeignKeys = true };
        // Use a separate read connection: backing up the connection holding a write transaction can deadlock.
        await using (SqliteConnection source = new(sourceOptions.ConnectionString)) {
            await source.OpenAsync(token);
            await using SqliteConnection destination = new(backupOptions.ConnectionString);
            await destination.OpenAsync(token);
            token.ThrowIfCancellationRequested();
            source.BackupDatabase(destination);
        }
        // Reopen the standalone backup, so verification does not rely on the writer's connection/cache.
        backupOptions.Mode = SqliteOpenMode.ReadOnly;
        await using SqliteConnection verified = new(backupOptions.ConnectionString);
        SqliteNameCollationInterceptor.Register(verified);
        await verified.OpenAsync(token);
        await CheckIntegrityAsync(verified, null, token);
        if (expected != await FingerprintAsync(verified, null, false, token))
            throw Refused("The database backup does not reproduce the complete source.");
        return backupPath;
    }

    private static async Task CheckIntegrityAsync(SqliteConnection connection, SqliteTransaction? transaction, CancellationToken token) {
        using SqliteCommand foreignKeys = Command(connection, transaction, "PRAGMA foreign_keys");
        if (Convert.ToInt64(await foreignKeys.ExecuteScalarAsync(token)) != 1)
            throw Refused("Foreign key enforcement must remain enabled.");
        using SqliteCommand integrity = Command(connection, transaction, "PRAGMA integrity_check");
        using (SqliteDataReader reader = await integrity.ExecuteReaderAsync(token)) {
            if (!await reader.ReadAsync(token) || reader.GetString(0) != "ok" || await reader.ReadAsync(token))
                throw Refused("SQLite integrity_check failed.");
        }
        using SqliteCommand references = Command(connection, transaction, "PRAGMA foreign_key_check");
        using SqliteDataReader violations = await references.ExecuteReaderAsync(token);
        if (await violations.ReadAsync(token))
            throw Refused("SQLite foreign_key_check failed.");
    }

    private static async Task<string> FingerprintAsync(SqliteConnection connection, SqliteTransaction? transaction, bool excludePause, CancellationToken token) {
        List<(string Type, string Name, string Table, string? Sql)> objects = await ReadObjectsAsync(connection, transaction, token);
        var schema = objects.Select(item => excludePause && item.Type == "table" && item.Name == "GameSessions"
            ? (item.Type, item.Name, item.Table, Sql: (string?)null)
            : item);
        List<string> state = schema.Select(item => JsonSerializer.Serialize(item, new JsonSerializerOptions { IncludeFields = true })).ToList();
        foreach (var table in objects.Where(item => item.Type == "table" && !item.Name.StartsWith("sqlite_", StringComparison.Ordinal))) {
            string columns = excludePause && table.Name == "GameSessions"
                ? "Id, GameId, GroupId, Status, StartedAt, EndedAt, ModifiedAt" : "*";
            using SqliteCommand command = Command(connection, transaction, "SELECT " + columns + " FROM " + Quote(table.Name));
            using SqliteDataReader reader = await command.ExecuteReaderAsync(token);
            List<string> rows = [];
            while (await reader.ReadAsync(token)) {
                object[] values = Enumerable.Range(0, reader.FieldCount).Select(reader.GetValue).ToArray();
                // Storage types and row multiplicity matter; a count alone cannot prove data preservation.
                byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(values.Select(value => new { Type = value.GetType().Name, Value = value }));
                rows.Add(Convert.ToHexString(SHA256.HashData(bytes)));
            }
            rows.Sort(StringComparer.Ordinal);
            state.Add(table.Name + ":" + string.Join(";", rows));
        }
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state)));
    }

    private static async Task<List<(string Type, string Name, string Table, string? Sql)>> ReadObjectsAsync(SqliteConnection connection, SqliteTransaction? transaction, CancellationToken token) {
        using SqliteCommand command = Command(connection, transaction, "SELECT type,name,tbl_name,sql FROM sqlite_schema ORDER BY type,name");
        using SqliteDataReader reader = await command.ExecuteReaderAsync(token);
        List<(string, string, string, string?)> objects = [];
        while (await reader.ReadAsync(token))
            objects.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3)));
        return objects;
    }

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql)
        => new(sql, connection, transaction);

    private static async Task ExecuteAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, CancellationToken token) {
        using SqliteCommand command = Command(connection, transaction, sql);
        await command.ExecuteNonQueryAsync(token);
    }

    private static string Quote(string identifier)
        => "\"" + identifier.Replace("\"", "\"\"") + "\"";
    private static InvalidOperationException Refused(string reason)
        => new("GameSession pause schema upgrade refused: " + reason);
}
