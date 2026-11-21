using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.Application.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Persistence;

/// <summary>
/// Replaces only the known, empty pre-enum ManualGames tables. SQLite-specific DDL and
/// backups stay at the host boundary; no historical results or other games are converted.
/// </summary>
public sealed class ManualGamesSchemaUpgrade(ILogger<ManualGamesSchemaUpgrade> logger) : IDatabaseInitializationStep {
    private static readonly string[] TableNames = ["ManualGames", "ManualGameSessions", "ManualGameSessionPlayers"];

    // This is the persisted pre-0.24 model, not a legacy transfer contract.
    private const string LegacyGames = """
        CREATE TABLE "ManualGames" (
            "GameId" TEXT NOT NULL CONSTRAINT "PK_ManualGames" PRIMARY KEY,
            "CapturePoints" INTEGER NOT NULL,
            "AllowNegativePoints" INTEGER NOT NULL,
            "CaptureWinner" INTEGER NOT NULL,
            "CapturePlacements" INTEGER NOT NULL,
            "AllowTies" INTEGER NOT NULL,
            "ResultFromPoints" INTEGER NOT NULL,
            "PointsDirection" INTEGER NULL,
            "CapturePlayerOrder" INTEGER NOT NULL,
            "CapturePlayerColors" INTEGER NOT NULL,
            CONSTRAINT "CK_ManualGames_NegativePoints" CHECK (NOT AllowNegativePoints OR CapturePoints),
            CONSTRAINT "CK_ManualGames_Placements" CHECK (NOT CapturePlacements OR CaptureWinner),
            CONSTRAINT "CK_ManualGames_Ties" CHECK (NOT AllowTies OR CaptureWinner),
            CONSTRAINT "CK_ManualGames_Automatic" CHECK (NOT ResultFromPoints OR (CapturePoints AND CaptureWinner)),
            CONSTRAINT "CK_ManualGames_Direction" CHECK ((ResultFromPoints = 0 AND PointsDirection IS NULL) OR (ResultFromPoints = 1 AND PointsDirection IS NOT NULL AND PointsDirection IN (1, 2))),
            CONSTRAINT "FK_ManualGames_Games_GameId" FOREIGN KEY ("GameId") REFERENCES "Games" ("Id") ON DELETE CASCADE
        );
        """;
    private const string LegacySessions = """
        CREATE TABLE "ManualGameSessions" (
            "GameSessionId" TEXT NOT NULL CONSTRAINT "PK_ManualGameSessions" PRIMARY KEY,
            "ScoringRulesSnapshot_CapturePoints" INTEGER NOT NULL,
            "ScoringRulesSnapshot_AllowNegativePoints" INTEGER NOT NULL,
            "ScoringRulesSnapshot_CaptureWinner" INTEGER NOT NULL,
            "ScoringRulesSnapshot_CapturePlacements" INTEGER NOT NULL,
            "ScoringRulesSnapshot_AllowTies" INTEGER NOT NULL,
            "ScoringRulesSnapshot_ResultFromPoints" INTEGER NOT NULL,
            "ScoringRulesSnapshot_PointsDirection" INTEGER NULL,
            CONSTRAINT "FK_ManualGameSessions_GameSessions_GameSessionId" FOREIGN KEY ("GameSessionId") REFERENCES "GameSessions" ("Id") ON DELETE CASCADE
        );
        """;

    public async Task ExecuteAsync(BoardgameTrackerDbContext dbContext, CancellationToken cancellationToken = default) {
        bool openedHere = dbContext.Database.GetDbConnection().State != System.Data.ConnectionState.Open;
        if (openedHere)
            await dbContext.Database.OpenConnectionAsync(cancellationToken);
        try {
            if (dbContext.Database.GetDbConnection() is not SqliteConnection connection)
                throw Refused("The upgrade requires SQLite.");
            Dictionary<string, string> current = CurrentTables(dbContext.Database.GenerateCreateScript());
            Dictionary<string, string> actual = await ReadTablesAsync(connection, null, cancellationToken);
            if (Matches(actual, current)) {
                await RequireKnownDependenciesAsync(connection, null, cancellationToken);
                return;
            }
            Dictionary<string, string> legacy = new(current) { ["ManualGames"] = LegacyGames, ["ManualGameSessions"] = LegacySessions };
            if (!Matches(actual, legacy))
                throw Refused("Unknown or mixed ManualGames schema.");

            // BEGIN IMMEDIATE excludes writers before checking emptiness and taking the backup.
            // No DDL or DML runs until the complete old database has a verified durable copy.
            using SqliteTransaction transaction = connection.BeginTransaction(deferred: false);
            if (!Matches(await ReadTablesAsync(connection, transaction, cancellationToken), legacy))
                throw Refused("The schema changed while acquiring the write lock.");
            await RequireEmptyAsync(connection, transaction, cancellationToken);
            await RequireKnownDependenciesAsync(connection, transaction, cancellationToken);
            await CheckIntegrityAsync(connection, transaction, cancellationToken);
            string protectedBefore = await FingerprintAsync(connection, transaction, true, cancellationToken);
            string completeBefore = await FingerprintAsync(connection, transaction, false, cancellationToken);
            string backupPath = await BackupAsync(connection, completeBefore, cancellationToken);

            // Children go first with foreign keys still enabled. All three tables were proven empty.
            foreach (string table in TableNames.Reverse())
                await ExecuteAsync(connection, transaction, "DROP TABLE " + Quote(table), cancellationToken);
            foreach (string table in TableNames)
                await ExecuteAsync(connection, transaction, current[table], cancellationToken);
            if (!Matches(await ReadTablesAsync(connection, transaction, cancellationToken), current))
                throw Refused("The new schema does not match the EF model.");
            await CheckIntegrityAsync(connection, transaction, cancellationToken);
            if (protectedBefore != await FingerprintAsync(connection, transaction, true, cancellationToken))
                throw Refused("Unrelated schema or data changed; the transaction will roll back.");
            await transaction.CommitAsync(cancellationToken);
            logger.LogInformation("Upgraded empty ManualGames tables; all other schema and data preserved. Verified backup: {BackupFile}", Path.GetFileName(backupPath));
        } finally {
            if (openedHere)
                await dbContext.Database.CloseConnectionAsync();
        }
    }

    private static Dictionary<string, string> CurrentTables(string script) {
        Dictionary<string, string> tables = new(StringComparer.Ordinal);
        foreach (Match match in Regex.Matches(script, "CREATE TABLE \"(ManualGames|ManualGameSessions|ManualGameSessionPlayers)\"[\\s\\S]*?;"))
            tables.Add(match.Groups[1].Value, match.Value);
        if (tables.Count != TableNames.Length)
            throw Refused("Cannot obtain the current ManualGames DDL from EF.");
        return tables;
    }

    private static async Task<Dictionary<string, string>> ReadTablesAsync(SqliteConnection connection, SqliteTransaction? transaction, CancellationToken token) {
        using SqliteCommand command = Command(connection, transaction, "SELECT name, sql FROM sqlite_schema WHERE type = 'table' AND name IN ('ManualGames','ManualGameSessions','ManualGameSessionPlayers')");
        using SqliteDataReader reader = await command.ExecuteReaderAsync(token);
        Dictionary<string, string> tables = new(StringComparer.Ordinal);
        while (await reader.ReadAsync(token))
            tables.Add(reader.GetString(0), reader.GetString(1));
        return tables;
    }

    private static bool Matches(Dictionary<string, string> actual, Dictionary<string, string> expected) =>
        actual.Count == expected.Count && expected.All(table => actual.TryGetValue(table.Key, out string? sql) && Shape(sql) == Shape(table.Value));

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

    private static async Task RequireEmptyAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken token) {
        foreach (string table in TableNames) {
            using SqliteCommand command = Command(connection, transaction, "SELECT EXISTS(SELECT 1 FROM " + Quote(table) + ")");
            if (Convert.ToInt64(await command.ExecuteScalarAsync(token)) != 0)
                throw Refused("ManualGames tables contain data; no automatic conversion is supported.");
        }
        // Include unconfigured manual Game rows and their general session/assignment references.
        using SqliteCommand games = Command(connection, transaction, "SELECT EXISTS(SELECT 1 FROM Games WHERE lower(substr(\"Key\",1,7)) = 'manual:')");
        if (Convert.ToInt64(await games.ExecuteScalarAsync(token)) != 0)
            throw Refused("Manual Game entries exist, even if their configuration is missing.");
    }

    private static async Task RequireKnownDependenciesAsync(SqliteConnection connection, SqliteTransaction? transaction, CancellationToken token) {
        List<(string Type, string Name, string Table, string? Sql)> objects = await ReadObjectsAsync(connection, transaction, token);
        foreach (var item in objects) {
            if (item.Type != "table" && item.Sql is not null && (TableNames.Contains(item.Table)
                || TableNames.Any(table => Regex.IsMatch(item.Sql, "\\b" + table + "\\b", RegexOptions.IgnoreCase))))
                throw Refused("An unexpected index, trigger or view depends on ManualGames.");
            if (item.Type != "table")
                continue;
            using SqliteCommand command = Command(connection, transaction, "PRAGMA foreign_key_list(" + Quote(item.Name) + ")");
            using SqliteDataReader reader = await command.ExecuteReaderAsync(token);
            while (await reader.ReadAsync(token)) {
                string target = reader.GetString(2);
                if (TableNames.Contains(target, StringComparer.OrdinalIgnoreCase)
                    && !(item.Name == "ManualGameSessionPlayers" && target == "ManualGameSessions"))
                    throw Refused("An unexpected foreign key depends on ManualGames.");
            }
        }
    }

    private static async Task<string> BackupAsync(SqliteConnection connection, string expected, CancellationToken token) {
        string sourcePath = connection.DataSource;
        if (!Path.IsPathFullyQualified(sourcePath) || !File.Exists(sourcePath))
            throw Refused("A persistent database file is required for a durable backup.");
        string backupPath = sourcePath + ".manualgames-before-0.24.1.1-" + Guid.NewGuid().ToString("N") + ".db";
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

    private static async Task<string> FingerprintAsync(SqliteConnection connection, SqliteTransaction? transaction, bool excludeManual, CancellationToken token) {
        List<(string Type, string Name, string Table, string? Sql)> objects = await ReadObjectsAsync(connection, transaction, token);
        if (excludeManual)
            objects = objects.Where(item => !TableNames.Contains(item.Table)).ToList();
        List<string> state = objects.Select(item => JsonSerializer.Serialize(item, new JsonSerializerOptions { IncludeFields = true })).ToList();
        foreach (var table in objects.Where(item => item.Type == "table" && !item.Name.StartsWith("sqlite_", StringComparison.Ordinal))) {
            using SqliteCommand command = Command(connection, transaction, "SELECT * FROM " + Quote(table.Name));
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

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql) => new(sql, connection, transaction);

    private static async Task ExecuteAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, CancellationToken token) {
        using SqliteCommand command = Command(connection, transaction, sql);
        await command.ExecuteNonQueryAsync(token);
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
    private static InvalidOperationException Refused(string reason) => new("ManualGames schema upgrade refused: " + reason);
}
