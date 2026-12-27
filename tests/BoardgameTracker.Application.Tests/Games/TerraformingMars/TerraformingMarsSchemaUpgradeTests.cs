using BoardgameTracker.App.Games.TerraformingMars.Persistence;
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

namespace BoardgameTracker.Application.Tests.Games.TerraformingMars;

public sealed class TerraformingMarsSchemaUpgradeTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "Adds module tables once and preserves existing completed games and a restorable backup")]
    public async Task UpgradePreservesExistingGamesAsync() {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("bgt-mars-test-");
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

            await db.Database.ExecuteSqlRawAsync("""
                DROP TABLE TerraformingMarsGenerations;
                DROP TABLE TerraformingMarsGameSessionPlayers;
                DROP TABLE TerraformingMarsGameSessions;
                DROP TABLE TerraformingMarsMaterials;
                """, Token);
            TerraformingMarsSchemaUpgrade upgrade = new(NullLogger<TerraformingMarsSchemaUpgrade>.Instance);
            await upgrade.ExecuteAsync(db, Token);
            await upgrade.ExecuteAsync(db, Token);

            Assert.Equal(session.Id, (await db.GameSessions.SingleAsync(Token)).Id);
            Assert.Equal(70, (await db.ArkNovaGameSessionPlayers.SingleAsync(Token)).Attractiveness);
            FileInfo backup = Assert.Single(directory.GetFiles("*.before-terraforming-mars-*.db"));
            await using SqliteConnection restore = new($"Data Source={backup.FullName};Pooling=False;Mode=ReadOnly");
            await restore.OpenAsync(Token);
            using SqliteCommand command = new("SELECT count(*) FROM GameSessions", restore);
            Assert.Equal(1L, await command.ExecuteScalarAsync(Token));
            await db.Database.ExecuteSqlRawAsync("DROP TABLE TerraformingMarsGenerations", Token);
            await Assert.ThrowsAsync<InvalidOperationException>(() => upgrade.ExecuteAsync(db, Token));
        } finally {
            foreach (FileInfo file in directory.GetFiles())
                file.Delete();
            directory.Delete();
        }
    }
}
