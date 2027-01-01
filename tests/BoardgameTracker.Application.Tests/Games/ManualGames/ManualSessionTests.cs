using BoardgameTracker.App.Games.ManualGames.Features.GameSessions;
using System.Globalization;
using BoardgameTracker.Application.Games.ManualGames.History;
using BoardgameTracker.Application.History;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.App;
using BoardgameTracker.App.LiveGames;
using BoardgameTracker.Application.Tests.GameSessions;
using BoardgameTracker.App.Features.Games.ListGames;
using BoardgameTracker.App.Features.Groups.ListGroups;
using BoardgameTracker.App.Games.ManualGames;
using BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Preparation;
using BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Running;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games;
using BoardgameTracker.Application.Games.ManualGames;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Tests.Presentation;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Games.ManualGames;

public sealed class ManualSessionTests {
    [Fact(DisplayName = "Preparation forwards player identity and notifies changes to the draft position")]
    public void PreparationPlayerBinding() {
        Player player = new("Anna");
        ManualPreparationPlayerViewModel row = new(player);
        List<string?> changes = [];
        row.PropertyChanged += (_, change) => changes.Add(change.PropertyName);

        row.Position = 2;
        row.Color = PlayerColor.Blue;

        Assert.Equal(player.Id, row.PlayerId);
        Assert.Equal("Anna", player.Name);
        Assert.Equal("2", row.PositionText);
        Assert.Contains(nameof(row.PositionText), changes);
        Assert.Contains(nameof(row.ColorName), changes);
        player.Name = "Anne";
        Assert.Equal("Anne", row.Name);
    }

    [Fact(DisplayName = "Retrying scoring navigation preserves the end time")]
    public async Task RetryingScoringNavigationPreservesEndTimeAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        Guid id = await fixture.Start.StartAsync(await fixture.CommandAsync(), Token);
        ManualRunningViewModel model = new(fixture.Running, new(fixture.Database), new(fixture.Database), NullLogger<ManualRunningViewModel>.Instance);
        await model.LoadAsync(id, Token);
        Assert.True(await model.BeginScoringAsync(Token));
        ManualGameSession before = (await fixture.Running.GetAsync(id, Token))!;
        Assert.True(model.IsScoring);
        Assert.True(model.ShowEnd);
        Assert.True(model.CanEnd);
        Assert.Equal(AppResources.ResumeScoring, model.EndText);
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), fixture.Database);
        Shell.Current = shell;
        ManualGameSessionNavigationHandler handler = new(fixture.Running, new(fixture.Database, TimeProvider.System));
        shell.FailNextNavigation = NavigationFailurePoint.Before;
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.ContinueAsync(id));
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectRepeatedWrite BEFORE UPDATE ON GameSessions BEGIN SELECT RAISE(ABORT, 'test'); END;", Token);
        Assert.True(await model.BeginScoringAsync(Token));
        await handler.ContinueAsync(model.GameSessionId);
        Assert.Equal(ManualGameSessionNavigationHandler.PointsRoute, shell.Calls.Last().Route);
        Assert.Equal(id, shell.Calls.Last().Parameters[NavigationParameters.GameSessionId]);
        await using BoardgameTrackerDbContext verify = fixture.Database.CreateDbContext();
        GameSession saved = await verify.GameSessions.SingleAsync(Token);
        Assert.Equal(id, saved.Id);
        Assert.Equal(GameSessionStatus.Scoring, saved.Status);
        Assert.Equal(before.GameSession.GetTiming().EndedAt, saved.EndedAt);
        Assert.Equal(before.GameSession.GetTiming().StartedAt, saved.StartedAt);
        var page = AppPageHeaderTests.ReadPage("ManualRunningPage");
        var action = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Clicked") == "OnEndClicked");
        Assert.Equal("{Binding EndText}", (string?)action.Attribute("Text"));
        Assert.Equal("{Binding CanEnd}", (string?)action.Attribute("IsEnabled"));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private sealed record Fixture(SliceDatabase Database, Guid GameId, string Key, bool Order, bool Colors) : IAsyncDisposable {
        public Guid GroupId => Database.Group.Id;
        public ManualPreparationQuery Query => new(Database);
        public StartManualGameSessionUseCase Start => new(Database);
        public ManualSessionQuery Running => new(Database);
        public ManualPreparationViewModel ViewModel()
            => new(Query, Start, NullLogger<ManualPreparationViewModel>.Instance);

        public static async Task<Fixture> CreateAsync(bool order = true, bool colors = true, int maximum = 12) {
            SliceDatabase db = await SliceDatabase.CreateAsync();
            Guid id = await new ManualGameUseCase(db, new GameEnabledStoreFake()).SaveAsync(
                new(null, "Manual", "TAG", 1, maximum, new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, true, true, ManualPointsResultMode.Lowest, order, colors)), Token);
            await new AddGroupGameUseCase(db).AddGroupGameAsync(db.Group.Id, id, Token);
            await using BoardgameTrackerDbContext context = db.CreateDbContext();
            string key = (await context.Games.SingleAsync(game => game.Id == id, Token)).Key;
            return new(db, id, key, order, colors);
        }

        public async Task<StartManualGameSessionCommand> CommandAsync() {
            ManualPreparationData data = await Query.GetAsync(Key, GroupId, Token);
            return new(Key, GroupId, DateTimeOffset.UtcNow.AddMinutes(-70), data.Group.Players.Select((groupPlayer, index) =>
                new ManualStartingPlayer(groupPlayer.PlayerId, Order ? index + 1 : null, Colors ? (PlayerColor)(index + 1) : null)).ToArray());
        }

        public ValueTask DisposeAsync()
            => Database.DisposeAsync();
    }

    [Theory(DisplayName = "Starting writes snapshots and updates only captured defaults")]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task StartingWritesSnapshotsUpdatesOnlyCapturedDefaultsAsync(bool order, bool colors) {
        await using Fixture fixture = await Fixture.CreateAsync(order, colors);
        SliceDatabase database = fixture.Database;
        await using (BoardgameTrackerDbContext seed = database.CreateDbContext()) {
            seed.GroupGames.Add(GroupGame.Create(database.Group, await seed.Games.SingleAsync(game => game.Id == database.GameId, Token)));
            seed.GroupGamePlayerDefaults.AddRange(new(fixture.GroupId, fixture.GameId, database.First.Id, PlayerColor.Red, 1),
                new(fixture.GroupId, fixture.GameId, database.Second.Id, PlayerColor.Black, 2),
                new(fixture.GroupId, database.GameId, database.First.Id, PlayerColor.Yellow));
            await seed.SaveChangesAsync(Token);
        }
        StartManualGameSessionCommand command = await fixture.CommandAsync();
        command = command with { Players = command.Players.Reverse().Select((player, index) => player with { Order = order ? index + 1 : null }).ToArray() };
        Guid id = await fixture.Start.StartAsync(command, Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Start.StartAsync(command, Token));
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        GameSession gameSession = await verify.GameSessions.Include(gameSession => gameSession.Players).SingleAsync(Token);
        Assert.Equal(GameSessionStatus.Running, gameSession.Status);
        Assert.Equal(id, gameSession.Id);
        Assert.Equal(order, gameSession.HasStartingOrder);
        Assert.Equal(order ? command.Players.Select(player => player.PlayerId) : new[] { database.First.Id, database.Second.Id },
            order ? gameSession.Players.OrderBy(sessionPlayer => sessionPlayer.Order).Select(sessionPlayer => sessionPlayer.PlayerId)
                : await verify.GroupPlayers.OrderBy(groupPlayer => groupPlayer.DefaultOrder).Select(groupPlayer => groupPlayer.PlayerId).ToArrayAsync(Token));
        Assert.Equal([database.First.Id, database.Second.Id], await verify.GroupPlayers.OrderBy(groupPlayer => groupPlayer.DefaultOrder)
            .Select(groupPlayer => groupPlayer.PlayerId).ToArrayAsync(Token));
        Assert.Equal([1, 2], await verify.GroupGamePlayerDefaults.Where(row => row.GameId == fixture.GameId)
            .OrderBy(row => row.Order).Select(row => row.Order).ToArrayAsync(Token));
        if (!order)
            Assert.All(gameSession.Players, player => Assert.Null(player.Order));
        ManualGameSession manualSession = await verify.ManualGameSessions.SingleAsync(Token);
        Assert.Equal(id, manualSession.GameSessionId);
        Assert.Equal(new ScoringRulesSnapshot(ManualResultMode.Placements, ManualPointsMode.PerPlayer, true, true, ManualPointsResultMode.Lowest), manualSession.ScoringRulesSnapshot);
        Assert.Equal(colors ? 2 : 0, await verify.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Color != null).CountAsync(Token));
        var defaults = await verify.GroupGamePlayerDefaults.Where(color => color.GameId == fixture.GameId).ToDictionaryAsync(color => color.PlayerId, color => color.Color, Token);
        Assert.Equal(colors ? command.Players.Single(player => player.PlayerId == database.First.Id).Color : PlayerColor.Red, defaults[database.First.Id]);
        Assert.Equal(PlayerColor.Yellow, (await verify.GroupGamePlayerDefaults.SingleAsync(color => color.GameId == database.GameId, Token)).Color);
        (await verify.ManualGames.AsTracking().SingleAsync(Token)).SetConfiguration(new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual));
        await verify.SaveChangesAsync(Token);
        ManualGameSession resumed = (await fixture.Running.GetAsync(id, Token))!;
        Assert.Equal(manualSession.ScoringRulesSnapshot, resumed.ScoringRulesSnapshot);
        Assert.Equal(resumed.GameSessionId, resumed.GameSession.Id);
        Assert.Equal(fixture.GameId, resumed.GameSession.Game.Id);
        Assert.Equal(fixture.GroupId, resumed.GameSession.Group.Id);
        Assert.All(resumed.GameSession.Players, sessionPlayer => Assert.Equal(sessionPlayer.PlayerId, sessionPlayer.Player.Id));
        Assert.Equal(colors, resumed.OrderedSessionPlayers().All(sessionPlayer => sessionPlayer.Color != null));
        Assert.Equal(order, resumed.OrderedSessionPlayers().All(sessionPlayer => sessionPlayer.Order.HasValue));

        await new ManualRunningGameSessionUseCase(database).DiscardAsync(id, Token);
        var prepared = await fixture.Query.GetAsync(fixture.Key, fixture.GroupId, Token);
        Assert.Equal(order ? new[] { database.Second.Id, database.First.Id } : [database.First.Id, database.Second.Id],
            prepared.OrderedPlayers.Select(groupPlayer => groupPlayer.PlayerId));
        Assert.Equal(defaults[database.First.Id], prepared.DefaultColorsByPlayerId[database.First.Id]);
    }

    [Fact(DisplayName = "Group edits and other assignments keep independent orders and colors")]
    public async Task IsolateDefaultsAcrossGroupsAndGamesAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        SliceDatabase database = fixture.Database;
        Guid first = database.First.Id;
        Guid second = database.Second.Id;
        Guid other = await new ManualGameUseCase(database, new GameEnabledStoreFake()).SaveAsync(
            new(null, "Other", "O", 1, 12, new(CapturePlayerOrder: true, CapturePlayerColors: true)), Token);
        await new AddGroupGameUseCase(database).AddGroupGameAsync(fixture.GroupId, other, Token);
        Group another = new("Another", [first, second]);
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        db.Groups.Add(another);
        db.GroupGames.Add(GroupGame.Create(another, await db.Games.SingleAsync(game => game.Id == fixture.GameId, Token)));
        await db.SaveChangesAsync(Token);

        StartManualGameSessionCommand command = await fixture.CommandAsync();
        Guid id = await fixture.Start.StartAsync(command, Token);
        await new ManualRunningGameSessionUseCase(database).DiscardAsync(id, Token);
        Guid otherId = await fixture.Start.StartAsync(command with {
            GroupId = another.Id,
            Players = [new(second, 1, PlayerColor.Gray), new(first, 2, PlayerColor.Green)]
        }, Token);
        await new ManualRunningGameSessionUseCase(database).DiscardAsync(otherId, Token);
        await new EditGroupUseCase(database).UpdateGroupAsync(new(fixture.GroupId, "Edited", false,
            [second, first], [fixture.GameId, other]), Token);

        var original = await fixture.Query.GetAsync(fixture.Key, fixture.GroupId, Token);
        Assert.Equal([first, second], original.OrderedPlayers.Select(groupPlayer => groupPlayer.PlayerId));
        Assert.Equal(PlayerColor.Blue, original.DefaultColorsByPlayerId[first]);
        var independent = await fixture.Query.GetAsync(fixture.Key, another.Id, Token);
        Assert.Equal([second, first], independent.OrderedPlayers.Select(groupPlayer => groupPlayer.PlayerId));
        Assert.Equal(PlayerColor.Green, independent.DefaultColorsByPlayerId[first]);
        string otherKey = await db.Games.Where(game => game.Id == other).Select(game => game.Key).SingleAsync(Token);
        var fallback = await fixture.Query.GetAsync(otherKey, fixture.GroupId, Token);
        Assert.Equal([second, first], fallback.OrderedPlayers.Select(groupPlayer => groupPlayer.PlayerId));
        Assert.Empty(fallback.DefaultColorsByPlayerId);
    }

    public enum StartFailure {
        MissingGame,
        WrongModule,
        MissingGroup,
        ArchivedGroup,
        UnassignedGroup,
        BelowMinimum,
        AboveMaximum,
        Running,
        Scoring
    }

    [Theory(DisplayName = "Preparation and start recheck persisted preconditions")]
    [InlineData(StartFailure.MissingGame)]
    [InlineData(StartFailure.WrongModule)]
    [InlineData(StartFailure.MissingGroup)]
    [InlineData(StartFailure.ArchivedGroup)]
    [InlineData(StartFailure.UnassignedGroup)]
    [InlineData(StartFailure.BelowMinimum)]
    [InlineData(StartFailure.AboveMaximum)]
    [InlineData(StartFailure.Running)]
    [InlineData(StartFailure.Scoring)]
    public async Task PreparationAndStartRecheckPersistedPreconditionsAsync(StartFailure failure) {
        await using Fixture fixture = await Fixture.CreateAsync();
        StartManualGameSessionCommand command = await fixture.CommandAsync();
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext()) {
            if (failure == StartFailure.MissingGame)
                command = command with { GameKey = ManualGame.CreateKey() };
            if (failure == StartFailure.WrongModule)
                command = command with { GameKey = "ark-nova" };
            if (failure == StartFailure.MissingGroup)
                command = command with { GroupId = Guid.NewGuid() };
            if (failure == StartFailure.ArchivedGroup)
                (await db.Groups.AsTracking().SingleAsync(Token)).IsArchived = true;
            if (failure == StartFailure.UnassignedGroup)
                await db.GroupGames.ExecuteDeleteAsync(Token);
            if (failure is StartFailure.BelowMinimum or StartFailure.AboveMaximum) {
                var game = await db.Games.AsTracking().SingleAsync(game => game.Id == fixture.GameId, Token);
                game.SetMetadata(game.Name, game.BadgeText, failure == StartFailure.BelowMinimum ? 3 : 1, failure == StartFailure.AboveMaximum ? 1 : 12);
            }
            if (failure is StartFailure.Running or StartFailure.Scoring) {
                GameSession gameSession = new(fixture.GameId, fixture.GroupId, DateTimeOffset.UtcNow, [fixture.Database.First.Id, fixture.Database.Second.Id]);
                if (failure == StartFailure.Scoring)
                    gameSession.BeginScoring(gameSession.StartedAt);
                db.GameSessions.Add(gameSession);
            }
            await db.SaveChangesAsync(Token);
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Query.GetAsync(command.GameKey, command.GroupId, Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Start.StartAsync(command, Token));
        await using BoardgameTrackerDbContext verify = fixture.Database.CreateDbContext();
        Assert.Empty(await verify.ManualGameSessions.ToArrayAsync(Token));
        Assert.Empty(await verify.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Color != null).ToArrayAsync(Token));
    }

    [Theory(DisplayName = "Invalid draft start writes no session or defaults")]
    [InlineData("membership", typeof(InvalidOperationException))]
    [InlineData("duplicate-player", typeof(InvalidOperationException))]
    [InlineData("mixed-order", typeof(ArgumentException))]
    [InlineData("duplicate-order", typeof(ArgumentException))]
    [InlineData("duplicate-color", typeof(ArgumentException))]
    [InlineData("invalid-color", typeof(ArgumentOutOfRangeException))]
    [InlineData("changed-order-setting", typeof(InvalidOperationException))]
    [InlineData("changed-color-setting", typeof(InvalidOperationException))]
    public async Task InvalidDraftStartWritesNoSessionOrDefaultsAsync(string invalid, Type expectedException) {
        await using Fixture fixture = await Fixture.CreateAsync();
        StartManualGameSessionCommand command = await fixture.CommandAsync();
        ManualStartingPlayer first = command.Players[0];
        command = invalid switch {
            "membership" => command with { Players = [first with { PlayerId = Guid.NewGuid() }, command.Players[1]] },
            "duplicate-player" => command with { Players = [first, first] },
            "mixed-order" => command with { Players = [first with { Order = null }, command.Players[1]] },
            "duplicate-order" => command with { Players = [first, command.Players[1] with { Order = 1 }] },
            "duplicate-color" => command with { Players = [first, command.Players[1] with { Color = first.Color }] },
            "invalid-color" => command with { Players = [first with { Color = (PlayerColor)99 }, command.Players[1]] },
            _ => command
        };
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext()) {
            if (invalid.StartsWith("changed-", StringComparison.Ordinal))
                (await db.ManualGames.AsTracking().SingleAsync(Token)).SetConfiguration(new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual, invalid != "changed-order-setting", invalid != "changed-color-setting"));
            await db.SaveChangesAsync(Token);
        }
        await Assert.ThrowsAsync(expectedException, () => fixture.Start.StartAsync(command, Token));
        await using BoardgameTrackerDbContext verify = fixture.Database.CreateDbContext();
        Assert.Empty(await verify.GameSessions.ToArrayAsync(Token));
        Assert.Empty(await verify.ManualGameSessions.ToArrayAsync(Token));
        Assert.Empty(await verify.GroupGamePlayerDefaults.ToArrayAsync(Token));
        Assert.Equal(new[] { fixture.Database.First.Id, fixture.Database.Second.Id },
            await verify.GroupPlayers.OrderBy(groupPlayer => groupPlayer.DefaultOrder).Select(groupPlayer => groupPlayer.PlayerId).ToArrayAsync(Token));
    }

    [Fact(DisplayName = "A restricted palette preserves later valid defaults and rejects stale choices before writing")]
    public async Task RestrictedPaletteAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(maximum: 2);
        StartManualGameSessionCommand stale = await fixture.CommandAsync();
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext()) {
            db.GroupGamePlayerDefaults.AddRange(new(fixture.GroupId, fixture.GameId, fixture.Database.First.Id, PlayerColor.Red),
                new(fixture.GroupId, fixture.GameId, fixture.Database.Second.Id, PlayerColor.Blue));
            ManualGame manual = await db.ManualGames.AsTracking().SingleAsync(Token);
            manual.SetConfiguration(new(CapturePlayerOrder: true, CapturePlayerColors: true, AllowedColors: [PlayerColor.Gray, PlayerColor.Blue]));
            await db.SaveChangesAsync(Token);
        }

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => fixture.Start.StartAsync(stale, Token));
        ManualPreparationViewModel draft = fixture.ViewModel();
        await draft.LoadAsync(fixture.Key, fixture.GroupId, Token);
        Assert.Equal([PlayerColor.Gray, PlayerColor.Blue], draft.Players.Select(player => player.Color!.Value));
        draft.OpenColorPicker(draft.Players[0]);
        Assert.Equal(PlayerColor.Blue, Assert.Single(draft.Players[0].Actions!.Choices).Color);
        draft.SelectColor(PlayerColor.Red);
        Assert.Equal(PlayerColor.Gray, draft.Players[0].Color);
        draft.SelectColor(PlayerColor.Blue);
        Assert.Equal(PlayerColor.Gray, draft.Players[1].Color);
        Assert.Equal(PlayerColor.Red, (await fixture.Query.GetAsync(fixture.Key, fixture.GroupId, Token)).DefaultColorsByPlayerId[fixture.Database.First.Id]);
        Assert.NotNull(await draft.StartAsync(Token));
        await using BoardgameTrackerDbContext verify = fixture.Database.CreateDbContext();
        Assert.Equal(PlayerColor.Gray, (await verify.GroupGamePlayerDefaults.SingleAsync(row => row.PlayerId == fixture.Database.Second.Id, Token)).Color);
        (await verify.ManualGames.AsTracking().SingleAsync(Token)).SetConfiguration(new(AllowedColors: [PlayerColor.Red, PlayerColor.Yellow]));
        await verify.SaveChangesAsync(Token);
        Assert.Equal(PlayerColor.Gray, (await verify.GameSessionPlayers.SingleAsync(row => row.PlayerId == fixture.Database.Second.Id, Token)).Color);
    }

    [Fact(DisplayName = "Failed starts restore defaults and roll back snapshots")]
    public async Task FailedStartsRestoreDefaultsRollBackSnapshotsAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext()) {
            db.GroupGamePlayerDefaults.Add(new(fixture.GroupId, fixture.GameId, fixture.Database.First.Id, PlayerColor.Gray));
            await db.SaveChangesAsync(Token);
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectManualSession BEFORE INSERT ON ManualGameSessions BEGIN SELECT RAISE(ABORT, 'test'); END;", Token);
        }
        StartManualGameSessionCommand command = await fixture.CommandAsync();
        command = command with { Players = command.Players.Reverse().Select((player, index) => player with { Order = index + 1 }).ToArray() };
        await Assert.ThrowsAsync<DbUpdateException>(() => fixture.Start.StartAsync(command, Token));
        var draft = fixture.ViewModel();
        await draft.LoadAsync(fixture.Key, fixture.GroupId, Token);
        draft.Clock.StartOrResetCommand.Execute(null);
        draft.Clock.TogglePauseCommand.Execute(null);
        var snapshot = draft.Clock.Draft;
        Assert.Null(await draft.StartAsync(Token));
        Assert.Same(snapshot, draft.Clock.Draft);
        draft.Clock.StartOrResetCommand.Execute(null);
        Assert.Null(draft.Clock.Draft);
        Assert.True(draft.CanStart);
        await using BoardgameTrackerDbContext verify = fixture.Database.CreateDbContext();
        Assert.Empty(await verify.GameSessions.ToArrayAsync(Token));
        Assert.Empty(await verify.GameSessionPlayers.ToArrayAsync(Token));
        Assert.Empty(await verify.ManualGameSessions.ToArrayAsync(Token));
        Assert.Empty(await verify.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Color != null).ToArrayAsync(Token));
        Assert.Equal(PlayerColor.Gray, (await verify.GroupGamePlayerDefaults.SingleAsync(Token)).Color);
        Assert.Equal(fixture.Database.First.Id, (await verify.GroupPlayers.SingleAsync(groupPlayer => groupPlayer.DefaultOrder == 1, Token)).PlayerId);
    }

    [Fact(DisplayName = "Preparation edits remain local until start")]
    public async Task PreparationEditsRemainLocalUntilStartAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext()) {
            db.GroupGamePlayerDefaults.Add(new(fixture.GroupId, fixture.GameId, fixture.Database.Second.Id, PlayerColor.Blue));
            await db.SaveChangesAsync(Token);
        }
        ManualPreparationViewModel draft = fixture.ViewModel();
        await draft.LoadAsync(fixture.Key, fixture.GroupId, Token);
        Assert.Equal("TAG", draft.BadgeText);
        Assert.Equal(new PlayerColor?[] { PlayerColor.Yellow, PlayerColor.Blue }, draft.Players.Select(player => player.Color));
        Assert.False(draft.Players[0].CanMoveUp);
        Assert.False(draft.Players[^1].CanMoveDown);
        Guid[] original = draft.Players.Select(player => player.PlayerId).ToArray();
        draft.RotateOrder();
        Assert.Equal(original.Reverse(), draft.Players.Select(player => player.PlayerId));
        draft.Move(draft.Players[0], 1);
        Assert.Equal(original, draft.Players.Select(player => player.PlayerId));
        draft.RotateRandom(new SecondPlayerRandom());
        Assert.Equal(new[] { original[1], original[0] }, draft.Players.Select(player => player.PlayerId));
        var target = draft.Players[0];
        PlayerColor? previous = target.Color;
        var owner = draft.Players[1];
        draft.OpenColorPicker(target);
        Assert.Equal(11, target.Actions!.Choices.Count);
        Assert.DoesNotContain(target.Actions.Choices, choice => choice.Color == previous);
        Assert.True(draft.CanStart);
        draft.OpenColorPicker(target);
        Assert.False(target.Actions.IsOpen);
        draft.OpenColorPicker(target);
        draft.SelectColor(owner.Color!.Value);
        Assert.Equal(previous, owner.Color);
        Assert.True(draft.CanStart);
        await using BoardgameTrackerDbContext verify = fixture.Database.CreateDbContext();
        Assert.Empty(await verify.GameSessions.ToArrayAsync(Token));
        Assert.Equal(PlayerColor.Blue, (await verify.GroupGamePlayerDefaults.SingleAsync(Token)).Color);
        Assert.Equal(fixture.Database.First.Id, (await verify.GroupPlayers.SingleAsync(groupPlayer => groupPlayer.DefaultOrder == 1, Token)).PlayerId);
    }

    [Fact(DisplayName = "Unordered drafts sort by name and repeated starts reuse the game")]
    public async Task UnorderedDraftsSortByNameRepeatedStartsReuseGameAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(false, false);
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext()) {
            await db.GroupPlayers.ExecuteUpdateAsync(setters => setters.SetProperty(groupPlayer => groupPlayer.DefaultOrder, groupPlayer => groupPlayer.DefaultOrder + 1000), Token);
            await db.GroupPlayers.Where(groupPlayer => groupPlayer.PlayerId == fixture.Database.Second.Id).ExecuteUpdateAsync(setters => setters.SetProperty(groupPlayer => groupPlayer.DefaultOrder, 1), Token);
            await db.GroupPlayers.Where(groupPlayer => groupPlayer.PlayerId == fixture.Database.First.Id).ExecuteUpdateAsync(setters => setters.SetProperty(groupPlayer => groupPlayer.DefaultOrder, 2), Token);
        }
        ManualPreparationViewModel draft = fixture.ViewModel();
        await draft.LoadAsync(fixture.Key, fixture.GroupId, Token);
        Assert.Equal(new[] { "Anna", "Ben" }, draft.Players.Select(player => player.Name));
        Assert.All(draft.Players, player => {
            Assert.Null(player.Color);
            Assert.Null(player.Position);
            Assert.False(player.CanChooseColor);
        });
        draft.RotateOrder();
        draft.Move(draft.Players[0], 1);
        draft.OpenColorPicker(draft.Players[0]);
        Assert.False(draft.IsChoosingColor);
        Assert.Equal("Anna", draft.Players[0].Name);
        draft.Clock.StartOrResetCommand.Execute(null);
        draft.Clock.TogglePauseCommand.Execute(null);
        var paused = draft.Clock.Draft!;
        await draft.LoadAsync(fixture.Key, fixture.GroupId, Token);
        Assert.Same(paused, draft.Clock.Draft);
        Assert.True(paused.Timing.IsPaused);
        Guid? first = await draft.StartAsync(Token);
        Assert.False(draft.Clock.IsAvailable);
        await using var check = fixture.Database.CreateDbContext();
        var stored = await check.GameSessions.SingleAsync(Token);
        Assert.Null(stored.PausedAt);
        Assert.Equal(stored.ModifiedAt - paused.Timing.PausedAt, stored.PausedDuration);
        Assert.Equal(paused.Timing.PausedAt - paused.Timing.StartedAt - paused.Timing.PausedDuration, stored.AdministrationDuration);
        Assert.NotNull(first);
        Assert.Equal(first, await draft.StartAsync(Token));
        await using BoardgameTrackerDbContext verify = fixture.Database.CreateDbContext();
        Assert.Single(await verify.GameSessions.ToArrayAsync(Token));
        Assert.Equal(fixture.Database.Second.Id, (await verify.GroupPlayers.SingleAsync(groupPlayer => groupPlayer.DefaultOrder == 1, Token)).PlayerId);
    }

    [Fact(DisplayName = "Twelve players get distinct colors and a complete order")]
    public async Task TwelvePlayersGetDistinctColorsCompleteOrderAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        Guid group = await new CreateGroupUseCase(fixture.Database).CreateGroupAsync(new("Twelve",
            Enumerable.Range(1, 12).Select(index => new CreateGroupPlayerInput(null, "P" + index, false)).ToArray(), [fixture.GameId]), Token);
        ManualPreparationViewModel draft = fixture.ViewModel();
        await draft.LoadAsync(fixture.Key, group, Token);
        Assert.Equal(Enum.GetValues<PlayerColor>(), draft.Players.Select(player => player.Color!.Value));
        Guid? id = await draft.StartAsync(Token);
        Assert.NotNull(id);
        ManualGameSession manualSession = (await fixture.Running.GetAsync(id.Value, Token))!;
        Assert.Equal(Enumerable.Range(1, 12).Select(index => (int?)index), manualSession.OrderedSessionPlayers().Select(sessionPlayer => sessionPlayer.Order));
        Assert.Equal(12, manualSession.OrderedSessionPlayers().Select(sessionPlayer => sessionPlayer.Color).Distinct().Count());
    }

    [Theory(DisplayName = "History keeps seats within a rank while preview uses names and neither ranks by score")]
    [InlineData(ManualResultMode.Placements, 1, 1, "1. Ben (-2) · 1. Anna (0)", "1. Anna (0) · 1. Ben (-2)")]
    [InlineData(ManualResultMode.Winner, 1, 1, "Sieger: Ben (-2) · Sieger: Anna (0)", "Sieger: Anna (0) · Sieger: Ben (-2)")]
    [InlineData(ManualResultMode.Winner, null, 1, "Sieger: Anna (0) · Ben (-2)", "Sieger: Anna (0) · Ben (-2)")]
    [InlineData(ManualResultMode.None, null, null, "Ben (-2) · Anna (0)", "Anna (0) · Ben (-2)")]
    public async Task OrderCompactResultsAsync(ManualResultMode mode, int? benRank, int? annaRank, string history, string preview) {
        await using Fixture fixture = await Fixture.CreateAsync();
        ManualGameOptions options = new(mode, ManualPointsMode.PerPlayer, PointsResultMode: ManualPointsResultMode.Manual,
            CapturePlayerOrder: true);
        await SavePreviousResultAsync(fixture, fixture.GroupId, PreviousStart, options,
            [new(fixture.Database.Second.Id, -2, benRank), new(fixture.Database.First.Id, 0, annaRank)]);

        ManualPreparationViewModel draft = fixture.ViewModel();
        await draft.LoadAsync(fixture.Key, fixture.GroupId, Token);
        Assert.Equal(history, await HistoryTextAsync(fixture));
        Assert.Equal(preview, draft.LastSessionText);
    }

    [Theory(DisplayName = "The preview follows historical individual scoring modes")]
    [InlineData(ManualResultMode.None, ManualPointsMode.None, null, null, "", false)]
    [InlineData(ManualResultMode.None, ManualPointsMode.PerPlayer, null, null, "Anna (0) · Ben (-2)", false)]
    [InlineData(ManualResultMode.Winner, ManualPointsMode.None, 1, null, "Anna", true)]
    [InlineData(ManualResultMode.Winner, ManualPointsMode.PerPlayer, 1, null, "Sieger: Anna (0) · Ben (-2)", false)]
    [InlineData(ManualResultMode.Winner, ManualPointsMode.None, 1, 1, "Anna · Ben", true)]
    [InlineData(ManualResultMode.Winner, ManualPointsMode.PerPlayer, 1, 1, "Sieger: Anna (0) · Sieger: Ben (-2)", false)]
    [InlineData(ManualResultMode.Placements, ManualPointsMode.None, 1, 2, "1. Anna · 2. Ben", false)]
    [InlineData(ManualResultMode.Placements, ManualPointsMode.PerPlayer, 2, 1, "1. Ben (-2) · 2. Anna (0)", false)]
    [InlineData(ManualResultMode.Placements, ManualPointsMode.None, 1, 1, "1. Anna · 1. Ben", false)]
    [InlineData(ManualResultMode.Placements, ManualPointsMode.PerPlayer, 1, 1, "1. Anna (0) · 1. Ben (-2)", false)]
    public async Task PreviewsHistoricalIndividualResultsAsync(ManualResultMode resultMode, ManualPointsMode pointsMode,
        int? firstRank, int? secondRank, string expected, bool trophy) {
        await using Fixture fixture = await Fixture.CreateAsync(false, false);
        bool hasPoints = pointsMode == ManualPointsMode.PerPlayer;
        ManualGameOptions options = new(resultMode, pointsMode, hasPoints, true, ManualPointsResultMode.Manual, false, false);
        Guid sessionId = await SavePreviousResultAsync(fixture, fixture.GroupId, PreviousStart, options,
            [new(fixture.Database.First.Id, hasPoints ? 0 : null, firstRank),
             new(fixture.Database.Second.Id, hasPoints ? -2 : null, secondRank)]);
        ManualPreparationViewModel draft = fixture.ViewModel();

        await draft.LoadAsync(fixture.Key, fixture.GroupId, Token);

        Assert.Equal(sessionId, draft.LastGameSessionId);
        Assert.Equal(trophy, draft.LastSessionHasWinners);
        Assert.Equal(expected, draft.LastSessionText);
        string history = expected.Length == 0 ? "Anna · Ben" : trophy ? $"Sieger: {expected}" : expected;
        Assert.Equal(history, await HistoryTextAsync(fixture));
    }

    private static async Task<string> HistoryTextAsync(Fixture fixture) {
        CompletedGameSessionsQuery query = new(fixture.Database, [new ManualHistoryDetailsQuery()]);
        HistoryGameSession session = Assert.Single(await query.ListAsync(fixture.Key, fixture.GroupId, Token));
        Assert.Equal("TAG", session.BadgeText);
        Assert.Null(session.Details.PrimaryInformation);
        return CompactResultText.History(session);
    }

    [Theory(DisplayName = "The preview shows the team outcome and recorded cooperative points")]
    [InlineData(true, ManualPointsMode.None, null, "Gemeinsam gewonnen")]
    [InlineData(false, ManualPointsMode.None, null, "Gemeinsam verloren")]
    [InlineData(true, ManualPointsMode.Shared, 0, "Gemeinsam gewonnen (0)")]
    [InlineData(false, ManualPointsMode.Shared, -5, "Gemeinsam verloren (-5)")]
    [InlineData(true, ManualPointsMode.PerPlayer, null, "Gemeinsam gewonnen · Anna (0) · Ben (-2)")]
    [InlineData(false, ManualPointsMode.PerPlayer, null, "Gemeinsam verloren · Anna (0) · Ben (-2)")]
    public async Task PreviewsHistoricalCooperativeResultsAsync(bool won, ManualPointsMode pointsMode, int? shared, string expected) {
        await using Fixture fixture = await Fixture.CreateAsync(false, false);
        bool individual = pointsMode == ManualPointsMode.PerPlayer;
        ManualGameOptions options = new(ManualResultMode.Cooperative, pointsMode, true, false, ManualPointsResultMode.Manual, false, false);
        await SavePreviousResultAsync(fixture, fixture.GroupId, PreviousStart, options,
            [new(fixture.Database.First.Id, individual ? 0 : null, null),
             new(fixture.Database.Second.Id, individual ? -2 : null, null)], won, shared);
        ManualPreparationViewModel draft = fixture.ViewModel();

        await draft.LoadAsync(fixture.Key, fixture.GroupId, Token);

        string history = expected.Replace("Gemeinsam gewonnen", "Gewonnen").Replace("Gemeinsam verloren", "Verloren");
        Assert.Equal(history, await HistoryTextAsync(fixture));
        string[] expectedParts = expected.Split(" · ");
        string[] actualParts = draft.LastSessionText.Split(" · ");
        Assert.Equal(expectedParts[0], actualParts[0]);
        Assert.Equal(expectedParts.Skip(1).Order(), actualParts.Skip(1).Order());
        Assert.False(draft.LastSessionHasWinners);
    }

    [Fact(DisplayName = "A missing participant score stays absent from a partial historical result")]
    public async Task PreservesMissingHistoricalPointsAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(false, false);
        ManualGameOptions options = new(ManualResultMode.None, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Manual);
        await SavePreviousResultAsync(fixture, fixture.GroupId, PreviousStart, options,
            [new(fixture.Database.First.Id, 0, null), new(fixture.Database.Second.Id, null, null)]);
        ManualPreparationViewModel draft = fixture.ViewModel();

        await draft.LoadAsync(fixture.Key, fixture.GroupId, Token);

        Assert.Equal("Anna (0) · Ben", draft.LastSessionText);
    }

    [Fact(DisplayName = "The preview keeps full names and shared ranks for twelve participants")]
    public async Task PreservesLongNamesAndSharedRanksAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(false, false);
        string[] names = Enumerable.Range(1, 12).Select(index => $"Alexandra Elisabeth von Rosenberg {index:00}").ToArray();
        Guid group = await new CreateGroupUseCase(fixture.Database).CreateGroupAsync(new("Twelve",
            names.Select(name => new CreateGroupPlayerInput(null, name, false)).ToArray(), [fixture.GameId]), Token);
        ManualPreparationData setup = await fixture.Query.GetAsync(fixture.Key, group, Token);
        ManualGameOptions options = new(ManualResultMode.Placements, ManualPointsMode.None, false, true, ManualPointsResultMode.Manual, false, false);
        await SavePreviousResultAsync(fixture, group, PreviousStart, options, setup.Group.Players
            .OrderBy(groupPlayer => groupPlayer.Player.Name).Select((groupPlayer, index) => new ManualScoreInput(groupPlayer.PlayerId, null, index < 2 ? 1 : index + 1)).ToArray());
        ManualPreparationViewModel draft = fixture.ViewModel();

        await draft.LoadAsync(fixture.Key, group, Token);

        string[] expected = names.Select((name, index) => $"{(index < 2 ? "1" : (index + 1).ToString())}. {name}").ToArray();
        Assert.Equal(expected, draft.LastSessionText.Split(" · "));
        Assert.False(draft.LastSessionHasWinners);
    }

    [Theory(DisplayName = "The preview converts the stored start to a culture-specific local date and time")]
    [InlineData("de-DE", "21.12.2026 14:30")]
    [InlineData("en-GB", "21/12/2026 14:30")]
    public async Task FormatsLocalPreviousStartAsync(string culture, string expected) {
        await using Fixture fixture = await Fixture.CreateAsync(false, false);
        DateTime localStart = new(2026, 12, 21, 14, 30, 0, DateTimeKind.Local);
        DateTimeOffset storedStart = new DateTimeOffset(localStart).ToOffset(TimeSpan.FromHours(-5));
        ManualGameOptions options = new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual);
        await SavePreviousResultAsync(fixture, fixture.GroupId, storedStart, options,
            [new(fixture.Database.First.Id, null, null), new(fixture.Database.Second.Id, null, null)]);
        ManualPreparationViewModel draft = fixture.ViewModel();

        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            await draft.LoadAsync(fixture.Key, fixture.GroupId, Token);
        } finally {
            CultureInfo.CurrentCulture = previousCulture;
        }

        Assert.Equal(expected, draft.LastDate);
    }

    private static readonly DateTimeOffset PreviousStart = new(2026, 12, 21, 14, 30, 0, TimeSpan.Zero);

    private static async Task<Guid> SavePreviousResultAsync(Fixture fixture, Guid groupId, DateTimeOffset start,
        ManualGameOptions options, IReadOnlyList<ManualScoreInput> results, bool? won = null, int? sharedPoints = null) {
        await using BoardgameTrackerDbContext db = fixture.Database.CreateDbContext();
        ManualGame config = await db.ManualGames.AsTracking().SingleAsync(Token);
        config.SetConfiguration(options);
        GameSession gameSession = new(fixture.GameId, groupId, start, results.Select(result => result.PlayerId).ToArray(),
            recordStartingOrder: options.CapturePlayerOrder);
        foreach (GameSessionPlayer sessionPlayer in gameSession.Players)
            sessionPlayer.Placement = results.Single(result => result.PlayerId == sessionPlayer.PlayerId).Placement;
        gameSession.BeginScoring(start.AddHours(1));
        gameSession.Complete(start.AddHours(1));
        ManualGameSession history = new(gameSession, config);
        history.SetResult(won, sharedPoints);
        db.AddRange(gameSession, history);
        foreach (var result in results)
            gameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == result.PlayerId).Points = result.Points;

        // Current settings deliberately differ from the stored result snapshot.
        config.SetConfiguration(options.ResultMode == ManualResultMode.None
            ? new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Highest)
            : new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual));
        await db.SaveChangesAsync(Token);
        return gameSession.Id;
    }

    [Fact(DisplayName = "A manual preparation opens its historical result and keeps the running draft clock")]
    public async Task OpensPreviousManualResultAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(false, false);
        ManualPreparationViewModel empty = fixture.ViewModel();
        await empty.LoadAsync(fixture.Key, fixture.GroupId, Token);
        Assert.False(empty.HasLastGameSession);
        Assert.Null(empty.LastGameSessionId);
        Assert.Equal("Noch keine", empty.LastDate);
        Assert.Empty(empty.LastSessionText);
        Assert.False(empty.LastSessionHasWinners);

        ManualGameOptions options = new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual);
        Guid previousSessionId = await SavePreviousResultAsync(fixture, fixture.GroupId, PreviousStart, options,
            [new(fixture.Database.First.Id, null, null), new(fixture.Database.Second.Id, null, null)]);
        ManualPreparationViewModel draft = fixture.ViewModel();
        await draft.LoadAsync(fixture.Key, fixture.GroupId, Token);
        Assert.True(draft.HasLastGameSession);
        Assert.Equal(previousSessionId, draft.LastGameSessionId);
        Assert.Empty(draft.LastSessionText);
        Assert.False(draft.LastSessionHasWinners);
        draft.Clock.StartOrResetCommand.Execute(null);
        var players = draft.Players.ToArray();
        ManualGameSessionNavigationHandler handler = new(fixture.Running, new(fixture.Database, TimeProvider.System));

        await MainSectionNavigationTests.AssertHistoricalPreviewNavigationAsync(fixture.Database, handler,
            fixture.Key, previousSessionId, "ManualResultPage", draft.Clock);

        Assert.Equal(players, draft.Players.ToArray());
        Assert.False(draft.Clock.Timing!.Value.IsPaused);
    }

    [Fact(DisplayName = "Widget updates preserve player rows without showing an overlay")]
    public async Task WidgetUpdatesPreservePlayerRowsWithoutShowingOverlayAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        var db = fixture.Database;
        Guid id = await fixture.Start.StartAsync(await fixture.CommandAsync(), Token);
        LiveGameTests.Adapter adapter = new();
        LiveGameCoordinator host = new(new(new TestPreferences()), adapter, new(db), new(db),
            new(db, []), new MainSectionNavigationTests.SettingsStore(), [], NullLogger<LiveGameCoordinator>.Instance);
        ManualRunningViewModel running = new(fixture.Running, new(db), new(db), NullLogger<ManualRunningViewModel>.Instance, host);
        await running.LoadAsync(id, Token);
        await host.SelectAsync(id);
        var player = running.Players[0];
        bool overlay = false;
        running.PropertyChanged += (_, _) => overlay |= running.ShowBusyOverlay;
        Task refresh = Task.CompletedTask;
        host.TimingChanged += session => refresh = running.RefreshTimingAsync(session);
        var first = adapter.Current!.Reference;
        Assert.True(await host.HandleAsync(first, LiveGameAction.Pause));
        await refresh;
        Assert.True(running.Timing!.Value.IsPaused);
        adapter.BlockNextInspection();
        Task resume = running.TogglePauseCommand.ExecuteAsync(null);
        try {
            await adapter.WaitForInspectionAsync(resume);
            await running.RefreshTimingAsync(id);
        } finally {
            adapter.Release();
        }
        await resume;
        Assert.False(await host.HandleAsync(first, LiveGameAction.Pause));
        Assert.False(running.Timing!.Value.IsPaused);
        Assert.Equal(adapter.Current!.Reference.Timing, running.Timing);
        Assert.False(overlay);
        Assert.Same(player, running.Players[0]);
    }

    [Fact(DisplayName = "Running games resume scoring and require discard confirmation")]
    public async Task RunningGamesResumeScoringRequireDiscardConfirmationAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        Guid id = await fixture.Start.StartAsync(await fixture.CommandAsync(), Token);
        ManualRunningViewModel running = new(fixture.Running, new(fixture.Database), new(fixture.Database), NullLogger<ManualRunningViewModel>.Instance);
        await running.LoadAsync(id, Token);
        ManualGameSession original = (await fixture.Running.GetAsync(id, Token))!;
        Assert.Equal(original.GameSession.GetTiming(), running.Timing);
        Assert.Equal(TimeSpan.FromMinutes(90), running.Timing!.Value.GetNetDuration(original.GameSession.GetTiming().StartedAt.AddMinutes(90)));
        await running.TogglePauseCommand.ExecuteAsync(null);
        var player = running.Players[0];
        GameSessionTiming paused = running.Timing!.Value;
        Assert.False(running.ShowBusyOverlay);
        Assert.True(paused.IsPaused);
        Assert.NotNull(paused.PausedAt);
        TimeSpan firstPlayInterval = paused.PausedAt.Value - original.GameSession.StartedAt;
        Assert.Equal(firstPlayInterval, paused.GetNetDuration(paused.PausedAt.Value));
        Assert.Equal(firstPlayInterval, paused.GetNetDuration(paused.PausedAt.Value.AddHours(1)));
        await running.TogglePauseCommand.ExecuteAsync(null);
        Assert.False(running.Timing!.Value.IsPaused);
        Assert.Same(player, running.Players[0]);
        await running.TogglePauseCommand.ExecuteAsync(null);
        Assert.True(running.Timing!.Value.IsPaused);
        Assert.False(await running.DiscardAsync(false, Token));
        Assert.NotNull(await fixture.Running.GetAsync(id, Token));
        Assert.True(await running.BeginScoringAsync(Token));
        Assert.True(running.IsScoring);
        Assert.True(running.ShowEnd);
        Assert.Equal(AppResources.ResumeScoring, running.EndText);
        ManualGameSession scoring = (await fixture.Running.GetAsync(id, Token))!;
        Assert.Equal(GameSessionStatus.Scoring, scoring.GameSession.Status);
        Assert.NotNull(scoring.GameSession.GetTiming().EndedAt);
        await new ManualRunningGameSessionUseCase(fixture.Database).BeginScoringAsync(id, scoring.GameSession.GetTiming().EndedAt!.Value.AddHours(1), Token);
        Assert.Equal(scoring.GameSession.GetTiming().EndedAt, (await fixture.Running.GetAsync(id, Token))!.GameSession.GetTiming().EndedAt);
        await running.LoadAsync(id, Token);
        Assert.Equal(scoring.GameSession.GetTiming(), running.Timing);
        Assert.False(running.Timing!.Value.IsPaused);
        DateTimeOffset end = scoring.GameSession.EndedAt!.Value;
        TimeSpan expectedDuration = end - original.GameSession.StartedAt - scoring.GameSession.PausedDuration;
        Assert.Equal(expectedDuration, scoring.GameSession.GetTiming().GetNetDuration(end));
        Assert.Equal(expectedDuration, running.Timing.Value.GetNetDuration(end.AddHours(1)));
        Assert.Equal(original.ScoringRulesSnapshot, scoring.ScoringRulesSnapshot);
        Assert.Equal(original.OrderedSessionPlayers(), scoring.OrderedSessionPlayers());
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext()) {
            (await db.GameSessionPlayers.AsTracking().SingleAsync(sessionPlayer => sessionPlayer.GameSessionId == id && sessionPlayer.PlayerId == fixture.Database.First.Id, Token)).Points = 0;
            await db.SaveChangesAsync(Token);
        }
        Assert.True(await running.DiscardAsync(true, Token));
        Assert.Null(running.Timing);
        Assert.Null(await fixture.Running.GetAsync(id, Token));
        Assert.Null(await new GroupsQuery(fixture.Database).FindLatestOpenGameSessionForAssignedGroupAsync(fixture.Key, fixture.GroupId, Token));
        await using BoardgameTrackerDbContext verify = fixture.Database.CreateDbContext();
        Assert.Empty(await verify.GameSessionPlayers.ToArrayAsync(Token));
        Assert.Empty(await verify.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Color != null).ToArrayAsync(Token));
        Assert.Empty(await verify.ManualGameSessions.ToArrayAsync(Token));
        Assert.Empty(await verify.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Points != null).ToArrayAsync(Token));
        Assert.Equal(2, await verify.GroupGamePlayerDefaults.CountAsync(Token));
        Assert.Single(await verify.ManualGames.ToArrayAsync(Token));
        Assert.Single(await verify.Groups.ToArrayAsync(Token));
        Assert.Equal(2, await verify.Players.CountAsync(Token));
    }

    [Fact(DisplayName = "One handler resumes manual games with dynamic keys")]
    public async Task OneHandlerResumesManualGamesWithDynamicKeysAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        ManualGameSessionNavigationHandler handler = new(fixture.Running, new(fixture.Database, TimeProvider.System));
        Assert.True(handler.CanHandle(fixture.Key));
        Assert.True(handler.CanHandle(ManualGame.CreateKey()));
        Assert.False(handler.CanHandle("ark-nova"));
        MainSectionNavigationTests.SettingsStore settings = new();
        AppShell shell = MainSectionNavigationTests.CreateShell(settings, fixture.Database);
        Shell.Current = shell;
        GroupListViewModel groups = new(new(fixture.Database), new(fixture.Database), new(fixture.Database, new GameEnabledStoreFake()),
            NullLogger<GroupListViewModel>.Instance, new ShellNavigationService([handler], new(fixture.Database)), []);
        groups.SetGameContext(fixture.Key);
        await groups.LoadAsync(Token);
        Assert.Equal("TAG", groups.BadgeText);
        await groups.OpenGroupAsync(Assert.Single(groups.Groups, group => group.Id == fixture.GroupId));
        Assert.Equal("ManualPreparationPage", shell.Calls.Last().Route);
        Assert.Equal(fixture.Key, shell.Calls.Last().Parameters![NavigationParameters.GameKey]);
        Guid id = await fixture.Start.StartAsync(await fixture.CommandAsync(), Token);
        await groups.OpenGroupAsync(Assert.Single(groups.Groups));
        Assert.Equal("ManualRunningPage", shell.Calls.Last().Route);
        Assert.Equal(id, shell.Calls.Last().Parameters![NavigationParameters.GameSessionId]);
        await new ManualRunningGameSessionUseCase(fixture.Database).BeginScoringAsync(id, DateTimeOffset.UtcNow, Token);
        OpenGameSession open = (await new GameSessionsQuery(fixture.Database).GetOpenAsync(id, Token))!;
        await groups.OpenGroupAsync(Assert.Single(groups.Groups));
        Assert.Equal("ManualPointsPage", shell.Calls.Last().Route);
        await handler.ResumeAsync(shell, open);
        Assert.EndsWith("/ManualPointsPage", shell.Calls.Last().Route);
        Assert.Equal(id, settings.Value.LastGameSessionId);
        Assert.Equal(fixture.Key, settings.Value.SelectedGameKey);
        GamesViewModel games = new(new(fixture.Database, new GameEnabledStoreFake()), [handler], NullLogger<GamesViewModel>.Instance);
        await games.LoadAsync(Token);
        Assert.True(games.Games.Single(game => game.Key == fixture.Key).CanOpen);
        Assert.True(games.Games.First().HasOpenGameSessions);
        Assert.Empty(await new BoardgameTracker.Application.History.CompletedGameSessionsQuery(fixture.Database).ListAsync(cancellationToken: Token));
    }

    private sealed class SecondPlayerRandom : Random {
        public override int Next(int maxValue)
            => 1;
    }
}
