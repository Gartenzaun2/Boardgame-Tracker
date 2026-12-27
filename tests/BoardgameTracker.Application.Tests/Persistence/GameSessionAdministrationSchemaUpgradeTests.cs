using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.Application.Games.ArkNova.Persistence.Seeding;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Persistence;

public sealed class GameSessionAdministrationSchemaUpgradeTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "Initialize adds administration duration once and keeps existing rows")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InitializeAddsAdministrationDurationOnceAndKeepsExistingRowsAsync(bool upgradeLegacy) {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("bgt-administration-test-");
        try {
            string path = Path.Combine(directory.FullName, "test.db");
            string connectionString = new SqliteConnectionStringBuilder {
                DataSource = path, Pooling = false, ForeignKeys = true
            }.ConnectionString;
            await using SqliteConnection connection = new(connectionString);
            await connection.OpenAsync(Token);
            await using BoardgameTrackerDbContext db = new(new DbContextOptionsBuilder<BoardgameTrackerDbContext>()
                .UseTestSqlite(connection).Options);
            await db.Database.EnsureCreatedAsync(Token);
            await new ArkNovaReferenceDataSeeder().ExecuteAsync(db, Token);
            Player player = new("Existing player");
            Group group = new("Existing group", [player.Id]);
            Guid gameId = await db.Games.Select(game => game.Id).SingleAsync(Token);
            DateTimeOffset start = new(2026, 12, 21, 14, 0, 0, TimeSpan.FromHours(1));
            GameSession session = new(gameId, group.Id, start, [player.Id]);
            session.SetPaused(true, start.AddMinutes(50));
            session.BeginScoring(start.AddHours(1));
            session.Players.Single().Placement = 1;
            session.Complete(start.AddHours(2));
            ArkNovaGameSessionPlayer result = new(session.Id, player.Id, 1);
            result.SetScoreValues(70, 20, 8);
            db.AddRange(player, group, session, result);
            await db.SaveChangesAsync(Token);
            db.ChangeTracker.Clear();

            if (upgradeLegacy)
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE GameSessions DROP COLUMN AdministrationDuration", Token);

            GameSessionAdministrationSchemaUpgrade upgrade = new(NullLogger<GameSessionAdministrationSchemaUpgrade>.Instance);
            await upgrade.ExecuteAsync(db, Token);
            await upgrade.ExecuteAsync(db, Token);
            GameSession stored = await db.GameSessions.Include(value => value.Players).SingleAsync(Token);
            Assert.Equal(session.Id, stored.Id);
            Assert.Equal(session.StartedAt, stored.StartedAt);
            Assert.Equal(session.EndedAt, stored.EndedAt);
            Assert.Equal(session.ModifiedAt, stored.ModifiedAt);
            Assert.Null(stored.PausedAt);
            Assert.Equal(TimeSpan.FromMinutes(10), stored.PausedDuration);
            Assert.Equal(upgradeLegacy ? (TimeSpan?)null : TimeSpan.Zero, stored.AdministrationDuration);
            Assert.Equal(1, Assert.Single(stored.Players).Placement);
            Assert.Equal(70, (await db.ArkNovaGameSessionPlayers.SingleAsync(Token)).Attractiveness);
            Assert.Equal(player.Id, (await db.Players.SingleAsync(Token)).Id);
            Assert.Equal(group.Id, (await db.Groups.SingleAsync(Token)).Id);

            if (upgradeLegacy) {
                FileInfo backup = Assert.Single(directory.GetFiles("*.before-administration-*.db"));
                await using SqliteConnection restore = new(new SqliteConnectionStringBuilder {
                    DataSource = backup.FullName, Pooling = false, Mode = SqliteOpenMode.ReadOnly
                }.ConnectionString);
                await restore.OpenAsync(Token);
                using SqliteCommand command = new("SELECT count(*) FROM GameSessions", restore);
                Assert.Equal(1L, await command.ExecuteScalarAsync(Token));
                command.CommandText = "SELECT count(*) FROM pragma_table_info('GameSessions') WHERE name = 'AdministrationDuration'";
                Assert.Equal(0L, await command.ExecuteScalarAsync(Token));
            } else {
                Assert.Empty(directory.GetFiles("*.before-administration-*.db"));
            }

            await db.Database.ExecuteSqlRawAsync("ALTER TABLE GameSessions DROP COLUMN PausedAt", Token);
            await Assert.ThrowsAsync<InvalidOperationException>(() => upgrade.ExecuteAsync(db, Token));
        } finally {
            foreach (FileInfo file in directory.GetFiles())
                file.Delete();
            directory.Delete();
        }
    }
}
