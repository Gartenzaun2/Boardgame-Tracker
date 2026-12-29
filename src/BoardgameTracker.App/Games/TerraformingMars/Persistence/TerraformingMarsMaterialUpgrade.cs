using System.Text.RegularExpressions;
using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.TerraformingMars;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.App.Games.TerraformingMars.Persistence;

/// <summary>Temporarily upgrades the shared material table before any reference data is seeded.</summary>
/// <remarks>
/// EnsureCreated has already created a fresh schema or left an existing database untouched.
/// SQLite's immediate transaction holds the writer lock from recognition through backup and
/// verification. Disposing it on any failure rolls back both DDL and data changes.
/// </remarks>
public sealed class TerraformingMarsMaterialUpgrade : IDatabaseInitializationStep {
    public async Task ExecuteAsync(BoardgameTrackerDbContext dbContext, CancellationToken cancellationToken = default) {
        string[] current = Statements(dbContext.Database.GenerateCreateScript());
        string[] module = current.Where(IsModuleStatement).ToArray();
        if (module.Count(sql => sql.StartsWith("CREATE TABLE", StringComparison.Ordinal)) != 5)
            throw new InvalidOperationException("Unexpected Terraforming Mars model.");

        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        SqliteConnection connection = (SqliteConnection)dbContext.Database.GetDbConnection();
        SqliteTransaction writer = (SqliteTransaction)transaction.GetDbTransaction();
        HashSet<string> actual = await ReadSchemaAsync(connection, writer, cancellationToken);
        if (actual.SetEquals(current.Select(Normalize))) {
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        IEnumerable<string> legacy = current.Except(module).Concat(Statements(LegacyModule));
        if (!actual.SetEquals(legacy.Select(Normalize)))
            throw new InvalidOperationException("Unsupported or incomplete SQLite schema.");

        await CheckIntegrityAsync(connection, writer, cancellationToken);
        await VerifyMaterialsAsync(connection, writer, cancellationToken);
        await CreateVerifiedBackupAsync(connection, writer, actual, cancellationToken);

        // Renaming the parent also redirects its generation FK. Keep all old children until
        // their replacements have been populated, then drop them before their parents.
        await dbContext.Database.ExecuteSqlRawAsync("""
            ALTER TABLE TerraformingMarsGameSessions RENAME TO OldMarsSessions;
            ALTER TABLE TerraformingMarsGameSessionPlayers RENAME TO OldMarsPlayers;
            ALTER TABLE TerraformingMarsGenerations RENAME TO OldMarsGenerations;
            """, cancellationToken);
        foreach (string statement in module)
            await dbContext.Database.ExecuteSqlRawAsync(statement, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("""
            INSERT INTO TerraformingMarsPlans (Id, UserName, IsArchived)
                SELECT Id, UserName, IsArchived FROM TerraformingMarsMaterials WHERE Kind = 0;
            INSERT INTO TerraformingMarsCorporations (Id, UserName, IsArchived)
                SELECT Id, UserName, IsArchived FROM TerraformingMarsMaterials WHERE Kind = 1;
            INSERT INTO TerraformingMarsGameSessions (GameSessionId, PlanId, CaptureCorporations, CaptureGenerations, Drafting, Revision, LockedUntil)
                SELECT GameSessionId, PlanId, CaptureCorporations, CaptureGenerations, Drafting, Revision, LockedUntil FROM OldMarsSessions;
            INSERT INTO TerraformingMarsGameSessionPlayers (GameSessionId, PlayerId, CorporationId, Points)
                SELECT GameSessionId, PlayerId, CorporationId, Points FROM OldMarsPlayers;
            INSERT INTO TerraformingMarsGenerations (GameSessionId, Number, Duration)
                SELECT GameSessionId, Number, Duration FROM OldMarsGenerations;
            DROP TABLE OldMarsGenerations;
            DROP TABLE OldMarsPlayers;
            DROP TABLE OldMarsSessions;
            DROP TABLE TerraformingMarsMaterials;
            """, cancellationToken);

        HashSet<string> upgraded = await ReadSchemaAsync(connection, writer, cancellationToken);
        if (!upgraded.SetEquals(current.Select(Normalize)))
            throw new InvalidOperationException("Unexpected schema after the material upgrade.");
        await CheckIntegrityAsync(connection, writer, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static string[] Statements(string script)
        => script.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static bool IsModuleStatement(string sql)
        => sql.StartsWith("CREATE TABLE \"TerraformingMars", StringComparison.Ordinal)
            || sql.Contains(" ON \"TerraformingMars", StringComparison.Ordinal);

    private static async Task<HashSet<string>> ReadSchemaAsync(SqliteConnection connection, SqliteTransaction? transaction, CancellationToken token) {
        using SqliteCommand command = new("SELECT sql FROM sqlite_schema WHERE name NOT GLOB 'sqlite_*' AND sql IS NOT NULL", connection, transaction);
        using SqliteDataReader reader = await command.ExecuteReaderAsync(token);
        HashSet<string> schema = [];
        while (await reader.ReadAsync(token))
            schema.Add(Normalize(reader.GetString(0)));
        return schema;
    }

    private static string Normalize(string sql) {
        string statement = Regex.Replace(sql.Trim(), @"\s+", " ");
        if (!statement.StartsWith("CREATE TABLE ", StringComparison.Ordinal))
            return statement;

        // Older installations appended AdministrationDuration with ALTER TABLE. Compare whole
        // column and constraint definitions, allowing their order to differ. Commas inside a
        // composite key or CHECK expression must stay in the same clause.
        int start = statement.IndexOf('(') + 1;
        int end = statement.LastIndexOf(')');
        if (start == 0 || end < start)
            throw new InvalidOperationException("Unsupported SQLite table definition.");
        string prefix = statement[..start];
        List<string> clauses = [];
        int depth = 0;
        for (int index = start; index < end; index++) {
            switch (statement[index]) {
                case '(':
                    depth++;
                    break;
                case ')':
                    depth--;
                    break;
                case ',' when depth == 0:
                    clauses.Add(statement[start..index].Trim());
                    start = index + 1;
                    break;
            }
        }
        clauses.Add(statement[start..end].Trim());
        return prefix + string.Join(", ", clauses.Order(StringComparer.Ordinal)) + statement[end..];
    }

    /// <summary>Rejects unmapped kinds and noncanonical keys before splitting rows by kind.</summary>
    private static async Task VerifyMaterialsAsync(SqliteConnection connection, SqliteTransaction writer, CancellationToken token) {
        using SqliteCommand command = new("SELECT Kind, Id, UserName, IsArchived FROM TerraformingMarsMaterials", connection, writer);
        using SqliteDataReader reader = await command.ExecuteReaderAsync(token);
        while (await reader.ReadAsync(token)) {
            string key = reader.GetString(1);
            string? name = reader.IsDBNull(2) ? null : reader.GetString(2);
            if (reader.GetValue(0) is not (0L or 1L) || reader.GetValue(3) is not (0L or 1L))
                throw new InvalidOperationException("Unsupported material kind or archive status.");

            if (Guid.TryParse(key, out Guid id)) {
                if (id == Guid.Empty || id.ToString("D") != key || !TerraformingMarsMaterialRules.IsValidName(name))
                    throw new InvalidOperationException("Invalid user material.");
            } else if (name != null || reader.GetBoolean(3) || !TerraformingMarsMaterialRules.IsCatalogKey(key)) {
                throw new InvalidOperationException("Invalid catalog material.");
            }
        }
    }

    private static async Task CheckIntegrityAsync(SqliteConnection connection, SqliteTransaction? transaction, CancellationToken token) {
        using SqliteCommand foreignKeys = new("PRAGMA foreign_keys", connection, transaction);
        using SqliteCommand integrity = new("PRAGMA integrity_check", connection, transaction);
        using SqliteCommand references = new("PRAGMA foreign_key_check", connection, transaction);
        if (await foreignKeys.ExecuteScalarAsync(token) is not 1L || await integrity.ExecuteScalarAsync(token) is not "ok"
            || await references.ExecuteScalarAsync(token) != null)
            throw new InvalidOperationException("SQLite integrity or foreign key check failed.");
    }

    private static async Task CreateVerifiedBackupAsync(SqliteConnection connection, SqliteTransaction writer, HashSet<string> schema, CancellationToken token) {
        string path = connection.DataSource;
        if (!Path.IsPathFullyQualified(path) || !File.Exists(path))
            throw new InvalidOperationException("The material upgrade requires a durable SQLite backup.");

        string backupPath = $"{path}.before-tfm-0.28.9.4-{Guid.NewGuid():N}.db";
        using (FileStream reserved = new(backupPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        SqliteConnectionStringBuilder sourceOptions = new(connection.ConnectionString) { Mode = SqliteOpenMode.ReadOnly, Pooling = false };
        SqliteConnectionStringBuilder backupOptions = new() { DataSource = backupPath, Pooling = false, ForeignKeys = true };

        // Backing up the writer itself can block. A second connection reads the stable committed
        // snapshot including the WAL. Close both handles before reopening the backup read-only.
        await using (SqliteConnection source = new(sourceOptions.ConnectionString)) {
            await source.OpenAsync(token);
            await using SqliteConnection backup = new(backupOptions.ConnectionString);
            await backup.OpenAsync(token);
            source.BackupDatabase(backup);
        }

        backupOptions.Mode = SqliteOpenMode.ReadOnly;
        await using SqliteConnection verified = new(backupOptions.ConnectionString);
        SqliteNameCollationInterceptor.Register(verified);
        await verified.OpenAsync(token);
        await CheckIntegrityAsync(verified, null, token);
        if (!schema.SetEquals(await ReadSchemaAsync(verified, null, token)))
            throw new InvalidOperationException("The backup schema differs from the original.");

        // All supported tables have rowids. Compare in storage order with bounded memory,
        // including unrelated games and the original SQLite value types.
        foreach (string table in schema.Where(sql => sql.StartsWith("CREATE TABLE ", StringComparison.Ordinal))) {
            string sql = $"SELECT rowid, * FROM \"{table.Split('"')[1]}\" ORDER BY rowid";
            using SqliteCommand original = new(sql, connection, writer);
            using SqliteCommand copy = new(sql, verified);
            using SqliteDataReader expected = await original.ExecuteReaderAsync(token);
            using SqliteDataReader actual = await copy.ExecuteReaderAsync(token);
            while (await expected.ReadAsync(token)) {
                if (!await actual.ReadAsync(token))
                    throw new InvalidOperationException("A row is missing from the SQLite backup.");
                for (int index = 0; index < expected.FieldCount; index++) {
                    if (!Equals(expected.GetValue(index), actual.GetValue(index)))
                        throw new InvalidOperationException("A SQLite backup value differs from the original.");
                }
            }
            if (await actual.ReadAsync(token))
                throw new InvalidOperationException("The SQLite backup contains unexpected rows.");
        }
    }

    // Frozen module DDL from the last shared-table model. Other tables and indexes must
    // match the host model, so a partially applied or unknown upgrade cannot be guessed.
    private const string LegacyModule = """
        CREATE TABLE "TerraformingMarsMaterials" (
            "Kind" INTEGER NOT NULL,
            "Id" TEXT NOT NULL,
            "UserName" TEXT NULL,
            "IsArchived" INTEGER NOT NULL,
            CONSTRAINT "PK_TerraformingMarsMaterials" PRIMARY KEY ("Kind", "Id")
        );

        CREATE TABLE "TerraformingMarsGameSessions" (
            "GameSessionId" TEXT NOT NULL CONSTRAINT "PK_TerraformingMarsGameSessions" PRIMARY KEY,
            "PlanKind" INTEGER NOT NULL,
            "PlanId" TEXT NULL,
            "CaptureCorporations" INTEGER NULL,
            "CaptureGenerations" INTEGER NULL,
            "Drafting" INTEGER NULL,
            "Revision" INTEGER NOT NULL,
            "LockedUntil" TEXT NULL,
            CONSTRAINT "CK_PlanKind" CHECK (PlanKind = 0),
            CONSTRAINT "FK_TerraformingMarsGameSessions_GameSessions_GameSessionId" FOREIGN KEY ("GameSessionId") REFERENCES "GameSessions" ("Id") ON DELETE CASCADE,
            CONSTRAINT "FK_TerraformingMarsGameSessions_TerraformingMarsMaterials_PlanKind_PlanId" FOREIGN KEY ("PlanKind", "PlanId") REFERENCES "TerraformingMarsMaterials" ("Kind", "Id") ON DELETE RESTRICT
        );

        CREATE TABLE "TerraformingMarsGameSessionPlayers" (
            "GameSessionId" TEXT NOT NULL,
            "PlayerId" TEXT NOT NULL,
            "CorporationKind" INTEGER NOT NULL,
            "CorporationId" TEXT NULL,
            "Points" INTEGER NULL,
            CONSTRAINT "PK_TerraformingMarsGameSessionPlayers" PRIMARY KEY ("GameSessionId", "PlayerId"),
            CONSTRAINT "CK_CorporationKind" CHECK (CorporationKind = 1),
            CONSTRAINT "FK_TerraformingMarsGameSessionPlayers_GameSessionPlayers_GameSessionId_PlayerId" FOREIGN KEY ("GameSessionId", "PlayerId") REFERENCES "GameSessionPlayers" ("GameSessionId", "PlayerId") ON DELETE CASCADE,
            CONSTRAINT "FK_TerraformingMarsGameSessionPlayers_TerraformingMarsGameSessions_GameSessionId" FOREIGN KEY ("GameSessionId") REFERENCES "TerraformingMarsGameSessions" ("GameSessionId") ON DELETE CASCADE,
            CONSTRAINT "FK_TerraformingMarsGameSessionPlayers_TerraformingMarsMaterials_CorporationKind_CorporationId" FOREIGN KEY ("CorporationKind", "CorporationId") REFERENCES "TerraformingMarsMaterials" ("Kind", "Id") ON DELETE RESTRICT
        );

        CREATE TABLE "TerraformingMarsGenerations" (
            "GameSessionId" TEXT NOT NULL,
            "Number" INTEGER NOT NULL,
            "Duration" INTEGER NOT NULL,
            CONSTRAINT "PK_TerraformingMarsGenerations" PRIMARY KEY ("GameSessionId", "Number"),
            CONSTRAINT "CK_Generation" CHECK (Number > 0 AND Duration >= 0),
            CONSTRAINT "FK_TerraformingMarsGenerations_TerraformingMarsGameSessions_GameSessionId" FOREIGN KEY ("GameSessionId") REFERENCES "TerraformingMarsGameSessions" ("GameSessionId") ON DELETE CASCADE
        );

        CREATE INDEX "IX_TerraformingMarsGameSessionPlayers_CorporationKind_CorporationId" ON "TerraformingMarsGameSessionPlayers" ("CorporationKind", "CorporationId");

        CREATE INDEX "IX_TerraformingMarsGameSessions_PlanKind_PlanId" ON "TerraformingMarsGameSessions" ("PlanKind", "PlanId");
        """;
}
