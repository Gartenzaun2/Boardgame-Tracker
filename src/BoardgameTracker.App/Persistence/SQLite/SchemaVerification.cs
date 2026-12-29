using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace BoardgameTracker.App.Persistence.SQLite;

/// <summary>Verifies SQLite schema transitions and their independent, restorable backups.</summary>
internal static class SchemaVerification {
    internal static string GetTableDdl(string script, string table) {
        string ddl = Regex.Match(script, "CREATE TABLE \"" + table + "\"[\\s\\S]*?;").Value;
        return ddl.Length > 0 ? ddl : throw Refused("Could not obtain the table definition from EF.");
    }

    internal static async Task<string> ReadTableDdlAsync(SqliteConnection connection, SqliteTransaction? transaction, string table, CancellationToken token) {
        using SqliteCommand command = Command(connection, transaction, "SELECT sql FROM sqlite_schema WHERE type = 'table' AND name = $table");
        command.Parameters.AddWithValue("$table", table);
        return (string?)await command.ExecuteScalarAsync(token) ?? throw Refused("A required table is missing.");
    }

    internal static string Shape(string sql) {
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

    internal static async Task<string> BackupAsync(SqliteConnection connection, string expected, string version, CancellationToken token) {
        string sourcePath = connection.DataSource;
        if (!Path.IsPathFullyQualified(sourcePath) || !File.Exists(sourcePath))
            throw Refused("A persistent database file is required for a durable backup.");
        string backupPath = sourcePath + ".before-" + version + "-" + Guid.NewGuid().ToString("N") + ".db";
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

    internal static async Task CheckIntegrityAsync(SqliteConnection connection, SqliteTransaction? transaction, CancellationToken token) {
        using SqliteCommand foreignKeys = Command(connection, transaction, "PRAGMA foreign_keys");
        if (Convert.ToInt64(await foreignKeys.ExecuteScalarAsync(token)) != 1)
            throw Refused("Foreign key enforcement must remain enabled.");
        using SqliteCommand integrity = Command(connection, transaction, "PRAGMA integrity_check");
        using (SqliteDataReader reader = await integrity.ExecuteReaderAsync(token)) {
            // A successful integrity check returns exactly one row containing "ok".
            if (!await reader.ReadAsync(token))
                throw Refused("SQLite integrity_check failed.");
            if (reader.GetString(0) != "ok")
                throw Refused("SQLite integrity_check failed.");
            if (await reader.ReadAsync(token))
                throw Refused("SQLite integrity_check failed.");
        }
        using SqliteCommand references = Command(connection, transaction, "PRAGMA foreign_key_check");
        using SqliteDataReader violations = await references.ExecuteReaderAsync(token);
        if (await violations.ReadAsync(token))
            throw Refused("SQLite foreign_key_check failed.");
    }

    internal static async Task<string> FingerprintAsync(SqliteConnection connection, SqliteTransaction? transaction, bool excludeAdministration, CancellationToken token, ISet<string>? addedTables = null) {
        List<(string Type, string Name, string Table, string? Sql)> objects = await ReadObjectsAsync(connection, transaction, token);
        if (addedTables != null)
            objects.RemoveAll(item => addedTables.Contains(item.Table));
        var schema = objects.Select(item => excludeAdministration && item.Type == "table" && item.Name == "GameSessions"
            ? (item.Type, item.Name, item.Table, Sql: (string?)null)
            : item);
        List<string> state = schema.Select(item => JsonSerializer.Serialize(item, new JsonSerializerOptions { IncludeFields = true })).ToList();
        foreach (var table in objects.Where(item => item.Type == "table" && !item.Name.StartsWith("sqlite_", StringComparison.Ordinal))) {
            string columns = excludeAdministration && table.Name == "GameSessions"
                ? "Id, GameId, GroupId, Status, StartedAt, EndedAt, ModifiedAt, PausedAt, PausedDuration" : "*";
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

    internal static async Task<List<(string Type, string Name, string Table, string? Sql)>> ReadObjectsAsync(SqliteConnection connection, SqliteTransaction? transaction, CancellationToken token) {
        using SqliteCommand command = Command(connection, transaction, "SELECT type,name,tbl_name,sql FROM sqlite_schema ORDER BY type,name");
        using SqliteDataReader reader = await command.ExecuteReaderAsync(token);
        List<(string, string, string, string?)> objects = [];
        while (await reader.ReadAsync(token))
            objects.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3)));
        return objects;
    }

    internal static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql)
        => new(sql, connection, transaction);

    internal static async Task ExecuteAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, CancellationToken token) {
        using SqliteCommand command = Command(connection, transaction, sql);
        await command.ExecuteNonQueryAsync(token);
    }

    internal static string Quote(string identifier)
        => "\"" + identifier.Replace("\"", "\"\"") + "\"";

    internal static InvalidOperationException Refused(string reason)
        => new("SQLite schema upgrade refused: " + reason);
}
