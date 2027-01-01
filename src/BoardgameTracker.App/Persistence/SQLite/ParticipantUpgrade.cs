using System.Text.RegularExpressions;
using BoardgameTracker.Application.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.App.Persistence.SQLite;

/// <summary>Temporarily upgrades participant snapshots, defaults, Mars materials and manual palettes before any reference data is seeded.</summary>
/// <remarks>
/// <para>After EnsureCreated, compare the complete normalized SQLite schema with EF's
/// current creation script under an immediate writer transaction. Fresh and current
/// databases exit unchanged. Unknown or partially upgraded schemas fail before any writes.</para>
/// <para>Work backwards from the target to avoid duplicating unchanged tables and indexes.
/// Removing the palette column reconstructs 0.29.x. Replacing the participant and Mars
/// definitions in that predecessor with the legacy SQL reconstructs 0.28.9.3.</para>
/// <para>Check integrity for either predecessor and validate legacy relationships before
/// copying them. With other writers excluded, create and verify a separate backup of the
/// original database. Only 0.28.9.3 needs the table rebuild and row comparisons. Both
/// paths then add the full palette and verify the target schema, integrity and foreign
/// keys before committing. An exception rolls back schema and data changes together.
/// The backup file remains outside the transaction.</para>
/// </remarks>
public sealed class ParticipantUpgrade : IDatabaseInitializationStep {
    public async Task ExecuteAsync(BoardgameTrackerDbContext dbContext, CancellationToken cancellationToken = default) {
        string[] current = Statements(dbContext.Database.GenerateCreateScript());
        string[] replacements = current.Where(IsReplacement).ToArray();
        if (replacements.Count(IsTable) != 9)
            throw new InvalidOperationException("Unexpected participant model.");

        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        SqliteConnection connection = (SqliteConnection)dbContext.Database.GetDbConnection();
        SqliteTransaction writer = (SqliteTransaction)transaction.GetDbTransaction();
        HashSet<string> actual = await ReadSchemaAsync(connection, writer, cancellationToken);
        if (actual.SetEquals(current.Select(Normalize))) {
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        // Match only the literal EF-generated column definition and its trailing comma
        // and whitespace. It occurs once, before the table constraints. A provider change
        // to quoting, type, default or position requires reviewing this pattern. The
        // database's own SQL is never rewritten to force a match.
        const string paletteColumn = "\"AllowedColorMask\" INTEGER NOT NULL DEFAULT 4095";
        string[] previous = current.Select(sql => Regex.Replace(sql, Regex.Escape(paletteColumn) + @",\s*", "")).ToArray();
        // Both Ark Nova tables keep their definitions. Their foreign keys temporarily
        // follow the renamed participant table during the legacy rebuild.
        IEnumerable<string> legacy = previous.Where(sql => !IsReplacement(sql) || TableName(sql).StartsWith("ArkNova", StringComparison.Ordinal))
            .Concat(Statements(LegacyTables));
        bool upgradeParticipants = actual.SetEquals(legacy.Select(Normalize));
        if (!upgradeParticipants && !actual.SetEquals(previous.Select(Normalize)))
            throw new InvalidOperationException("Unsupported or incomplete SQLite schema.");

        await CheckIntegrityAsync(connection, writer, cancellationToken);
        if (upgradeParticipants) {
            await VerifyParticipantsAsync(connection, writer, cancellationToken);
            await VerifyMaterialsAsync(connection, writer, cancellationToken);
        }
        await CreateVerifiedBackupAsync(connection, writer, actual, cancellationToken);

        if (upgradeParticipants)
            await UpgradeParticipantsAsync(dbContext, connection, writer, replacements, cancellationToken);

        // Both supported predecessors lack the palette. SQLite supplies the full catalog for existing rows.
        await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE ManualGames ADD COLUMN " + paletteColumn, cancellationToken);
        HashSet<string> upgraded = await ReadSchemaAsync(connection, writer, cancellationToken);
        if (!upgraded.SetEquals(current.Select(Normalize)))
            throw new InvalidOperationException("Unexpected schema after the SQLite upgrade.");
        await CheckIntegrityAsync(connection, writer, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task UpgradeParticipantsAsync(BoardgameTrackerDbContext dbContext, SqliteConnection connection,
        SqliteTransaction writer, string[] replacements, CancellationToken cancellationToken) {
        // Renaming a parent redirects its foreign keys. Rebuild both Ark Nova children too,
        // keeping their original rows until all copies are checked. Index names remain taken
        // until the original tables are dropped, so create replacement indexes last.
        await dbContext.Database.ExecuteSqlRawAsync("""
            ALTER TABLE GameSessionPlayers RENAME TO OldParticipants;
            ALTER TABLE ArkNovaGameSessionPlayers RENAME TO OldZooPlayers;
            ALTER TABLE ArkNovaGameSessionSpecialCardAssignments RENAME TO OldAssignments;
            ALTER TABLE TerraformingMarsGameSessions RENAME TO OldMarsSessions;
            ALTER TABLE TerraformingMarsGameSessionPlayers RENAME TO OldMarsPlayers;
            ALTER TABLE TerraformingMarsGenerations RENAME TO OldMarsGenerations;
            """, cancellationToken);
        foreach (string statement in replacements.Where(IsTable))
            await dbContext.Database.ExecuteSqlRawAsync(statement, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("""
            INSERT INTO GameSessionPlayers (GameSessionId, PlayerId, "Order", Placement, Color, Points)
                SELECT p.GameSessionId, p.PlayerId, p."Order", p.Placement, c.Color, coalesce(m.Points, t.Points)
                FROM OldParticipants p
                LEFT JOIN GameSessionPlayerColors c USING (GameSessionId, PlayerId)
                LEFT JOIN ManualGameSessionPlayers m USING (GameSessionId, PlayerId)
                LEFT JOIN OldMarsPlayers t USING (GameSessionId, PlayerId);
            INSERT INTO GroupGamePlayerDefaults (GroupId, GameId, PlayerId, Color)
                SELECT GroupId, GameId, PlayerId, DefaultColor FROM GroupGamePlayerColors;
            INSERT INTO ArkNovaGameSessionPlayers (GameSessionId, PlayerId, SelectedZooPlanNumber, Attractiveness, Conservation, Reputation)
                SELECT GameSessionId, PlayerId, SelectedZooPlanNumber, Attractiveness, Conservation, Reputation FROM OldZooPlayers;
            INSERT INTO ArkNovaGameSessionSpecialCardAssignments (GameSessionId, PlayerId, SpecialCardId)
                SELECT GameSessionId, PlayerId, SpecialCardId FROM OldAssignments;
            INSERT INTO TerraformingMarsPlans (Id, UserName, IsArchived)
                SELECT Id, UserName, IsArchived FROM TerraformingMarsMaterials WHERE Kind = 0;
            INSERT INTO TerraformingMarsCorporations (Id, UserName, IsArchived)
                SELECT Id, UserName, IsArchived FROM TerraformingMarsMaterials WHERE Kind = 1;
            INSERT INTO TerraformingMarsGameSessions (GameSessionId, PlanId, CaptureCorporations, CaptureGenerations, Drafting, Revision, LockedUntil)
                SELECT GameSessionId, PlanId, CaptureCorporations, CaptureGenerations, Drafting, Revision, LockedUntil FROM OldMarsSessions;
            INSERT INTO TerraformingMarsGameSessionPlayers (GameSessionId, PlayerId, CorporationId)
                SELECT GameSessionId, PlayerId, CorporationId FROM OldMarsPlayers;
            INSERT INTO TerraformingMarsGenerations (GameSessionId, Number, Duration)
                SELECT GameSessionId, Number, Duration FROM OldMarsGenerations;
            """, cancellationToken);

        await VerifyCopiesAsync(connection, writer, cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("""
            DROP TABLE OldAssignments;
            DROP TABLE OldZooPlayers;
            DROP TABLE GameSessionPlayerColors;
            DROP TABLE ManualGameSessionPlayers;
            DROP TABLE GroupGamePlayerColors;
            DROP TABLE OldMarsGenerations;
            DROP TABLE OldMarsPlayers;
            DROP TABLE OldMarsSessions;
            DROP TABLE TerraformingMarsMaterials;
            DROP TABLE OldParticipants;
            """, cancellationToken);
        foreach (string statement in replacements.Where(sql => !IsTable(sql)))
            await dbContext.Database.ExecuteSqlRawAsync(statement, cancellationToken);
    }

    private static string[] Statements(string script)
        => script.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static bool IsTable(string sql)
        => sql.StartsWith("CREATE TABLE", StringComparison.Ordinal);

    private static string TableName(string sql)
        => sql.Split('"')[IsTable(sql) ? 1 : 3];

    private static bool IsReplacement(string sql) {
        string table = TableName(sql);
        return table.StartsWith("TerraformingMars", StringComparison.Ordinal)
            || table is "GameSessionPlayers" or "GroupGamePlayerDefaults"
                or "ArkNovaGameSessionPlayers" or "ArkNovaGameSessionSpecialCardAssignments";
    }

    // The old color table referenced Games directly. Removing an assignment could therefore
    // leave a real preference behind. Neither dropping it nor recreating the assignment is safe.
    private static async Task VerifyParticipantsAsync(SqliteConnection connection, SqliteTransaction writer, CancellationToken token) {
        using SqliteCommand defaults = new("""
            SELECT 1 FROM GroupGamePlayerColors d JOIN Games g ON g.Id = d.GameId
            LEFT JOIN GroupGames a USING (GroupId, GameId)
            WHERE a.GameId IS NULL OR (g.Key = 'ark-nova' AND d.DefaultColor > 4)
                OR (g.Key = 'terraforming-mars' AND d.DefaultColor > 5)
            LIMIT 1
            """, connection, writer);
        if (await defaults.ExecuteScalarAsync(token) != null)
            throw new InvalidOperationException("Orphaned or invalid game defaults require a decision before upgrading.");

        using SqliteCommand participants = new("""
            SELECT 1 FROM GameSessions s JOIN Games g ON g.Id = s.GameId
            LEFT JOIN GameSessionPlayers p ON p.GameSessionId = s.Id
            LEFT JOIN ArkNovaGameSessionPlayers a USING (GameSessionId, PlayerId)
            LEFT JOIN TerraformingMarsGameSessionPlayers t USING (GameSessionId, PlayerId)
            LEFT JOIN TerraformingMarsGameSessions ts USING (GameSessionId)
            LEFT JOIN ManualGameSessions m USING (GameSessionId)
            LEFT JOIN GameSessionPlayerColors c USING (GameSessionId, PlayerId)
            WHERE p.PlayerId IS NULL OR (g.Key = 'ark-nova') <> (a.PlayerId IS NOT NULL)
                OR (g.Key = 'terraforming-mars') <> (t.PlayerId IS NOT NULL)
                OR (g.Key = 'terraforming-mars') <> (ts.GameSessionId IS NOT NULL)
                OR (g.Key GLOB 'manual:*') <> (m.GameSessionId IS NOT NULL)
                OR (a.PlayerId IS NOT NULL AND (c.Color IS NULL OR c.Color > 4))
                OR (t.PlayerId IS NOT NULL AND c.Color > 5)
            LIMIT 1
            """, connection, writer);
        if (await participants.ExecuteScalarAsync(token) != null)
            throw new InvalidOperationException("Incomplete or ambiguous legacy participant data.");
    }

    private static async Task VerifyCopiesAsync(SqliteConnection connection, SqliteTransaction writer, CancellationToken token) {
        using SqliteCommand command = new("""
            SELECT 1 WHERE
                (SELECT count(*) FROM OldParticipants) <> (SELECT count(*) FROM GameSessionPlayers)
                OR EXISTS (SELECT GameSessionId, PlayerId, "Order", Placement FROM OldParticipants
                    EXCEPT SELECT GameSessionId, PlayerId, "Order", Placement FROM GameSessionPlayers)
                OR EXISTS (SELECT GameSessionId, PlayerId, Color FROM GameSessionPlayerColors
                    EXCEPT SELECT GameSessionId, PlayerId, Color FROM GameSessionPlayers)
                OR EXISTS (SELECT GameSessionId, PlayerId, Points FROM ManualGameSessionPlayers
                    EXCEPT SELECT GameSessionId, PlayerId, Points FROM GameSessionPlayers)
                OR EXISTS (SELECT GameSessionId, PlayerId, Points, CorporationId FROM OldMarsPlayers
                    EXCEPT SELECT GameSessionId, PlayerId, Points, CorporationId
                        FROM GameSessionPlayers JOIN TerraformingMarsGameSessionPlayers USING (GameSessionId, PlayerId))
                OR EXISTS (SELECT GroupId, GameId, PlayerId, DefaultColor FROM GroupGamePlayerColors
                    EXCEPT SELECT GroupId, GameId, PlayerId, Color FROM GroupGamePlayerDefaults WHERE "Order" IS NULL)
                OR EXISTS (SELECT GameSessionId, PlayerId, SelectedZooPlanNumber, Attractiveness, Conservation, Reputation FROM OldZooPlayers
                    EXCEPT SELECT GameSessionId, PlayerId, SelectedZooPlanNumber, Attractiveness, Conservation, Reputation FROM ArkNovaGameSessionPlayers)
                OR EXISTS (SELECT GameSessionId, PlayerId, SpecialCardId FROM OldAssignments
                    EXCEPT SELECT GameSessionId, PlayerId, SpecialCardId FROM ArkNovaGameSessionSpecialCardAssignments)
                OR EXISTS (SELECT Kind, Id, UserName, IsArchived FROM TerraformingMarsMaterials
                    EXCEPT SELECT 0, Id, UserName, IsArchived FROM TerraformingMarsPlans
                    EXCEPT SELECT 1, Id, UserName, IsArchived FROM TerraformingMarsCorporations)
                OR EXISTS (SELECT GameSessionId, Number, Duration FROM OldMarsGenerations
                    EXCEPT SELECT GameSessionId, Number, Duration FROM TerraformingMarsGenerations)
                OR EXISTS (SELECT GameSessionId, PlanId, CaptureCorporations, CaptureGenerations, Drafting, Revision, LockedUntil FROM OldMarsSessions
                    EXCEPT SELECT GameSessionId, PlanId, CaptureCorporations, CaptureGenerations, Drafting, Revision, LockedUntil FROM TerraformingMarsGameSessions)
            """, connection, writer);
        if (await command.ExecuteScalarAsync(token) != null)
            throw new InvalidOperationException("Participant data differs after copying.");
    }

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

    // Freeze the source format alongside its DDL. Later changes to catalog keys or name
    // limits must not change which 0.28.9.3 databases can be upgraded.
    private static async Task VerifyMaterialsAsync(SqliteConnection connection, SqliteTransaction writer, CancellationToken token) {
        using SqliteCommand command = new("SELECT Kind, Id, UserName, IsArchived FROM TerraformingMarsMaterials", connection, writer);
        using SqliteDataReader reader = await command.ExecuteReaderAsync(token);
        while (await reader.ReadAsync(token)) {
            string key = reader.GetString(1);
            string? name = reader.IsDBNull(2) ? null : reader.GetString(2);
            if (reader.GetValue(0) is not (0L or 1L) || reader.GetValue(3) is not (0L or 1L))
                throw new InvalidOperationException("Unsupported material kind or archive status.");

            if (Guid.TryParse(key, out Guid id)) {
                if (id == Guid.Empty || id.ToString("D") != key || name?.Trim().Length is not (> 0 and <= 120))
                    throw new InvalidOperationException("Invalid user material.");
            } else if (name != null || reader.GetBoolean(3) || !Regex.IsMatch(key, @"\A[a-z0-9]+(?:-[a-z0-9]+)*\z")) {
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
            throw new InvalidOperationException("The participant upgrade requires a durable SQLite backup.");

        string backupPath = $"{path}.before-0.30.0.0-{Guid.NewGuid():N}.db";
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

    // Frozen DDL from the last shared-table model. Other tables and indexes must
    // match the host model, so a partially applied or unknown upgrade cannot be guessed.
    private const string LegacyTables = """
        CREATE TABLE "GameSessionPlayers" (
            "GameSessionId" TEXT NOT NULL,
            "PlayerId" TEXT NOT NULL,
            "Order" INTEGER NULL,
            "Placement" INTEGER NULL,
            CONSTRAINT "PK_GameSessionPlayers" PRIMARY KEY ("GameSessionId", "PlayerId"),
            CONSTRAINT "CK_GameSessionPlayers_Order_Positive" CHECK ("Order" IS NULL OR "Order" > 0),
            CONSTRAINT "CK_GameSessionPlayers_Placement_Positive" CHECK (Placement IS NULL OR Placement > 0),
            CONSTRAINT "FK_GameSessionPlayers_GameSessions_GameSessionId" FOREIGN KEY ("GameSessionId") REFERENCES "GameSessions" ("Id") ON DELETE CASCADE,
            CONSTRAINT "FK_GameSessionPlayers_Players_PlayerId" FOREIGN KEY ("PlayerId") REFERENCES "Players" ("Id") ON DELETE RESTRICT
        );

        CREATE TABLE "GroupGamePlayerColors" (
            "GroupId" TEXT NOT NULL,
            "GameId" TEXT NOT NULL,
            "PlayerId" TEXT NOT NULL,
            "DefaultColor" INTEGER NOT NULL,
            CONSTRAINT "PK_GroupGamePlayerColors" PRIMARY KEY ("GroupId", "GameId", "PlayerId"),
            CONSTRAINT "CK_GroupGamePlayerColors_Color" CHECK (DefaultColor BETWEEN 1 AND 12),
            CONSTRAINT "FK_GroupGamePlayerColors_Games_GameId" FOREIGN KEY ("GameId") REFERENCES "Games" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_GroupGamePlayerColors_GroupPlayers_GroupId_PlayerId" FOREIGN KEY ("GroupId", "PlayerId") REFERENCES "GroupPlayers" ("GroupId", "PlayerId") ON DELETE CASCADE
        );

        CREATE TABLE "GameSessionPlayerColors" (
            "GameSessionId" TEXT NOT NULL,
            "PlayerId" TEXT NOT NULL,
            "Color" INTEGER NOT NULL,
            CONSTRAINT "PK_GameSessionPlayerColors" PRIMARY KEY ("GameSessionId", "PlayerId"),
            CONSTRAINT "CK_GameSessionPlayerColors_Color" CHECK (Color BETWEEN 1 AND 12),
            CONSTRAINT "FK_GameSessionPlayerColors_GameSessionPlayers_GameSessionId_PlayerId" FOREIGN KEY ("GameSessionId", "PlayerId") REFERENCES "GameSessionPlayers" ("GameSessionId", "PlayerId") ON DELETE CASCADE
        );

        CREATE TABLE "ManualGameSessionPlayers" (
            "GameSessionId" TEXT NOT NULL,
            "PlayerId" TEXT NOT NULL,
            "Points" INTEGER NULL,
            CONSTRAINT "PK_ManualGameSessionPlayers" PRIMARY KEY ("GameSessionId", "PlayerId"),
            CONSTRAINT "FK_ManualGameSessionPlayers_GameSessionPlayers_GameSessionId_PlayerId" FOREIGN KEY ("GameSessionId", "PlayerId") REFERENCES "GameSessionPlayers" ("GameSessionId", "PlayerId") ON DELETE CASCADE,
            CONSTRAINT "FK_ManualGameSessionPlayers_ManualGameSessions_GameSessionId" FOREIGN KEY ("GameSessionId") REFERENCES "ManualGameSessions" ("GameSessionId") ON DELETE CASCADE
        );

        CREATE UNIQUE INDEX "IX_GameSessionPlayerColors_GameSessionId_Color" ON "GameSessionPlayerColors" ("GameSessionId", "Color");

        CREATE UNIQUE INDEX "IX_GameSessionPlayers_GameSessionId_Order" ON "GameSessionPlayers" ("GameSessionId", "Order");

        CREATE INDEX "IX_GameSessionPlayers_PlayerId" ON "GameSessionPlayers" ("PlayerId");

        CREATE INDEX "IX_GroupGamePlayerColors_GameId" ON "GroupGamePlayerColors" ("GameId");

        CREATE UNIQUE INDEX "IX_GroupGamePlayerColors_GroupId_GameId_DefaultColor" ON "GroupGamePlayerColors" ("GroupId", "GameId", "DefaultColor");

        CREATE INDEX "IX_GroupGamePlayerColors_GroupId_PlayerId" ON "GroupGamePlayerColors" ("GroupId", "PlayerId");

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
