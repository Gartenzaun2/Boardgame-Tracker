using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.App.Games.ArkNova.Navigation;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Preparation;
using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Preparation;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class ArkNovaPreparationTests {
    [Fact(DisplayName = "Preparation forwards player identity and notifies changes to the draft position")]
    public void PreparationPlayerBinding() {
        Player player = new("Anna");
        ArkNovaPreparationPlayerViewModel row = new(player, 1, PlayerColor.Red);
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

    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static ArkNovaPreparationViewModel Create(SliceDatabase db)
        => new(new ArkNovaPreparationQuery(db, TestGameContent.Create()), new StartArkNovaGameSessionUseCase(db), NullLogger<ArkNovaPreparationViewModel>.Instance);

    [Fact(DisplayName = "Preparation compares completed starts by instant and then ID within one game and group")]
    public async Task SelectsLatestCompletedSessionAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        ArkNovaPreparationQuery query = new(database, TestGameContent.Create());
        Assert.Null((await query.GetAsync(database.Group.Id, Token))!.LastGameSession);

        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Guid[] players = [database.First.Id, database.Second.Id];
        Group otherGroup = new("Visitors", players);
        Game otherGame = new("other", "Other", "O", 1, 4);
        db.AddRange(otherGroup, otherGame);

        DateTimeOffset start = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);
        Guid selectedId = Guid.Parse("10000000-0000-0000-0000-000000000001");
        AddCompleted(database.GameId, database.Group.Id, start, Guid.Parse("20000000-0000-0000-0000-000000000002"));
        AddCompleted(database.GameId, database.Group.Id, start.ToOffset(TimeSpan.FromHours(-5)), selectedId);
        AddCompleted(database.GameId, database.Group.Id, start.AddHours(-1).ToOffset(TimeSpan.FromHours(4)));
        AddCompleted(database.GameId, otherGroup.Id, start.AddDays(1));
        AddCompleted(otherGame.Id, database.Group.Id, start.AddDays(2));
        await db.SaveChangesAsync(Token);

        ArkNovaLastGameSession last = Assert.IsType<ArkNovaLastGameSession>((await query.GetAsync(database.Group.Id, Token))!.LastGameSession);
        Assert.Equal(selectedId, last.Id);
        Assert.Equal(start, last.StartedAt);
        Assert.Equal(2, last.Placements.Count);

        void AddCompleted(Guid gameId, Guid groupId, DateTimeOffset time, Guid? id = null) {
            GameSession gameSession = new(gameId, groupId, time, players, id);
            gameSession.BeginScoring(time.AddHours(1));
            db.Add(gameSession);
            foreach (GameSessionPlayer sessionPlayer in gameSession.Players) {
                sessionPlayer.Placement = sessionPlayer.PlayerId == database.First.Id ? 1 : 2;
                if (gameId == database.GameId)
                    db.Add(new ArkNovaGameSessionPlayer(sessionPlayer, 1));
            }
            gameSession.Complete(time.AddHours(2));
        }
    }

    [Fact(DisplayName = "Unarchiving permits preparation to retry")]
    public async Task UnarchivingPermitsPreparationRetryAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            Group group = await db.Groups.AsTracking().SingleAsync(Token);
            group.IsArchived = true;
            await db.SaveChangesAsync(Token);
        }

        ArkNovaPreparationViewModel vm = Create(database);
        await vm.LoadAsync(database.Group.Id, Token);
        Assert.True(vm.HasError);
        Assert.Equal(Guid.Empty, vm.GroupId);
        Assert.False(vm.CanStart);

        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            Group group = await db.Groups.AsTracking().SingleAsync(Token);
            group.IsArchived = false;
            await db.SaveChangesAsync(Token);
        }

        await vm.LoadAsync(database.Group.Id, Token);
        Assert.False(vm.HasError);
        Assert.Equal(database.Group.Id, vm.GroupId);
        Assert.Equal(2, vm.Players.Count);
    }

    [Fact(DisplayName = "A failed reload locks stale inputs until retry succeeds")]
    public async Task AFailedReloadLocksStaleInputsUntilRetrySucceedsAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        ArkNovaPreparationViewModel vm = Create(database);
        await vm.LoadAsync(database.Group.Id, Token);
        Choose(vm, 0, 1);
        Choose(vm, 1, 2);
        Assert.True(vm.CanStart);
        ArkNovaPreparationPlayerViewModel[] original = vm.Players.ToArray();

        await vm.LoadAsync(Guid.NewGuid(), Token);
        Assert.True(vm.HasError);
        Assert.False(vm.CanInteract);
        Assert.False(vm.CanStart);
        vm.RotateOrderCommand.Execute(null);
        vm.DrawZooPlansCommand.Execute(null);
        vm.OpenZooPlanPickerCommand.Execute(original[0]);
        Assert.Equal(original, vm.Players);
        Assert.False(vm.PlansDrawn);
        Assert.Equal(1, original[0].SelectedZooPlanNumber);
        Assert.Equal(ArkNovaPreparationSubdialog.None, vm.ActiveSubdialog);
        Assert.Null(await vm.StartAsync(Token));

        await vm.LoadAsync(database.Group.Id, Token);
        Assert.True(vm.CanInteract);
        Assert.False(vm.HasError);
        vm.RotateOrderCommand.Execute(null);
        Assert.Equal(database.Second.Id, vm.Players[0].PlayerId);
    }

    [Fact(DisplayName = "Preparation uses group defaults instead of historical order and colors")]
    public async Task PreparationUsesGroupDefaultsInsteadHistoricalOrderColorsAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        StartArkNovaGameSessionCommand command = new(database.Group.Id, DateTimeOffset.UtcNow.AddHours(-2),
            [new(database.First.Id, PlayerColor.Red, 1), new(database.Second.Id, PlayerColor.Black, 3)]);
        Guid previousSessionId = await new StartArkNovaGameSessionUseCase(database).StartAsync(command, Token);
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            GameSession gameSession = await db.GameSessions.AsTracking().SingleAsync(Token);
            gameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == database.First.Id).Placement = 1;
            gameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == database.Second.Id).Placement = 2;
            gameSession.BeginScoring(DateTimeOffset.UtcNow.AddHours(-1));
            gameSession.Complete(DateTimeOffset.UtcNow);
            var colors = await db.GroupGamePlayerDefaults.AsTracking().ToArrayAsync(Token);
            colors.Single(player => player.PlayerId == database.First.Id).Color = PlayerColor.Yellow;
            db.GroupGamePlayerDefaults.Remove(colors.Single(player => player.PlayerId == database.Second.Id));
            await db.SaveChangesAsync(Token);
        }
        ArkNovaPreparationViewModel vm = Create(database);
        await vm.LoadAsync(database.Group.Id, Token);
        Assert.False(vm.HasError);
        Assert.Equal(new[] { database.First.Id, database.Second.Id }, vm.Players.Select(player => player.PlayerId));
        Assert.Equal(new[] { PlayerColor.Yellow, PlayerColor.Blue }, vm.Players.Select(player => player.Color));
        Assert.Contains(database.Second.Name, vm.LastGameSessionText);
        Assert.True(vm.HasLastGameSession);
        Assert.Equal(previousSessionId, vm.LastGameSessionId);
        Assert.False(vm.CanStart);

        vm.DrawZooPlans();
        vm.RotateOrder();
        ArkNovaPreparationPlayerViewModel first = vm.Players[0];
        vm.SelectZooPlan(first, 1);
        int? plan = first.SelectedZooPlanNumber;
        vm.Clock.StartOrResetCommand.Execute(null);
        vm.Clock.TogglePauseCommand.Execute(null);
        ArkNovaGameSessionNavigationHandler handler = new(new(database, TestGameContent.Create()));

        await MainSectionNavigationTests.AssertHistoricalPreviewNavigationAsync(database, handler,
            ArkNovaGame.Key, previousSessionId, "ArkNovaResultPage", vm.Clock);

        Assert.Same(first, vm.Players[0]);
        Assert.True(vm.PlansDrawn);
        Assert.Equal(plan, first.SelectedZooPlanNumber);
        Assert.True(vm.Clock.Timing!.Value.IsPaused);
    }

    [Theory(DisplayName = "Filling missing colors protects later valid defaults")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FillingMissingColorsProtectsLaterValidDefaultsAsync(bool invalid) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            db.GroupGamePlayerDefaults.Add(new(database.Group.Id, database.GameId, database.Second.Id, PlayerColor.Blue));
            if (invalid) {
                db.GroupGamePlayerDefaults.Add(new(database.Group.Id, database.GameId, database.First.Id, PlayerColor.Red));
                await db.SaveChangesAsync(Token);
                await db.Database.ExecuteSqlRawAsync("UPDATE GroupGamePlayerDefaults SET Color = 5 WHERE PlayerId = {0}", [database.First.Id], Token);
            } else
                await db.SaveChangesAsync(Token);
        }
        ArkNovaPreparationViewModel vm = Create(database);
        await vm.LoadAsync(database.Group.Id, Token);
        Assert.False(vm.HasError);
        Assert.Equal(new[] { PlayerColor.Yellow, PlayerColor.Blue }, vm.Players.Select(player => player.Color));
    }

    [Fact(DisplayName = "Cancelling preparation discards validated plan and color changes")]
    public async Task CancellingPreparationDiscardsValidatedPlanColorChangesAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        ArkNovaPreparationViewModel vm = Create(database);
        await vm.LoadAsync(database.Group.Id, Token);
        Assert.Null(vm.LastGameSessionId);
        Assert.False(vm.HasLastGameSession);
        vm.RotateOrder();
        vm.DrawZooPlans();
        Assert.False(vm.CanStart);
        vm.SelectZooPlan(vm.Players[0], 1);
        Assert.False(vm.CanStart);
        vm.SelectZooPlan(vm.Players[1], 2);
        Assert.True(vm.CanStart);
        PlayerColor previous = vm.Players[0].Color;
        vm.SetColor(vm.Players[0], vm.Players[1].Color);
        Assert.Equal(previous, vm.Players[1].Color);
        Assert.True(vm.CanStart);
        vm.Players[0].Color = vm.Players[1].Color;
        Assert.False(vm.CanStart);
        Assert.Null(await vm.StartAsync(Token));
        vm.SetColor(vm.Players[0], PlayerColor.Green);
        Assert.False(vm.CanStart);
        Assert.Null(await vm.StartAsync(Token));
        vm.SetColor(vm.Players[0], PlayerColor.Black);
        Assert.True(vm.CanStart);
        vm.ToggleColorPicker(vm.Players[0]);
        Assert.Equal(new[] { PlayerColor.Blue, PlayerColor.Yellow, PlayerColor.Red }.Order(),
            vm.Players[0].Actions!.Choices.Select(option => option.Color).Order());

        // Leaving the draft and loading a fresh one never calls the start use case.
        ArkNovaPreparationViewModel reopened = Create(database);
        await reopened.LoadAsync(database.Group.Id, Token);
        Assert.Equal(new[] { database.First.Id, database.Second.Id }, reopened.Players.Select(player => player.PlayerId));
        Assert.Equal(new[] { PlayerColor.Blue, PlayerColor.Yellow }, reopened.Players.Select(player => player.Color));
        Assert.All(reopened.Players, player => Assert.False(player.HasZooPlans));
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Assert.Empty(await db.GroupGamePlayerDefaults.ToArrayAsync(Token));
        Assert.Empty(await db.GameSessions.ToArrayAsync(Token));
        Assert.Equal(new[] { database.First.Id, database.Second.Id }, await db.GroupPlayers.OrderBy(groupPlayer => groupPlayer.DefaultOrder).Select(groupPlayer => groupPlayer.PlayerId).ToArrayAsync(Token));
    }

    [Fact(DisplayName = "Random starts preserve cyclic order after manual moves")]
    public async Task RandomStartsPreserveCyclicOrderAfterManualMovesAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        ArkNovaPreparationViewModel vm = Create(database);
        await vm.LoadAsync(database.Group.Id, Token);
        vm.Players.Add(new(new Player("Clara"), 3, PlayerColor.Red));
        vm.Players.Add(new(new Player("David"), 4, PlayerColor.Black));
        ArkNovaPreparationPlayerViewModel[] original = vm.Players.ToArray();
        vm.RotateOrder();
        Assert.Equal(new[] { original[1], original[2], original[3], original[0] }, vm.Players);
        vm.MovePlayer(original[0], -1);
        Assert.Equal(new[] { original[1], original[2], original[0], original[3] }, vm.Players);
        vm.MovePlayer(original[1], 1);
        ArkNovaPreparationPlayerViewModel[] beforeRandom = vm.Players.ToArray();
        vm.RotateToRandomStartingPlayer();
        int start = Array.IndexOf(beforeRandom, vm.Players[0]);
        Assert.Equal(Enumerable.Range(0, 4).Select(index => beforeRandom[(start + index) % 4]), vm.Players);
        Assert.Equal(new[] { 1, 2, 3, 4 }, vm.Players.Select(player => player.Position));
        Assert.False(vm.Players[0].CanMoveUp);
        Assert.False(vm.Players[^1].CanMoveDown);
        Assert.All(vm.Players.Skip(1), player => Assert.True(player.CanMoveUp));
        Assert.All(vm.Players.Take(3), player => Assert.True(player.CanMoveDown));
    }

    [Fact(DisplayName = "Preparation reuses the order and colors from the last start")]
    public async Task PreparationReusesOrderColorsFromLastStartAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        ArkNovaPreparationViewModel vm = Create(database);
        await vm.LoadAsync(database.Group.Id, Token);
        vm.Clock.StartOrResetCommand.Execute(null);
        var started = vm.Clock.Draft!;
        Assert.Null(await vm.StartAsync(Token));
        Assert.Same(started, vm.Clock.Draft);
        vm.RotateOrder();
        vm.SetColor(vm.Players[0], PlayerColor.Red);
        vm.SetColor(vm.Players[1], PlayerColor.Black);
        vm.DrawZooPlans();
        foreach (var player in vm.Players)
            vm.SelectZooPlan(player, 1);
        Assert.NotNull(await vm.StartAsync(Token));
        Assert.False(vm.HasError);
        Assert.Null(vm.Clock.Draft);
        await using BoardgameTrackerDbContext saved = database.CreateDbContext();
        GameSession gameSession = await saved.GameSessions.SingleAsync(Token);
        Assert.Equal(started.Timing.StartedAt, gameSession.StartedAt);
        Assert.Equal(gameSession.ModifiedAt - gameSession.StartedAt, gameSession.AdministrationDuration);
        await using (BoardgameTrackerDbContext finish = database.CreateDbContext()) {
            GameSession running = await finish.GameSessions.AsTracking().SingleAsync(Token);
            running.BeginScoring(running.StartedAt.AddMinutes(10));
            foreach (var sessionPlayer in running.Players)
                sessionPlayer.Placement = 1;
            running.Complete(running.StartedAt.AddMinutes(11));
            await finish.SaveChangesAsync(Token);
        }
        ArkNovaPreparationViewModel next = Create(database);
        await next.LoadAsync(database.Group.Id, Token);
        Assert.Equal(vm.Players.Select(player => player.PlayerId), next.Players.Select(player => player.PlayerId));
        Assert.Equal(vm.Players.Select(player => player.Color), next.Players.Select(player => player.Color));
        Assert.False(next.PlansDrawn);
    }

    private static void Choose(ArkNovaPreparationViewModel vm, int playerIndex, int number) {
        vm.OpenZooPlanPicker(vm.Players[playerIndex]);
        vm.SelectManualZooPlan(vm.ZooPlanOptions.Single(option => option.Number == number));
    }

    [Theory(DisplayName = "Manual plan selection changes only the target and marks duplicates")]
    [InlineData(1, "zoo_plan_01.png", "1")]
    [InlineData(15, "ark_zoo_plan_turnier.png", "Turnier")]
    [InlineData(16, "ark_zoo_plan_0.png", "0")]
    [InlineData(17, "ark_zoo_plan_a.png", "A")]
    public async Task ManualPlanSelectionChangesOnlyTargetMarksDuplicatesAsync(int number, string icon, string label) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        ArkNovaPreparationViewModel vm = Create(database);
        await vm.LoadAsync(database.Group.Id, Token);
        Assert.All(vm.Players, player => {
            Assert.Null(player.SelectedZooPlanNumber);
            Assert.True(player.CanChooseManualZooPlan);
        });
        vm.OpenZooPlanPicker(vm.Players[0]);
        Assert.Equal(Enumerable.Range(1, 17), vm.ZooPlanOptions.Select(option => option.Number));
        Assert.False(vm.CanInteract);
        vm.CloseZooPlanPicker();
        Assert.Null(vm.Players[0].SelectedZooPlanNumber);
        Choose(vm, 0, number);
        Assert.Equal(ArkNovaPreparationSubdialog.None, vm.ActiveSubdialog);
        Assert.False(vm.CanStart);
        Assert.Equal(icon, vm.Players[0].ManualZooPlanIconSource);
        Assert.Equal(label, vm.Players[0].ManualZooPlanLabel);
        Assert.True(vm.Players[0].HasManualZooPlan);
        Assert.False(vm.Players[0].CanChooseManualZooPlan);
        vm.OpenZooPlanPicker(vm.Players[1]);
        ArkNovaManualZooPlanOptionViewModel option = vm.ZooPlanOptions.Single(option => option.Number == number);
        Assert.True(option.IsAssignedToOtherPlayer);
        Assert.False(option.IsSelected);
        vm.SelectManualZooPlan(option);
        Assert.True(vm.CanStart);
        vm.OpenZooPlanPicker(vm.Players[0]);
        option = vm.ZooPlanOptions.Single(option => option.Number == number);
        Assert.True(option.IsAssignedToOtherPlayer);
        Assert.True(option.IsSelected);
        Assert.Contains(BoardgameTracker.App.Resources.Localization.AppResources.ZooPlanAssignedToOtherPlayer, option.Description);
        vm.SelectManualZooPlan(vm.ZooPlanOptions.Single(option => option.Number == 2));
        Assert.Equal(2, vm.Players[0].SelectedZooPlanNumber);
        Assert.Equal(number, vm.Players[1].SelectedZooPlanNumber);
        Assert.True(vm.CanStart);
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Assert.Empty(await db.ArkNovaGameSessionPlayers.ToArrayAsync(Token));
    }

    [Theory(DisplayName = "Repeated plans reopen with only the selected plan")]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(17)]
    public async Task RepeatedPlansReopenWithOnlySelectedPlanAsync(int number) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        ArkNovaPreparationViewModel vm = Create(database);
        await vm.LoadAsync(database.Group.Id, Token);
        Choose(vm, 0, number);
        Choose(vm, 1, number);
        Guid? id = await vm.StartAsync(Token);
        Assert.NotNull(id);
        Assert.False(vm.HasError);
        ArkNovaRunningGameSessionData? running = await new ArkNovaSessionQuery(database, TestGameContent.Create())
            .GetRunningAsync(id.Value, Token);
        Assert.All(running!.Players, player => Assert.Equal(number, player.SelectedZooPlanNumber));
        Assert.All(running.Players, player => Assert.DoesNotContain("[missing:", running.ZooPlanNamesByNumber[player.SelectedZooPlanNumber]));
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Assert.All(await db.ArkNovaGameSessionPlayers.ToArrayAsync(Token), player => Assert.Equal(number, player.SelectedZooPlanNumber));
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('ArkNovaGameSessionPlayers') WHERE name IN ('ZooPlanOption1Number', 'ZooPlanOption2Number')";
        Assert.Equal(0L, await command.ExecuteScalarAsync(Token));
    }

    [Fact(DisplayName = "Drawing replaces manual choices and locks further selection")]
    public async Task DrawingReplacesManualChoicesLocksFurtherSelectionAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        ArkNovaPreparationViewModel vm = Create(database);
        await vm.LoadAsync(database.Group.Id, Token);
        Choose(vm, 0, 17);
        Choose(vm, 1, 17);
        vm.OpenZooPlanPicker(vm.Players[0]);
        ArkNovaPreparationPlayerViewModel[] order = vm.Players.ToArray();
        vm.RotateOrderCommand.Execute(null);
        Assert.Equal(order, vm.Players);
        ArkNovaManualZooPlanOptionViewModel stale = vm.ZooPlanOptions[0];
        vm.DrawZooPlans();
        Assert.True(vm.PlansDrawn);
        Assert.Equal(ArkNovaPreparationSubdialog.None, vm.ActiveSubdialog);
        Assert.False(vm.CanStart);
        Assert.All(vm.Players, player => {
            Assert.Null(player.SelectedZooPlanNumber);
            Assert.True(player.HasZooPlans);
            Assert.False(player.CanChooseManualZooPlan);
            Assert.False(player.HasManualZooPlan);
            Assert.InRange(player.ZooPlanOption1!.Number, 1, 14);
            Assert.InRange(player.ZooPlanOption2!.Number, 1, 14);
        });
        Assert.Equal(4, vm.Players.SelectMany(player => new[] { player.ZooPlanOption1!.Number, player.ZooPlanOption2!.Number }).Distinct().Count());
        vm.OpenZooPlanPicker(vm.Players[0]);
        Assert.Equal(ArkNovaPreparationSubdialog.None, vm.ActiveSubdialog);
        vm.SelectManualZooPlan(stale);
        Assert.Null(vm.Players[0].SelectedZooPlanNumber);
        vm.SelectZooPlan(vm.Players[0], 3);
        Assert.Null(vm.Players[0].SelectedZooPlanNumber);
        foreach (ArkNovaPreparationPlayerViewModel player in vm.Players)
            vm.SelectZooPlan(player, 1);
        Assert.True(vm.CanStart);
        vm.DrawZooPlans();
        Assert.All(vm.Players, player => Assert.Null(player.SelectedZooPlanNumber));
        Assert.False(vm.CanStart);
        await vm.LoadAsync(database.Group.Id, Token);
        Assert.False(vm.PlansDrawn);
        Assert.All(vm.Players, player => Assert.True(player.CanChooseManualZooPlan));
        Choose(vm, 0, 15);
        Assert.Equal(15, vm.Players[0].SelectedZooPlanNumber);
    }

    [Fact(DisplayName = "The initial draw notifies bindings to hide manual actions")]
    public async Task TheInitialDrawNotifiesBindingsHideManualActionsAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        ArkNovaPreparationViewModel vm = Create(database);
        await vm.LoadAsync(database.Group.Id, Token);
        Dictionary<Guid, bool> visibleButtons = vm.Players.ToDictionary(player => player.PlayerId, player => player.CanChooseManualZooPlan);
        foreach (ArkNovaPreparationPlayerViewModel player in vm.Players) {
            player.PropertyChanged += (_, change) => {
                if (change.PropertyName == nameof(player.CanChooseManualZooPlan))
                    visibleButtons[player.PlayerId] = player.CanChooseManualZooPlan;
            };
        }
        vm.DrawZooPlans();
        Assert.All(visibleButtons.Values, visible => Assert.False(visible));
    }
}
