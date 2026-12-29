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
        db.GroupGamePlayerColors.AddRange(
            new GroupGamePlayerColor(database.Group.Id, database.GameId, database.First.Id, PlayerColor.Blue),
            new GroupGamePlayerColor(database.Group.Id, database.GameId, database.Second.Id, PlayerColor.Red));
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

        ArkNovaRunningGameSessionData? running = await new ArkNovaRunningGameSessionQuery(database, TestGameContent.Create())
            .GetAsync(firstId, Token);
        Assert.NotNull(running);
        Assert.Equal(database.Group, running.Session.Group);
        Assert.Equal(database.GameId, running.Session.Game.Id);
        Assert.Equal(first.Players.Select(player => player.PlayerId), running.Session.Players.Select(player => player.Player.Id));
        foreach (GameSessionPlayer participant in running.Session.Players) {
            ArkNovaGameSessionSetupPlayer expected = first.Players.Single(player => player.PlayerId == participant.PlayerId);
            Assert.Equal(expected.Color, participant.ColorSnapshot!.Color);
            Assert.Equal(expected.SelectedZooPlanNumber, participant.ArkNova!.SelectedZooPlanNumber);
            Assert.Equal(firstId, participant.ArkNova.GameSessionId);
        }

        // The general group query is shared by other games and sees the new global order.
        EditGroupDetails? group = await new GroupsQuery(database).GetEditDetailsAsync(database.Group.Id, Token);
        Assert.Equal(first.Players.Select(player => player.PlayerId), group!.Group.Players.Select(player => player.PlayerId));
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            GameSession session = await db.GameSessions.AsTracking().Include(session => session.Players).SingleAsync(Token);
            session.BeginScoring(first.StartedAt.AddMinutes(10));
            session.Players.First().Placement = 1;
            session.Players.Last().Placement = 2;
            session.Complete(first.StartedAt.AddMinutes(11));
            await db.SaveChangesAsync(Token);
        }

        ArkNovaPreparationData? preparation = await new ArkNovaPreparationQuery(database, TestGameContent.Create()).GetAsync(database.Group.Id, Token);
        Assert.NotNull(preparation!.LastGameSession);
        Assert.Equal(first.Players.Select(player => player.PlayerId), preparation.Group.Players.Select(player => player.PlayerId));
        Assert.Equal(first.Players.Select(player => (PlayerColor?)player.Color), preparation.Group.Players.Select(player => (PlayerColor?)preparation.DefaultColorsByPlayerId[player.PlayerId]));
        StartArkNovaGameSessionCommand second = first with { StartedAt = first.StartedAt.AddHours(1), Players = [first.Players[1], first.Players[0]] };
        second = second with { Players = [second.Players[0] with { Color = PlayerColor.Yellow }, second.Players[1] with { Color = PlayerColor.Black }] };
        Guid secondId = await useCase.StartAsync(second, Token);
        await AssertDefaultsAsync(database, second);
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        foreach ((Guid gameSessionId, StartArkNovaGameSessionCommand command) in new[] { (firstId, first), (secondId, second) }) {
            GameSessionPlayer[] players = await verify.GameSessionPlayers.AsNoTracking().Where(player => player.GameSessionId == gameSessionId)
                .OrderBy(player => player.Order).ToArrayAsync(Token);
            Assert.Equal(command.Players.Select(player => player.PlayerId), players.Select(player => player.PlayerId));
            Assert.Equal(new int?[] { 1, 2 }, players.Select(player => player.Order));
            GameSessionPlayerColor[] colors = await verify.GameSessionPlayerColors.Where(color => color.GameSessionId == gameSessionId).ToArrayAsync(Token);
            ArkNovaGameSessionPlayer[] details = await verify.ArkNovaGameSessionPlayers.AsNoTracking().Where(player => player.GameSessionId == gameSessionId).ToArrayAsync(Token);
            foreach (ArkNovaGameSessionSetupPlayer expected in command.Players) {
                ArkNovaGameSessionPlayer actual = Assert.Single(details, player => player.PlayerId == expected.PlayerId);
                Assert.Equal(expected.Color, colors.Single(color => color.PlayerId == expected.PlayerId).Color);
                Assert.Equal(expected.SelectedZooPlanNumber, actual.SelectedZooPlanNumber);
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
            db.GroupGamePlayerColors.Add(new(database.Group.Id, database.GameId, database.First.Id, PlayerColor.Blue));
            await db.SaveChangesAsync(Token);
        }
        StartArkNovaGameSessionCommand command = Command(database);
        await new StartArkNovaGameSessionUseCase(database).StartAsync(command, Token);
        await AssertDefaultsAsync(database, command);
    }

    [Fact(DisplayName = "Removing the assignment after preparation blocks start without changing defaults")]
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
        await AssertUnchangedAsync(database);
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
            Assert.Empty(await db.GameSessionPlayerColors.ToArrayAsync(Token));
            Assert.Equal(new[] { database.First.Id, database.Second.Id }, await db.GroupPlayers.OrderBy(player => player.DefaultOrder).Select(player => player.PlayerId).ToArrayAsync(Token));
            if (!existingDefaults)
                Assert.Empty(await db.GroupGamePlayerColors.ToArrayAsync(Token));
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
            Assert.Empty(await db.GameSessionPlayerColors.ToArrayAsync(Token));
    }

    private static async Task AssertDefaultsAsync(SliceDatabase database, StartArkNovaGameSessionCommand command) {
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        GroupPlayer[] members = await db.GroupPlayers.Where(player => player.GroupId == database.Group.Id).OrderBy(player => player.DefaultOrder).ToArrayAsync(Token);
        Assert.Equal(command.Players.Select(player => player.PlayerId), members.Select(player => player.PlayerId));
        Assert.Equal(Enumerable.Range(1, command.Players.Count), members.Select(player => player.DefaultOrder));
        GroupGamePlayerColor[] colors = await db.GroupGamePlayerColors.Where(player => player.GroupId == database.Group.Id).ToArrayAsync(Token);
        Assert.Equal(command.Players.Count, colors.Length);
        foreach (var player in command.Players)
            Assert.Equal(player.Color, Assert.Single(colors, actual => actual.PlayerId == player.PlayerId).DefaultColor);
    }
}
