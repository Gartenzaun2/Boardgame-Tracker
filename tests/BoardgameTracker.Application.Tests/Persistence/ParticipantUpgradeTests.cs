using System.Data.Common;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.Application.Games.TerraformingMars.Persistence;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BoardgameTracker.Application.Tests.Persistence;

public sealed class ParticipantUpgradeTests : IDisposable {
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("tfm-upgrade-");
    private string DatabasePath => Path.Combine(_directory.FullName, "test.db");

    public void Dispose()
        => _directory.Delete(recursive: true);

    private sealed class Database(string path, DbCommandInterceptor? interceptor = null) : IDbContextFactory<BoardgameTrackerDbContext> {
        public BoardgameTrackerDbContext CreateDbContext() {
            DbContextOptionsBuilder<BoardgameTrackerDbContext> options = new();
            SqliteServiceCollectionExtensions.Configure(options, new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ConnectionString);
            if (interceptor != null)
                options.AddInterceptors(interceptor);
            return new(options.Options);
        }

        public Task InitializeAsync()
            => new DatabaseInitializer(this, [new ParticipantUpgrade(),
                new TerraformingMarsReferenceDataSeeder(TerraformingMarsCatalog.LoadBuiltIn())]).InitializeAsync(Token);
    }

    [Fact(DisplayName = "Fresh and already split databases initialize without a backup or duplicate seeds")]
    public async Task InitializeNewDatabaseAsync() {
        Database database = new(DatabasePath);
        await database.InitializeAsync();
        await database.InitializeAsync();

        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Assert.Equal(7, await db.Set<TerraformingMarsPlan>().CountAsync(Token));
        Assert.Equal(48, await db.Set<TerraformingMarsCorporation>().CountAsync(Token));
        Assert.Empty(_directory.GetFiles("*.before-*.db"));
    }

    [Fact(DisplayName = "The 0.29 schema receives the full palette once without changing manual game settings")]
    public async Task UpgradePaletteAsync() {
        Database database = new(DatabasePath);
        await database.InitializeAsync();
        Game game = new(ManualGame.CreateKey(), "Local", "L", 1, 4);
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            db.Add(new ManualGame(game, new(CapturePlayerColors: true)));
            await db.SaveChangesAsync(Token);
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE ManualGames DROP COLUMN AllowedColorMask", Token);
        }

        await database.InitializeAsync();
        await database.InitializeAsync();
        Assert.Single(_directory.GetFiles("*.before-*.db"));
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        ManualGame manual = await verify.ManualGames.SingleAsync(Token);
        Assert.Equal(game.Id, manual.GameId);
        Assert.True(manual.CapturePlayerColors);
        Assert.Equal(Enum.GetValues<PlayerColor>(), manual.AllowedColors);
    }

    [Fact(DisplayName = "The split retains live and historical sessions, independent user GUIDs and other games across restarts")]
    public async Task UpgradeAndRestoreAsync() {
        Database database = new(DatabasePath);
        await CreateLegacyDatabaseAsync(database);
        await database.InitializeAsync();
        await database.InitializeAsync();

        TerraformingMarsSessionQuery query = new(database);
        TerraformingMarsGameSession? completed = await query.GetAsync(Guid.Parse(CompletedId), Token);
        Assert.NotNull(completed);
        Assert.Equal(GameSessionStatus.Completed, completed.GameSession.Status);
        Assert.Equal(Guid.Parse(GameId), completed.GameSession.GameId);
        Assert.Equal(TimeSpan.FromTicks(3), completed.GameSession.AdministrationDuration);
        Assert.Equal(TimeSpan.FromTicks(2), completed.GameSession.PausedDuration);
        Assert.Equal(new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero), completed.GameSession.EndedAt);
        Assert.Equal([7L, 9999988L], completed.Generations.OrderBy(item => item.Number).Select(item => item.Duration.Ticks));
        Assert.True(completed.CaptureGenerations);
        Assert.True(completed.Drafting);
        Assert.True(completed.CaptureCorporations);
        Assert.Equal(UserKey, completed.PlanId?.Value);
        Assert.Equal("My plan", completed.Plan?.UserName);
        Assert.True(completed.Plan?.IsArchived);
        Assert.Equal(2, completed.GameSession.Players.Count);
        GameSessionPlayer firstSessionPlayer = completed.GameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == Guid.Parse(FirstId));
        Assert.Equal(1, firstSessionPlayer.Placement);
        Assert.Equal(78, firstSessionPlayer.Points);
        TerraformingMarsGameSessionPlayer terraformingMarsSessionPlayer = completed.Players.Single(terraformingMarsSessionPlayer => terraformingMarsSessionPlayer.PlayerId == firstSessionPlayer.PlayerId);
        Assert.Same(firstSessionPlayer, terraformingMarsSessionPlayer.SessionPlayer);
        Assert.Equal(UserKey, terraformingMarsSessionPlayer.CorporationId?.Value);
        Assert.Equal("My company", terraformingMarsSessionPlayer.Corporation?.UserName);
        Assert.False(terraformingMarsSessionPlayer.Corporation?.IsArchived);
        Assert.Equal("ecoline", completed.Players.Single(terraformingMarsSessionPlayer => terraformingMarsSessionPlayer.SessionPlayer.Order == 2).Corporation?.Id.Value);

        TerraformingMarsGameSession? running = await query.GetAsync(Guid.Parse(RunningId), Token);
        Assert.NotNull(running);
        Assert.Equal(GameSessionStatus.Running, running.GameSession.Status);
        Assert.Equal("hellas", running.Plan?.Id.Value);
        Assert.Equal(3, running.Revision);
        Assert.Equal(new DateTimeOffset(2026, 12, 13, 12, 0, 5, TimeSpan.Zero), running.LockedUntil);
        Assert.Equal(PlayerColor.Green, running.GameSession.Players.Single(sessionPlayer => sessionPlayer.Order == 1).Color);
        Assert.False(running.CaptureCorporations);
        Assert.All(running.Players, terraformingMarsSessionPlayer => Assert.Null(terraformingMarsSessionPlayer.CorporationId));

        TerraformingMarsGameSession? historical = await query.GetAsync(Guid.Parse(HistoricalId), Token);
        Assert.NotNull(historical);
        Assert.Null(historical.PlanId);
        Assert.Null(historical.Plan);
        Assert.Null(historical.CaptureCorporations);
        Assert.Null(historical.GameSession.AdministrationDuration);
        Assert.Null(historical.Players.Single(terraformingMarsSessionPlayer => terraformingMarsSessionPlayer.SessionPlayer.Placement == 2).Corporation);

        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        GameSession manual = await verify.GameSessions.SingleAsync(gameSession => gameSession.Id == Guid.Parse(ManualId), Token);
        Assert.Equal([0, -8], manual.Players.OrderBy(sessionPlayer => sessionPlayer.PlayerId).Select(sessionPlayer => sessionPlayer.Points));
        Assert.All(manual.Players, sessionPlayer => Assert.Null(sessionPlayer.Color));
        var arkNovaSessionPlayers = await verify.ArkNovaGameSessionPlayers.OrderBy(arkNovaSessionPlayer => arkNovaSessionPlayer.PlayerId).ToArrayAsync(Token);
        Assert.Equal(2, arkNovaSessionPlayers.Length);
        Assert.Equal(77, arkNovaSessionPlayers[0].Attractiveness);
        Assert.Equal(12, arkNovaSessionPlayers[0].Conservation);
        Assert.Equal(4, arkNovaSessionPlayers[0].Reputation);
        Assert.Equal(PlayerColor.Black, arkNovaSessionPlayers[0].SessionPlayer.Color);
        Assert.Null(arkNovaSessionPlayers[1].Attractiveness);
        Assert.All(arkNovaSessionPlayers, arkNovaSessionPlayer => Assert.Null(arkNovaSessionPlayer.SessionPlayer.Points));
        Assert.Equal(Guid.Parse(FirstId), (await verify.ArkNovaGameSessionSpecialCardAssignments.SingleAsync(Token)).PlayerId);
        var defaults = await verify.GroupGamePlayerDefaults.SingleAsync(Token);
        Assert.Null(defaults.Order);
        Assert.Equal(PlayerColor.Green, defaults.Color);
        Assert.Equal(Guid.Parse(SecondId), defaults.PlayerId);
        Assert.Equal(Guid.Parse(FirstId), (await verify.GroupPlayers.SingleAsync(groupPlayer => groupPlayer.DefaultOrder == 1, Token)).PlayerId);
        Assert.Equal(8, await verify.Set<TerraformingMarsPlan>().CountAsync(Token));
        Assert.Equal(49, await verify.Set<TerraformingMarsCorporation>().CountAsync(Token));
        Assert.Equal("Local zoo", await verify.Database.SqlQueryRaw<string>("SELECT Name AS Value FROM ArkNovaUserContent").SingleAsync(Token));
        Assert.Empty(await verify.Database.SqlQueryRaw<string>("SELECT \"table\" AS Value FROM pragma_foreign_key_check").ToArrayAsync(Token));

        FileInfo backup = Assert.Single(_directory.GetFiles("*.before-*.db"));
        string restoredPath = Path.Combine(_directory.FullName, "restored.db");
        File.Copy(backup.FullName, restoredPath);
        Database restored = new(restoredPath);
        await AssertLegacyDataAsync(restored);
        await restored.InitializeAsync();
        Assert.Equal("My plan", (await new TerraformingMarsSessionQuery(restored).GetAsync(Guid.Parse(CompletedId), Token))?.Plan?.UserName);
    }

    [Theory(DisplayName = "Incomplete and mixed schemas fail before any seeding or backup")]
    [InlineData("DROP INDEX IX_TerraformingMarsGameSessions_PlanKind_PlanId")]
    [InlineData("ALTER TABLE TerraformingMarsGameSessionPlayers ADD COLUMN Other INTEGER")]
    [InlineData("CREATE TABLE TerraformingMarsPlans (Id TEXT PRIMARY KEY)")]
    [InlineData("ALTER TABLE GameSessions DROP COLUMN AdministrationDuration")]
    public async Task RefuseUnknownSchemaAsync(string mutation) {
        Database database = new(DatabasePath);
        await CreateLegacyDatabaseAsync(database);
        await using (BoardgameTrackerDbContext db = database.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync(mutation, Token);

        await Assert.ThrowsAsync<InvalidOperationException>(database.InitializeAsync);
        Assert.Empty(_directory.GetFiles("*.before-*.db"));
        await AssertLegacyDataAsync(database);
    }

    [Theory(DisplayName = "Orphaned defaults and incomplete participants stop before replacement")]
    [InlineData("DELETE FROM GroupGames")]
    [InlineData("DELETE FROM ArkNovaGameSessionPlayers")]
    [InlineData("UPDATE GroupGamePlayerColors SET DefaultColor = 12")]
    public async Task RefuseAmbiguousDataAsync(string mutation) {
        Database database = new(DatabasePath);
        await CreateLegacyDatabaseAsync(database);
        await using (BoardgameTrackerDbContext db = database.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync(mutation, Token);
        await Assert.ThrowsAsync<InvalidOperationException>(database.InitializeAsync);
        Assert.Empty(_directory.GetFiles("*.before-*.db"));
        await AssertLegacyDataAsync(database);
    }

    [Fact(DisplayName = "A failure after copying and dropping old tables rolls back data and DDL")]
    public async Task RollBackUpgradeAsync() {
        Database database = new(DatabasePath);
        await CreateLegacyDatabaseAsync(database);
        Database failing = new(DatabasePath, new FailAfterCopy());

        await Assert.ThrowsAsync<IOException>(failing.InitializeAsync);

        await AssertLegacyDataAsync(database);
        Assert.Single(_directory.GetFiles("*.before-*.db"));
        await database.InitializeAsync();
        Assert.Equal(2, _directory.GetFiles("*.before-*.db").Length);
    }

    private sealed class FailAfterCopy : DbCommandInterceptor {
        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default) {
            if (command.CommandText.Contains("DROP TABLE TerraformingMarsMaterials", StringComparison.Ordinal))
                throw new IOException("Injected failure after the table replacement.");
            return ValueTask.FromResult(result);
        }
    }

    private static async Task AssertLegacyDataAsync(Database database) {
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Assert.Equal(-8, await db.Database.SqlQueryRaw<int>("SELECT min(Points) AS Value FROM ManualGameSessionPlayers").SingleAsync(Token));
        Assert.Equal(4, await db.Database.SqlQueryRaw<int>("SELECT count(*) AS Value FROM GameSessionPlayerColors").SingleAsync(Token));
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT count(*) AS Value FROM GroupGamePlayerColors").SingleAsync(Token));
        Assert.Equal(4, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM TerraformingMarsMaterials").SingleAsync(Token));
        Assert.Equal("My plan", await db.Database.SqlQueryRaw<string>("SELECT UserName AS Value FROM TerraformingMarsMaterials WHERE Kind = 0 AND IsArchived = 1").SingleAsync(Token));
        Assert.Equal(6, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM TerraformingMarsGameSessionPlayers WHERE CorporationKind = 1").SingleAsync(Token));
        Assert.Equal(9999995L, await db.Database.SqlQueryRaw<long>("SELECT SUM(Duration) AS Value FROM TerraformingMarsGenerations").SingleAsync(Token));
        Assert.Equal("Local zoo", await db.Database.SqlQueryRaw<string>("SELECT Name AS Value FROM ArkNovaUserContent").SingleAsync(Token));
        Assert.Empty(await db.Database.SqlQueryRaw<string>("SELECT \"table\" AS Value FROM pragma_foreign_key_check").ToArrayAsync(Token));
    }

    private const string GameId = "10000000-0000-0000-0000-000000000001";
    private const string FirstId = "20000000-0000-0000-0000-000000000001";
    private const string SecondId = "20000000-0000-0000-0000-000000000002";
    private const string GroupId = "30000000-0000-0000-0000-000000000001";
    private const string CompletedId = "40000000-0000-0000-0000-000000000001";
    private const string RunningId = "40000000-0000-0000-0000-000000000002";
    private const string HistoricalId = "40000000-0000-0000-0000-000000000003";
    private const string ManualId = "40000000-0000-0000-0000-000000000004";
    private const string ZooId = "40000000-0000-0000-0000-000000000005";
    private const string ManualGameId = "10000000-0000-0000-0000-000000000002";
    private const string ZooGameId = "10000000-0000-0000-0000-000000000003";
    private const string UserKey = "abcdefab-0000-0000-0000-000000000001";

    private static async Task CreateLegacyDatabaseAsync(Database database) {
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        await using Stream resource = typeof(ParticipantUpgradeTests).Assembly.GetManifestResourceStream("Persistence.LegacySchema.sql")
            ?? throw new InvalidOperationException("Missing legacy DDL.");
        using StreamReader reader = new(resource);
        await db.Database.ExecuteSqlRawAsync(await reader.ReadToEndAsync(Token), Token);
        const string rows = $"""
            INSERT INTO Games VALUES ('{GameId}', 'terraforming-mars', 'Terraforming Mars', 'TFM', 2, 5);
            INSERT INTO Groups VALUES ('{GroupId}', 'Friday', 0);
            INSERT INTO Players VALUES ('{FirstId}', 'Anna', 0, 0, '2026-01-01 00:00:00+00:00'), ('{SecondId}', 'Ben', 0, 0, '2026-01-01 00:00:00+00:00');
            INSERT INTO GroupPlayers VALUES ('{GroupId}', '{FirstId}', 1), ('{GroupId}', '{SecondId}', 2);
            INSERT INTO GroupGames VALUES ('{GroupId}', '{GameId}');
            INSERT INTO ArkNovaZooPlans VALUES (1);
            INSERT INTO ArkNovaUserContent VALUES ('zoo-plan', '1', 'Local zoo');
            INSERT INTO GroupGamePlayerColors VALUES ('{GroupId}', '{GameId}', '{SecondId}', 5);
            INSERT INTO Games VALUES ('{ManualGameId}', 'manual:{ManualGameId}', 'Manual', 'M', 1, 12),
                ('{ZooGameId}', 'ark-nova', 'Arche Nova', 'AN', 1, 4);
            INSERT INTO ManualGames VALUES ('{ManualGameId}', 0, 0, 0, 0, 0, 0, 0);
            INSERT INTO GameSessions VALUES
                ('{ManualId}', '{ManualGameId}', '{GroupId}', 3, '2026-12-10 10:00:00+00:00', '2026-12-10 11:00:00+00:00', '2026-12-10 11:00:00+00:00', NULL, NULL, 0),
                ('{ZooId}', '{ZooGameId}', '{GroupId}', 2, '2026-12-09 10:00:00+00:00', '2026-12-09 11:00:00+00:00', '2026-12-09 11:00:00+00:00', NULL, 0, 0);
            INSERT INTO GameSessionPlayers VALUES
                ('{ManualId}', '{FirstId}', NULL, NULL), ('{ManualId}', '{SecondId}', NULL, NULL),
                ('{ZooId}', '{FirstId}', 2, NULL), ('{ZooId}', '{SecondId}', 1, NULL);
            INSERT INTO ManualGameSessions VALUES ('{ManualId}', NULL, NULL, 1, 0, 1, 0, 0);
            INSERT INTO ManualGameSessionPlayers VALUES ('{ManualId}', '{FirstId}', 0), ('{ManualId}', '{SecondId}', -8);
            INSERT INTO GameSessionPlayerColors VALUES ('{ZooId}', '{SecondId}', 3), ('{ZooId}', '{FirstId}', 4);
            INSERT INTO ArkNovaGameSessionPlayers VALUES ('{ZooId}', '{FirstId}', 1, 77, 12, 4), ('{ZooId}', '{SecondId}', 1, NULL, NULL, NULL);
            INSERT INTO ArkNovaSpecialCards VALUES ('{ZooId}', 1, NULL, NULL, 1);
            INSERT INTO ArkNovaGameSessionSpecialCardAssignments VALUES ('{ZooId}', '{FirstId}', '{ZooId}');
            INSERT INTO TerraformingMarsMaterials VALUES
                (0, 'hellas', NULL, 0), (1, 'ecoline', NULL, 0), (0, '{UserKey}', 'My plan', 1), (1, '{UserKey}', 'My company', 0);
            INSERT INTO GameSessions VALUES
                ('{CompletedId}', '{GameId}', '{GroupId}', 3, '2026-12-12 11:59:59+00:00', '2026-12-12 12:00:00+00:00', '2026-12-12 12:00:00+00:00', NULL, 3, 2),
                ('{RunningId}', '{GameId}', '{GroupId}', 1, '2026-12-13 12:00:00+00:00', NULL, '2026-12-13 12:00:00+00:00', NULL, 0, 0),
                ('{HistoricalId}', '{GameId}', '{GroupId}', 3, '2026-12-11 10:00:00+00:00', '2026-12-11 11:00:00+00:00', '2026-12-11 11:00:00+00:00', NULL, NULL, 0);
            INSERT INTO GameSessionPlayers VALUES
                ('{CompletedId}', '{FirstId}', 1, 1), ('{CompletedId}', '{SecondId}', 2, 2),
                ('{RunningId}', '{FirstId}', 1, NULL), ('{RunningId}', '{SecondId}', 2, NULL),
                ('{HistoricalId}', '{FirstId}', NULL, 1), ('{HistoricalId}', '{SecondId}', NULL, 2);
            INSERT INTO GameSessionPlayerColors VALUES ('{RunningId}', '{FirstId}', 5), ('{RunningId}', '{SecondId}', 1);
            INSERT INTO TerraformingMarsGameSessions VALUES
                ('{CompletedId}', 0, '{UserKey}', 1, 1, 1, 1, NULL),
                ('{RunningId}', 0, 'hellas', 0, 1, 0, 3, '2026-12-13 12:00:05+00:00'),
                ('{HistoricalId}', 0, NULL, NULL, NULL, NULL, 0, NULL);
            INSERT INTO TerraformingMarsGameSessionPlayers VALUES
                ('{CompletedId}', '{FirstId}', 1, '{UserKey}', 78), ('{CompletedId}', '{SecondId}', 1, 'ecoline', 55),
                ('{RunningId}', '{FirstId}', 1, NULL, NULL), ('{RunningId}', '{SecondId}', 1, NULL, NULL),
                ('{HistoricalId}', '{FirstId}', 1, 'ecoline', 10), ('{HistoricalId}', '{SecondId}', 1, NULL, 0);
            INSERT INTO TerraformingMarsGenerations VALUES ('{CompletedId}', 1, 7), ('{CompletedId}', 2, 9999988);
            """;
        await db.Database.ExecuteSqlRawAsync(rows, Token);
    }
}
