using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Preparation;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Setup;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;

namespace BoardgameTracker.Application.Tests.Games.ArkNova.GameSessions.StartGameSession;

public sealed class StartArkNovaDefaultsTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static StartArkNovaGameSessionCommand Command(SliceDatabase database)
        => new(database.Group.Id, DateTimeOffset.UtcNow,
            [new(database.Second.Id, PlayerColor.Blue, 2),
             new(database.First.Id, PlayerColor.Red, 3)]);

    private static async Task SeedColorsAsync(SliceDatabase database) {
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        db.GroupGamePlayerDefaults.AddRange(
            new GroupGamePlayerDefaults(database.Group.Id, database.GameId, database.First.Id, PlayerColor.Blue, 1),
            new GroupGamePlayerDefaults(database.Group.Id, database.GameId, database.Second.Id, PlayerColor.Red, 2));
        await db.SaveChangesAsync(Token);
    }

    [Fact(DisplayName = "Consecutive starts update defaults and keep both historical snapshots")]
    public async Task ConsecutiveStartsUpdateDefaultsAndKeepBothHistoricalSnapshotsAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        await SeedColorsAsync(database);
        StartArkNovaGameSessionUseCase useCase = new(database);
        StartArkNovaGameSessionCommand first = Command(database);
        Guid firstId = await useCase.StartAsync(first, Token);
        await AssertDefaultsAsync(database, first);

        ArkNovaRunningGameSessionData? running = await new ArkNovaSessionQuery(database, TestGameContent.Create())
            .GetRunningAsync(firstId, Token);
        Assert.NotNull(running);
        Assert.Equal(database.Group, running.GameSession.Group);
        Assert.Equal(database.GameId, running.GameSession.Game.Id);
        Assert.Equal(first.Players.Select(player => player.PlayerId), running.GameSession.Players.Select(sessionPlayer => sessionPlayer.Player.Id));
        foreach (ArkNovaGameSessionPlayer anSessionPlayer in running.Players) {
            ArkNovaGameSessionSetupPlayer expected = first.Players.Single(player => player.PlayerId == anSessionPlayer.PlayerId);
            Assert.Same(running.GameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == anSessionPlayer.PlayerId), anSessionPlayer.SessionPlayer);
            Assert.Null(anSessionPlayer.SessionPlayer.Points);
            Assert.Equal(expected.Color, anSessionPlayer.SessionPlayer.Color!.Value);
            Assert.Equal(expected.SelectedZooPlanNumber, anSessionPlayer.SelectedZooPlanNumber);
            Assert.Equal(firstId, anSessionPlayer.GameSessionId);
        }

        EditGroupDetails? group = await new GroupsQuery(database).GetEditDetailsAsync(database.Group.Id, Token);
        Assert.Equal(new[] { database.First.Id, database.Second.Id }, group!.Group.Players.Select(groupPlayer => groupPlayer.PlayerId));
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            GameSession gameSession = await db.GameSessions.AsTracking().Include(gameSession => gameSession.Players).SingleAsync(Token);
            gameSession.BeginScoring(first.StartedAt.AddMinutes(10));
            gameSession.Players.First().Placement = 1;
            gameSession.Players.Last().Placement = 2;
            gameSession.Complete(first.StartedAt.AddMinutes(11));
            await db.SaveChangesAsync(Token);
        }

        ArkNovaPreparationData? preparation = await new ArkNovaPreparationQuery(database, TestGameContent.Create()).GetAsync(database.Group.Id, Token);
        Assert.NotNull(preparation!.LastGameSession);
        Assert.Equal(first.Players.Select(player => player.PlayerId), preparation.OrderedPlayers.Select(groupPlayer => groupPlayer.PlayerId));
        Assert.Equal(first.Players.Select(player => (PlayerColor?)player.Color), preparation.OrderedPlayers.Select(groupPlayer => (PlayerColor?)preparation.DefaultColorsByPlayerId[groupPlayer.PlayerId]));
        StartArkNovaGameSessionCommand second = first with { StartedAt = first.StartedAt.AddHours(1), Players = [first.Players[1], first.Players[0]] };
        second = second with { Players = [second.Players[0] with { Color = PlayerColor.Yellow }, second.Players[1] with { Color = PlayerColor.Black }] };
        Guid secondId = await useCase.StartAsync(second, Token);
        await AssertDefaultsAsync(database, second);
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        foreach ((Guid gameSessionId, StartArkNovaGameSessionCommand command) in new[] { (firstId, first), (secondId, second) }) {
            GameSessionPlayer[] sessionPlayers = await verify.GameSessionPlayers.AsNoTracking().Where(sessionPlayer => sessionPlayer.GameSessionId == gameSessionId)
                .OrderBy(sessionPlayer => sessionPlayer.Order).ToArrayAsync(Token);
            Assert.Equal(command.Players.Select(player => player.PlayerId), sessionPlayers.Select(sessionPlayer => sessionPlayer.PlayerId));
            Assert.Equal(new int?[] { 1, 2 }, sessionPlayers.Select(sessionPlayer => sessionPlayer.Order));
            ArkNovaGameSessionPlayer[] anSessionPlayers = await verify.ArkNovaGameSessionPlayers.AsNoTracking().Where(anSessionPlayer => anSessionPlayer.GameSessionId == gameSessionId).ToArrayAsync(Token);
            foreach (ArkNovaGameSessionSetupPlayer expected in command.Players) {
                ArkNovaGameSessionPlayer actualAnSessionPlayer = Assert.Single(anSessionPlayers, anSessionPlayer => anSessionPlayer.PlayerId == expected.PlayerId);
                Assert.Equal(expected.Color, sessionPlayers.Single(sessionPlayer => sessionPlayer.PlayerId == expected.PlayerId).Color);
                Assert.Equal(expected.SelectedZooPlanNumber, actualAnSessionPlayer.SelectedZooPlanNumber);
            }
        }
    }

    [Theory(DisplayName = "Start creates missing defaults and updates existing ones")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StartCreatesMissingDefaultsAndUpdatesExistingOnesAsync(bool partialDefaults) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        if (partialDefaults) {
            await using BoardgameTrackerDbContext db = database.CreateDbContext();
            db.GroupGamePlayerDefaults.Add(new(database.Group.Id, database.GameId, database.First.Id, PlayerColor.Blue));
            await db.SaveChangesAsync(Token);
        }
        StartArkNovaGameSessionCommand command = Command(database);
        await new StartArkNovaGameSessionUseCase(database).StartAsync(command, Token);
        await AssertDefaultsAsync(database, command);
    }

    [Fact(DisplayName = "A missing zoo plan row cannot shorten the shared roster")]
    public async Task RejectIncompleteParticipantsAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        Guid id = await new StartArkNovaGameSessionUseCase(database).StartAsync(Command(database), Token);
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        await db.ArkNovaGameSessionPlayers.Where(anSessionPlayer => anSessionPlayer.PlayerId == database.Second.Id).ExecuteDeleteAsync(Token);
        Assert.Equal(2, await db.GameSessionPlayers.CountAsync(Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ArkNovaSessionQuery(database, TestGameContent.Create()).GetRunningAsync(id, Token));
    }

    [Fact(DisplayName = "Removing the assignment after preparation clears defaults and blocks start")]
    public async Task RejectRemovedAssignmentAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        await SeedColorsAsync(database);
        ArkNovaPreparationQuery preparation = new(database, TestGameContent.Create());
        Assert.NotNull(await preparation.GetAsync(database.Group.Id, Token));
        StartArkNovaGameSessionCommand command = Command(database);
        await using (BoardgameTrackerDbContext db = database.CreateDbContext())
            Assert.Equal(1, await db.GroupGames.ExecuteDeleteAsync(Token));

        Assert.Null(await preparation.GetAsync(database.Group.Id, Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new StartArkNovaGameSessionUseCase(database).StartAsync(command, Token));
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Empty(await verify.GroupGamePlayerDefaults.ToArrayAsync(Token));
        Assert.Empty(await verify.GameSessions.ToArrayAsync(Token));
        Assert.Empty(await verify.ArkNovaGameSessionPlayers.ToArrayAsync(Token));
        await new BoardgameTracker.Application.Groups.AddGroupGameUseCase(database).AddGroupGameAsync(database.Group.Id, database.GameId, Token);
        var fresh = await preparation.GetAsync(database.Group.Id, Token);
        Assert.Empty(fresh!.DefaultColorsByPlayerId);
        Assert.Equal([database.First.Id, database.Second.Id], fresh.OrderedPlayers.Select(groupPlayer => groupPlayer.PlayerId));
    }

    public enum InvalidSetup {
        DuplicateColor,
        InvalidColor,
        MissingZooPlan,
        DifferentPlayers,
        DuplicatePlayer,
        NoPlayers
    }

    [Theory(DisplayName = "Invalid start keeps defaults and session inventory")]
    [InlineData(InvalidSetup.DuplicateColor, typeof(InvalidOperationException))]
    [InlineData(InvalidSetup.InvalidColor, typeof(ArgumentOutOfRangeException))]
    [InlineData(InvalidSetup.MissingZooPlan, typeof(InvalidOperationException))]
    [InlineData(InvalidSetup.DifferentPlayers, typeof(InvalidOperationException))]
    [InlineData(InvalidSetup.DuplicatePlayer, typeof(ArgumentException))]
    [InlineData(InvalidSetup.NoPlayers, typeof(ArgumentException))]
    public async Task InvalidStartKeepsDefaultsAndSessionInventoryAsync(InvalidSetup reason, Type expectedException) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        await SeedColorsAsync(database);
        StartArkNovaGameSessionCommand command = Command(database);
        ArkNovaGameSessionSetupPlayer player = command.Players[0];
        command = reason switch {
            InvalidSetup.DuplicateColor => command with { Players = [player with { Color = PlayerColor.Red }, command.Players[1]] },
            InvalidSetup.InvalidColor => command with { Players = [player with { Color = PlayerColor.Green }, command.Players[1]] },
            InvalidSetup.MissingZooPlan => command with { Players = [player with { SelectedZooPlanNumber = null }, command.Players[1]] },
            InvalidSetup.DifferentPlayers => command with { Players = [player with { PlayerId = Guid.NewGuid() }, command.Players[1]] },
            InvalidSetup.DuplicatePlayer => command with { Players = [player, command.Players[1] with { PlayerId = player.PlayerId }] },
            InvalidSetup.NoPlayers => command with { Players = [] },
            _ => throw new ArgumentOutOfRangeException(nameof(reason))
        };
        await Assert.ThrowsAsync(expectedException, () => new StartArkNovaGameSessionUseCase(database).StartAsync(command, Token));
        await AssertUnchangedAsync(database);
    }

    [Theory(DisplayName = "Persist failure rolls back all writes and allows retry")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PersistFailureRollsBackAllWritesAndAllowsRetryAsync(bool existingDefaults) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        if (existingDefaults)
            await SeedColorsAsync(database);
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            // Fail the child snapshot after defaults have been written and the session inserted.
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER fail_start BEFORE INSERT ON ArkNovaGameSessionPlayers BEGIN SELECT RAISE(ABORT, 'test start failure'); END", Token);
        }
        StartArkNovaGameSessionCommand command = Command(database);
        await Assert.ThrowsAsync<DbUpdateException>(() => new StartArkNovaGameSessionUseCase(database).StartAsync(command, Token));
        if (existingDefaults)
            await AssertUnchangedAsync(database);
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            Assert.Empty(await db.GameSessions.ToArrayAsync(Token));
            Assert.Empty(await db.GameSessionPlayers.ToArrayAsync(Token));
            Assert.Empty(await db.ArkNovaGameSessionPlayers.ToArrayAsync(Token));
            Assert.Empty(await db.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Color != null).ToArrayAsync(Token));
            Assert.Equal(new[] { database.First.Id, database.Second.Id }, await db.GroupPlayers.OrderBy(groupPlayer => groupPlayer.DefaultOrder).Select(groupPlayer => groupPlayer.PlayerId).ToArrayAsync(Token));
            if (!existingDefaults)
                Assert.Empty(await db.GroupGamePlayerDefaults.ToArrayAsync(Token));
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_start", Token);
        }
        await new StartArkNovaGameSessionUseCase(database).StartAsync(command, Token);
        await AssertDefaultsAsync(database, command);
    }

    private static async Task AssertUnchangedAsync(SliceDatabase database) {
        StartArkNovaGameSessionCommand initial = new(database.Group.Id, DateTimeOffset.UtcNow,
            [new(database.First.Id, PlayerColor.Blue, 1), new(database.Second.Id, PlayerColor.Red, 3)]);
        await AssertDefaultsAsync(database, initial);
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Assert.Empty(await db.GameSessions.ToArrayAsync(Token));
        Assert.Empty(await db.ArkNovaGameSessionPlayers.ToArrayAsync(Token));
        Assert.Empty(await db.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Color != null).ToArrayAsync(Token));
    }

    private static async Task AssertDefaultsAsync(SliceDatabase database, StartArkNovaGameSessionCommand command) {
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        GroupPlayer[] groupPlayers = await db.GroupPlayers.Where(groupPlayer => groupPlayer.GroupId == database.Group.Id).OrderBy(groupPlayer => groupPlayer.DefaultOrder).ToArrayAsync(Token);
        Assert.Equal(new[] { database.First.Id, database.Second.Id }, groupPlayers.Select(groupPlayer => groupPlayer.PlayerId));
        Assert.Equal(Enumerable.Range(1, command.Players.Count), groupPlayers.Select(groupPlayer => groupPlayer.DefaultOrder));
        GroupGamePlayerDefaults[] colors = await db.GroupGamePlayerDefaults.Where(player => player.GroupId == database.Group.Id).ToArrayAsync(Token);
        Assert.Equal(command.Players.Count, colors.Length);
        Assert.Equal([1, 2], colors.OrderBy(row => row.Order).Select(row => row.Order));
        Assert.Equal(command.Players.Select(player => player.PlayerId), colors.OrderBy(row => row.Order).Select(row => row.PlayerId));
        foreach (var player in command.Players)
            Assert.Equal(player.Color, Assert.Single(colors, actual => actual.PlayerId == player.PlayerId).Color);
    }
}
