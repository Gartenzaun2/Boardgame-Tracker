using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Persistence;

public sealed class OptionalSnapshotPersistenceTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "Navigation mappings preserve SQLite columns and primary keys")]
    public async Task NavigationMappingsPreserveSQLiteColumnsPrimaryKeysAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await using BoardgameTrackerDbContext db = database.CreateDbContext();

        // SQLite pk gives the one-based position in a composite primary key.
        string[] tables = await db.Database.SqlQueryRaw<string>("""
            SELECT t.name || ':' || group_concat(c.name || CASE WHEN c.pk > 0 THEN '#' || c.pk ELSE '' END,
                                                  ',' ORDER BY c.name) AS Value
            FROM sqlite_master AS t JOIN pragma_table_info(t.name) AS c
            WHERE t.type = 'table' AND t.name IN ('GroupPlayers', 'GameSessions', 'GameSessionPlayers',
                  'ArkNovaGameSessionPlayers', 'ManualGameSessions', 'ManualGameSessionPlayers')
            GROUP BY t.name ORDER BY t.name
            """).ToArrayAsync(Token);

        Assert.Equal([
            "ArkNovaGameSessionPlayers:Attractiveness,Conservation,GameSessionId#1,PlayerId#2,Reputation,SelectedZooPlanNumber",
            "GameSessionPlayers:GameSessionId#1,Order,Placement,PlayerId#2",
            "GameSessions:AdministrationDuration,EndedAt,GameId,GroupId,Id#1,ModifiedAt,PausedAt,PausedDuration,StartedAt,Status",
            "GroupPlayers:DefaultOrder,GroupId#1,PlayerId#2",
            "ManualGameSessionPlayers:GameSessionId#1,PlayerId#2,Points",
            "ManualGameSessions:CooperativeWon,GameSessionId#1,ScoringRulesSnapshot_AllowNegativePoints," +
                "ScoringRulesSnapshot_AllowTies,ScoringRulesSnapshot_PointsMode,ScoringRulesSnapshot_PointsResultMode," +
                "ScoringRulesSnapshot_ResultMode,SharedPoints"
        ], tables);
    }

    [Fact(DisplayName = "Game graphs share references and only tracked changes persist")]
    public async Task GameGraphsShareReferencesOnlyTrackedChangesPersistAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        GameSession first = await database.AddSessionAsync();
        await database.AddSessionAsync();
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        db.GameSessionPlayerColors.Add(new(first.Id, database.First.Id, PlayerColor.Blue));
        await db.SaveChangesAsync(Token);
        db.ChangeTracker.Clear();

        GameSession[] sessions = await db.GameSessions.ToArrayAsync(Token);
        Assert.Equal(2, sessions.Length);
        Assert.Equal(database.GameId, sessions[0].Game.Id);
        Assert.Same(sessions[0].Game, sessions[1].Game);
        Assert.Same(sessions[0].Group, sessions[1].Group);
        Assert.Empty(sessions[0].Group.Players);
        GameSessionPlayer[] shared = sessions.Select(session => session.Players.Single(player => player.PlayerId == database.First.Id)).ToArray();
        Assert.Equal(database.First, shared[0].Player);
        Assert.Same(shared[0].Player, shared[1].Player);
        Assert.Equal(PlayerColor.Blue, shared.Single(player => player.GameSessionId == first.Id).ColorSnapshot!.Color);
        Assert.Null(shared.Single(player => player.GameSessionId != first.Id).ColorSnapshot);
        Assert.Empty(db.ChangeTracker.Entries());
        shared[0].Player.Name = "Detached";
        Assert.Equal(0, await db.SaveChangesAsync(Token));

        GameSession reduced = await db.GameSessions.IgnoreAutoIncludes().SingleAsync(session => session.Id == first.Id, Token);
        Assert.Empty(reduced.Players);
        Player tracked = await db.Players.AsTracking().SingleAsync(player => player.Id == database.First.Id, Token);
        Assert.Equal(database.First.Name, tracked.Name);
        tracked.Name = "Tracked";
        Assert.Equal(1, await db.SaveChangesAsync(Token));
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Equal("Tracked", (await verify.Players.SingleAsync(player => player.Id == tracked.Id, Token)).Name);
        Assert.All(db.Model.GetEntityTypes(), type => {
            Assert.Null(type.BaseType);
            Assert.Null(type.FindProperty("Identity"));
        });
    }

    [Fact(DisplayName = "Unordered games reload without colors or changes to group defaults")]
    public async Task UnorderedGamesReloadWithoutColorsOrChangesGroupDefaultsAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        GameSession session;
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            Game game = new("without-colors", "Without colors", "WC", 1, 8);
            Group group = await db.Groups.Include(group => group.Players).SingleAsync(Token);
            session = new(game.Id, group.Id, DateTimeOffset.UtcNow,
                [database.Second.Id, database.First.Id], recordStartingOrder: false);
            group.ApplyStartingOrder(session);
            db.AddRange(game, session);
            await db.SaveChangesAsync(Token);
        }
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        GameSession stored = await verify.GameSessions.Include(session => session.Players).SingleAsync(Token);
        Assert.False(stored.HasStartingOrder);
        Assert.All(stored.Players, player => Assert.Null(player.Order));
        Assert.Equal(new[] { database.First.Id, database.Second.Id }, await verify.GroupPlayers.OrderBy(player => player.DefaultOrder)
            .Select(player => player.PlayerId).ToArrayAsync(Token));
        Assert.Empty(await verify.GameSessionPlayerColors.ToArrayAsync(Token));
        Assert.Empty(await verify.GroupGamePlayerColors.ToArrayAsync(Token));
    }

    [Theory(DisplayName = "Color constraints reject invalid references and duplicate colors")]
    [InlineData("group-outsider")]
    [InlineData("group-key")]
    [InlineData("session-key")]
    [InlineData("session-missing")]
    [InlineData("group-game")]
    [InlineData("group-duplicate")]
    [InlineData("session-outsider")]
    [InlineData("session-duplicate")]
    public async Task ColorConstraintsRejectInvalidReferencesAndDuplicateColorsAsync(string invalid) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        GameSession session = await database.AddSessionAsync();
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Player outsider = new("Outsider");
        db.Players.Add(outsider);
        db.GroupGamePlayerColors.Add(new(database.Group.Id, database.GameId, database.First.Id, PlayerColor.Blue));
        db.GameSessionPlayerColors.Add(new(session.Id, database.First.Id, PlayerColor.Blue));
        await db.SaveChangesAsync(Token);
        db.ChangeTracker.Clear();
        switch (invalid) {
            case "group-outsider":
                db.GroupGamePlayerColors.Add(new(database.Group.Id, database.GameId, outsider.Id, PlayerColor.Red));
                break;
            case "group-key":
                db.GroupGamePlayerColors.Add(new(database.Group.Id, database.GameId, database.First.Id, PlayerColor.Red));
                break;
            case "session-key":
                db.GameSessionPlayerColors.Add(new(session.Id, database.First.Id, PlayerColor.Red));
                break;
            case "session-missing":
                db.GameSessionPlayerColors.Add(new(Guid.NewGuid(), database.First.Id, PlayerColor.Red));
                break;
            case "group-game":
                db.GroupGamePlayerColors.Add(new(database.Group.Id, Guid.NewGuid(), database.Second.Id, PlayerColor.Red));
                break;
            case "group-duplicate":
                db.GroupGamePlayerColors.Add(new(database.Group.Id, database.GameId, database.Second.Id, PlayerColor.Blue));
                break;
            case "session-outsider":
                db.GameSessionPlayerColors.Add(new(session.Id, outsider.Id, PlayerColor.Red));
                break;
            default:
                db.GameSessionPlayerColors.Add(new(session.Id, database.Second.Id, PlayerColor.Blue));
                break;
        }
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));
    }

    [Fact(DisplayName = "Game colors are scoped independently of group defaults")]
    public async Task GameColorsAreScopedIndependentlyGroupDefaultsAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        GameSession first = await database.AddSessionAsync();
        GameSession second = await database.AddSessionAsync();
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            Game other = new("other", "Other", "O", 1, 8);
            db.Games.Add(other);
            db.GroupGamePlayerColors.AddRange(
                new(database.Group.Id, database.GameId, database.First.Id, PlayerColor.Blue),
                new(database.Group.Id, other.Id, database.Second.Id, PlayerColor.Blue));
            db.GameSessionPlayerColors.AddRange(new(first.Id, database.First.Id, PlayerColor.Blue),
                new(second.Id, database.Second.Id, PlayerColor.Blue));
            await db.SaveChangesAsync(Token);
            (await db.GroupGamePlayerColors.AsTracking().SingleAsync(color => color.GameId == database.GameId, Token)).DefaultColor = PlayerColor.Red;
            await db.SaveChangesAsync(Token);
        }
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.All(await verify.GameSessionPlayerColors.ToArrayAsync(Token), color => Assert.Equal(PlayerColor.Blue, color.Color));
        Assert.Equal(2, await verify.GroupGamePlayerColors.CountAsync(Token));
    }

    [Theory(DisplayName = "Schema rejects invalid color and order values")]
    [InlineData("UPDATE GroupGamePlayerColors SET DefaultColor = 0")]
    [InlineData("UPDATE GroupGamePlayerColors SET DefaultColor = 13")]
    [InlineData("UPDATE GameSessionPlayerColors SET Color = 0")]
    [InlineData("UPDATE GameSessionPlayerColors SET Color = 13")]
    [InlineData("UPDATE GameSessionPlayers SET \"Order\" = 0")]
    public async Task SchemaRejectsInvalidColorAndOrderValuesAsync(string sql) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        GameSession session = await database.AddSessionAsync();
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        db.GroupGamePlayerColors.Add(new(database.Group.Id, database.GameId, database.First.Id, PlayerColor.Blue));
        db.GameSessionPlayerColors.Add(new(session.Id, database.First.Id, PlayerColor.Blue));
        await db.SaveChangesAsync(Token);
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync(sql, Token));
    }
}
