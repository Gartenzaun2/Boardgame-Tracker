using System.Text.Json;
using BoardgameTracker.App.Games.ManualGames.Persistence;
using BoardgameTracker.Application.Games.ArkNova.Persistence.Seeding;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Games.ManualGames;

public sealed class ManualGamesSchemaUpgradeTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static ManualGamesSchemaUpgrade Upgrade => new(NullLogger<ManualGamesSchemaUpgrade>.Instance);

    [Theory]
    [InlineData("wal")]
    [InlineData("delete")]
    public async Task EmptyLegacySchema_UpgradesPreservesAllOtherDataAndHasRestorableBackup(string journal) {
        await using Fixture fixture = await Fixture.CreateAsync(true, journal);
        string before = await SnapshotAsync(fixture.Connection, true);
        foreach (string table in new[] { "ManualGames", "ManualGameSessions", "ManualGameSessionPlayers" })
            Assert.Equal(0L, await ScalarAsync(fixture.Connection, "SELECT count(*) FROM \"" + table + "\""));
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext()) {
            // Exercise the real EnsureCreated + sequential initialization entry point.
            await new DatabaseInitializer(fixture, [Upgrade, new ArkNovaReferenceDataSeeder()]).InitializeAsync(Token);
            Assert.Equal(before, await SnapshotAsync(fixture.Connection, true));
            await AssertIntegrityAsync(fixture.Connection);
            Game manual = new(ManualGame.CreateKey(), "New manual", "M", 1, 12);
            db.AddRange(manual, new ManualGame(manual, new(ManualResultMode.Cooperative, ManualPointsMode.Shared)));
            await db.SaveChangesAsync(Token);
            Assert.Equal(ManualResultMode.Cooperative, (await db.ManualGames.SingleAsync(Token)).ResultMode);
            Assert.Equal(ManualPointsMode.Shared, (await db.ManualGames.SingleAsync(Token)).PointsMode);
        }
        string once = await SnapshotAsync(fixture.Connection, false);
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext())
            await Upgrade.ExecuteAsync(db, Token);
        Assert.Equal(once, await SnapshotAsync(fixture.Connection, false));
        string backupPath = Assert.Single(Directory.GetFiles(fixture.DirectoryPath, "source.db.manualgames-before-*.db"));
        await using SqliteConnection backup = new(new SqliteConnectionStringBuilder { DataSource = backupPath, Mode = SqliteOpenMode.ReadOnly, ForeignKeys = true, Pooling = false }.ConnectionString);
        await backup.OpenAsync(Token);
        BoardgameTracker.App.Persistence.SQLite.SqliteNameCollationInterceptor.Register(backup);
        Assert.Equal(before, await SnapshotAsync(backup, true));
        await AssertIntegrityAsync(backup);
        Assert.Contains("CaptureWinner", (string)(await ScalarAsync(backup, "SELECT sql FROM sqlite_schema WHERE name='ManualGames'"))!);
        string restoredPath = Path.Combine(fixture.DirectoryPath, "restored.db");
        await using SqliteConnection restored = new(new SqliteConnectionStringBuilder { DataSource = restoredPath, Pooling = false, ForeignKeys = true }.ConnectionString);
        await restored.OpenAsync(Token);
        backup.BackupDatabase(restored);
        BoardgameTracker.App.Persistence.SQLite.SqliteNameCollationInterceptor.Register(restored);
        Assert.Equal(before, await SnapshotAsync(restored, true));
        await AssertIntegrityAsync(restored);
        await using BoardgameTrackerDbContext restoredContext = new(new DbContextOptionsBuilder<BoardgameTrackerDbContext>().UseTestSqlite(restored).Options);
        GameSession session = await restoredContext.GameSessions.Include(value => value.Players).SingleAsync(Token);
        Assert.Equal(GameSessionStatus.Completed, session.Status);
        Assert.Equal(new int?[] { 1, 2 }, session.Players.OrderBy(player => player.Order).Select(player => player.Placement));
        Assert.Equal(2, await restoredContext.Players.CountAsync(Token));
        Assert.Equal(2, await restoredContext.GroupPlayers.CountAsync(Token));
        Assert.Single(await restoredContext.GroupGames.ToArrayAsync(Token));
        Assert.Equal(2, await restoredContext.ArkNovaGameSessionPlayers.CountAsync(Token));
        Assert.Single(await restoredContext.ArkNovaGameSessionSpecialCardAssignments.ToArrayAsync(Token));
        Assert.Equal(new int?[] { 70, 90 }, await restoredContext.ArkNovaGameSessionPlayers.OrderBy(player => player.Attractiveness).Select(player => player.Attractiveness).ToArrayAsync(Token));
        await using BoardgameTrackerDbContext current = fixture.CreateDbContext();
        string ddl = (string)(await ScalarAsync(fixture.Connection, "SELECT sql FROM sqlite_schema WHERE name='ManualGameSessions'"))!;
        Assert.Contains("CooperativeWon", ddl);
        Assert.Contains("SharedPoints", ddl);
        Assert.Contains("ScoringRulesSnapshot_ResultMode", ddl);
        Assert.DoesNotContain("CaptureWinner", ddl);
        // New enum CHECK constraints must be enforced by SQLite too.
        await Assert.ThrowsAsync<SqliteException>(() => ExecuteAsync(fixture.Connection, "UPDATE ManualGames SET PointsMode=99"));
        await Assert.ThrowsAsync<SqliteException>(() => ExecuteAsync(fixture.Connection, "UPDATE ManualGames SET ResultMode=2 WHERE PointsMode=2"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FreshAndCurrentDatabase_StartWithoutBackupOrSchemaWrites(bool existing) {
        await using Fixture fixture = await Fixture.CreateAsync(false, "wal", initialize: existing);
        if (existing) {
            await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
            Game game = new(ManualGame.CreateKey(), "Current", "C", 1, 12);
            db.AddRange(game, new ManualGame(game, new()));
            await db.SaveChangesAsync(Token);
        }
        string? before = existing ? await SnapshotAsync(fixture.Connection, false) : null;
        await new DatabaseInitializer(fixture, [Upgrade, new ArkNovaReferenceDataSeeder()]).InitializeAsync(Token);
        if (existing)
            Assert.Equal(before, await SnapshotAsync(fixture.Connection, false));
        Assert.Empty(Directory.GetFiles(fixture.DirectoryPath, "source.db.manualgames-before-*.db"));
        await AssertIntegrityAsync(fixture.Connection);
    }

    [Theory]
    [InlineData("manual-game")]
    [InlineData("manual-configuration")]
    [InlineData("manual-session")]
    [InlineData("manual-player")]
    [InlineData("manual-general-session")]
    [InlineData("orphan-child")]
    [InlineData("unknown-column")]
    [InlineData("unknown-index")]
    [InlineData("external-foreign-key")]
    [InlineData("external-view")]
    [InlineData("external-trigger")]
    [InlineData("broken-general-reference")]
    public async Task UnexpectedDataOrSchema_AbortsWithoutChangingAnyRowsOrSchema(string condition) {
        await using Fixture fixture = await Fixture.CreateAsync(true, "wal");
        Guid manualId = Guid.NewGuid();
        if (condition is "manual-game" or "manual-configuration" or "manual-general-session") {
            await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
            Game game = new(ManualGame.CreateKey(), "Existing manual", "M", 1, 12);
            manualId = game.Id;
            db.Games.Add(game);
            if (condition == "manual-general-session")
                db.GameSessions.Add(new(game.Id, fixture.GroupId, DateTimeOffset.UtcNow, [fixture.PlayerId]));
            await db.SaveChangesAsync(Token);
        }
        switch (condition) {
            case "manual-configuration":
                await ExecuteAsync(fixture.Connection, "INSERT INTO ManualGames VALUES ('" + manualId.ToString().ToUpperInvariant() + "',0,0,0,0,0,0,NULL,0,0)", reorderLegacyInsert: true);
                break;
            case "manual-session":
            case "manual-player":
                await ExecuteAsync(fixture.Connection, "INSERT INTO ManualGameSessions (GameSessionId,ScoringRulesSnapshot_CapturePoints,ScoringRulesSnapshot_AllowNegativePoints,ScoringRulesSnapshot_CaptureWinner,ScoringRulesSnapshot_CapturePlacements,ScoringRulesSnapshot_AllowTies,ScoringRulesSnapshot_ResultFromPoints,ScoringRulesSnapshot_PointsDirection) SELECT Id,0,0,0,0,0,0,NULL FROM GameSessions");
                if (condition == "manual-player")
                    await ExecuteAsync(fixture.Connection, "INSERT INTO ManualGameSessionPlayers SELECT GameSessionId,PlayerId,0 FROM GameSessionPlayers");
                break;
            case "orphan-child":
                await ExecuteAsync(fixture.Connection, "PRAGMA foreign_keys=OFF");
                await ExecuteAsync(fixture.Connection, "INSERT INTO ManualGameSessionPlayers VALUES ('orphan-session','orphan-player',NULL)");
                await ExecuteAsync(fixture.Connection, "PRAGMA foreign_keys=ON");
                break;
            case "unknown-column": await ExecuteAsync(fixture.Connection, "ALTER TABLE ManualGames ADD COLUMN Unexpected INTEGER"); break;
            case "unknown-index": await ExecuteAsync(fixture.Connection, "CREATE INDEX Unexpected ON ManualGames(GameId)"); break;
            case "external-foreign-key": await ExecuteAsync(fixture.Connection, "CREATE TABLE ExternalManualReference(Id TEXT REFERENCES ManualGames(GameId))"); break;
            case "external-view": await ExecuteAsync(fixture.Connection, "CREATE VIEW Unexpected AS SELECT GameId FROM ManualGames"); break;
            case "external-trigger": await ExecuteAsync(fixture.Connection, "CREATE TRIGGER Unexpected AFTER INSERT ON Players BEGIN SELECT GameId FROM ManualGames; END"); break;
            case "broken-general-reference":
                await ExecuteAsync(fixture.Connection, "PRAGMA foreign_keys=OFF");
                await ExecuteAsync(fixture.Connection, "INSERT INTO GroupGames VALUES ('orphan-group','orphan-game')");
                await ExecuteAsync(fixture.Connection, "PRAGMA foreign_keys=ON");
                break;
        }
        string before = await SnapshotAsync(fixture.Connection, false);
        await using BoardgameTrackerDbContext context = fixture.CreateDbContext();
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => Upgrade.ExecuteAsync(context, Token));
        Assert.StartsWith("ManualGames schema upgrade refused:", error.Message);
        Assert.Equal(before, await SnapshotAsync(fixture.Connection, false));
        Assert.Empty(Directory.GetFiles(fixture.DirectoryPath, "source.db.manualgames-before-*.db"));
    }

    // Reconstruct the actual pre-0.24 EF model independently of the upgrader's DDL constants.
    // General and Ark Nova configurations are unchanged; only the three manual mappings differ.
    private sealed class LegacyContext(DbContextOptions<LegacyContext> options) : DbContext(options) {
        protected override void OnModelCreating(ModelBuilder model) {
            model.ApplyConfigurationsFromAssembly(typeof(BoardgameTrackerDbContext).Assembly);
            model.Ignore<ManualGame>();
            model.Ignore<ManualGameSession>();
            model.Ignore<ManualGameSessionPlayer>();
            model.Entity<LegacyGame>(builder => {
                builder.ToTable("ManualGames", table => {
                    table.HasCheckConstraint("CK_ManualGames_NegativePoints", "NOT AllowNegativePoints OR CapturePoints");
                    table.HasCheckConstraint("CK_ManualGames_Placements", "NOT CapturePlacements OR CaptureWinner");
                    table.HasCheckConstraint("CK_ManualGames_Ties", "NOT AllowTies OR CaptureWinner");
                    table.HasCheckConstraint("CK_ManualGames_Automatic", "NOT ResultFromPoints OR (CapturePoints AND CaptureWinner)");
                    table.HasCheckConstraint("CK_ManualGames_Direction", "(ResultFromPoints = 0 AND PointsDirection IS NULL) OR (ResultFromPoints = 1 AND PointsDirection IS NOT NULL AND PointsDirection IN (1, 2))");
                });
                builder.HasKey(game => game.GameId);
                builder.HasOne<Game>().WithOne().HasForeignKey<LegacyGame>(game => game.GameId).OnDelete(DeleteBehavior.Cascade);
            });
            model.Entity<LegacySession>(builder => {
                builder.ToTable("ManualGameSessions");
                builder.HasKey(session => session.GameSessionId);
                builder.HasOne<GameSession>().WithOne().HasForeignKey<LegacySession>(session => session.GameSessionId).OnDelete(DeleteBehavior.Cascade);
                builder.ComplexProperty(session => session.ScoringRulesSnapshot, snapshot => snapshot.IsRequired());
            });
            model.Entity<LegacyPlayer>(builder => {
                builder.ToTable("ManualGameSessionPlayers");
                builder.HasKey(player => new { player.GameSessionId, player.PlayerId });
                builder.HasOne<GameSessionPlayer>().WithOne().HasForeignKey<LegacyPlayer>(player => new { player.GameSessionId, player.PlayerId }).OnDelete(DeleteBehavior.Cascade);
                builder.HasOne<LegacySession>().WithMany().HasForeignKey(player => player.GameSessionId).OnDelete(DeleteBehavior.Cascade);
            });
        }
    }

    private sealed class LegacyGame {
        public Guid GameId { get; set; }
        public bool CapturePoints { get; set; }
        public bool AllowNegativePoints { get; set; }
        public bool CaptureWinner { get; set; }
        public bool CapturePlacements { get; set; }
        public bool AllowTies { get; set; }
        public bool ResultFromPoints { get; set; }
        public int? PointsDirection { get; set; }
        public bool CapturePlayerOrder { get; set; }
        public bool CapturePlayerColors { get; set; }
    }

    private sealed class LegacySession {
        public Guid GameSessionId { get; set; }
        public LegacySnapshot ScoringRulesSnapshot { get; set; } = new(false, false, false, false, false, false, null);
    }

    private sealed record LegacySnapshot(bool CapturePoints, bool AllowNegativePoints, bool CaptureWinner,
        bool CapturePlacements, bool AllowTies, bool ResultFromPoints, int? PointsDirection);

    private sealed class LegacyPlayer {
        public Guid GameSessionId { get; set; }
        public Guid PlayerId { get; set; }
        public int? Points { get; set; }
    }

    private sealed class Fixture(string directoryPath) : IDbContextFactory<BoardgameTrackerDbContext>, IAsyncDisposable {
        public string DirectoryPath { get; } = directoryPath;
        public SqliteConnection Connection { get; } = new(new SqliteConnectionStringBuilder { DataSource = Path.Combine(directoryPath, "source.db"), Pooling = false, ForeignKeys = true }.ConnectionString);
        public Guid GroupId { get; private set; }
        public Guid PlayerId { get; private set; }
        public BoardgameTrackerDbContext CreateDbContext() => new(new DbContextOptionsBuilder<BoardgameTrackerDbContext>().UseTestSqlite(Connection).Options);
        public static async Task<Fixture> CreateAsync(bool legacy, string journal, bool initialize = true) {
            string directory = Path.Combine(AppContext.BaseDirectory, "SchemaUpgrade", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            Fixture fixture = new(directory);
            await fixture.Connection.OpenAsync(Token);
            if (!initialize)
                return fixture;
            if (legacy) {
                await using LegacyContext db = new(new DbContextOptionsBuilder<LegacyContext>().UseTestSqlite(fixture.Connection).Options);
                await db.Database.EnsureCreatedAsync(Token);
            } else {
                await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
                await db.Database.EnsureCreatedAsync(Token);
            }
            await ExecuteAsync(fixture.Connection, "PRAGMA journal_mode=" + journal);
            await using (BoardgameTrackerDbContext db = fixture.CreateDbContext()) {
                await new ArkNovaReferenceDataSeeder().ExecuteAsync(db, Token);
                Game game = await db.Games.SingleAsync(Token);
                Player a = new("A"), b = new("B");
                Group group = new("Group", [a.Id, b.Id]);
                fixture.GroupId = group.Id;
                fixture.PlayerId = a.Id;
                GameSession session = new(game.Id, group.Id, DateTimeOffset.UtcNow.AddDays(-1), [a.Id, b.Id]);
                session.BeginScoring(session.StartedAt.AddHours(1));
                foreach (GameSessionPlayer player in session.Players)
                    player.SetPlacement(player.PlayerId == a.Id ? 1 : 2);
                session.Complete(session.StartedAt.AddHours(2));
                ArkNovaGameSessionPlayer first = new(session.Id, a.Id, 1), second = new(session.Id, b.Id, 2);
                first.SetScoreValues(90, 7, 5);
                second.SetScoreValues(70, 7, 6);
                db.AddRange(a, b, group, session, first, second, GroupGame.Create(group, game));
                db.GameSessionPlayerColors.AddRange(new(session.Id, a.Id, PlayerColor.Blue), new(session.Id, b.Id, PlayerColor.Red));
                db.GroupGamePlayerColors.AddRange(new(group.Id, game.Id, a.Id, PlayerColor.Blue), new(group.Id, game.Id, b.Id, PlayerColor.Red));
                db.ArkNovaGameSessionSpecialCardAssignments.Add(new(session.Id, a.Id, ArkNovaSpecialCardDefaults.AfricanElephant));
                await db.SaveChangesAsync(Token);
            }
            return fixture;
        }
        public ValueTask DisposeAsync() => Connection.DisposeAsync();
    }

    private static async Task<object?> ScalarAsync(SqliteConnection connection, string sql) {
        using SqliteCommand command = new(sql, connection);
        return await command.ExecuteScalarAsync(Token);
    }

    private static async Task ExecuteAsync(SqliteConnection connection, string sql, bool reorderLegacyInsert = false) {
        if (reorderLegacyInsert)
            sql = sql.Replace("INSERT INTO ManualGames VALUES", "INSERT INTO ManualGames (GameId,CapturePoints,AllowNegativePoints,CaptureWinner,CapturePlacements,AllowTies,ResultFromPoints,PointsDirection,CapturePlayerOrder,CapturePlayerColors) VALUES", StringComparison.Ordinal);
        using SqliteCommand command = new(sql, connection);
        await command.ExecuteNonQueryAsync(Token);
    }

    private static async Task AssertIntegrityAsync(SqliteConnection connection) {
        Assert.Equal("ok", await ScalarAsync(connection, "PRAGMA integrity_check"));
        Assert.Equal(1L, await ScalarAsync(connection, "PRAGMA foreign_keys"));
        using SqliteCommand command = new("PRAGMA foreign_key_check", connection);
        using SqliteDataReader reader = await command.ExecuteReaderAsync(Token);
        Assert.False(await reader.ReadAsync(Token));
    }

    private static async Task<string> SnapshotAsync(SqliteConnection connection, bool excludeManual) {
        List<(string Name, string Type, string Sql)> schema = [];
        using (SqliteCommand command = new("SELECT name,type,coalesce(sql,''),tbl_name FROM sqlite_schema ORDER BY name", connection)) {
            using SqliteDataReader reader = await command.ExecuteReaderAsync(Token);
            while (await reader.ReadAsync(Token)) {
                if (!excludeManual || reader.GetString(3) is not ("ManualGames" or "ManualGameSessions" or "ManualGameSessionPlayers"))
                    schema.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            }
        }
        List<string> snapshot = [];
        foreach (var item in schema) {
            snapshot.Add(item.Name + ":" + item.Sql);
            if (item.Type != "table")
                continue;
            using SqliteCommand command = new("SELECT * FROM \"" + item.Name.Replace("\"", "\"\"") + "\"", connection);
            using SqliteDataReader reader = await command.ExecuteReaderAsync(Token);
            List<string> rows = [];
            while (await reader.ReadAsync(Token))
                rows.Add(JsonSerializer.Serialize(Enumerable.Range(0, reader.FieldCount).Select(reader.GetValue).ToArray()));
            snapshot.AddRange(rows.Order(StringComparer.Ordinal));
        }
        return string.Join("\n", snapshot);
    }
}
