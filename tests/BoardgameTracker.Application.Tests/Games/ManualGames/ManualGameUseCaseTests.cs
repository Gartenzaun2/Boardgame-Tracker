using BoardgameTracker.Application.Tests.Presentation;
using BoardgameTracker.App.Features.Games.ListGames;
using BoardgameTracker.App.Games.ManualGames.Features.Settings;
using BoardgameTracker.Application.Games;
using BoardgameTracker.Application.Games.ManualGames;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Settings;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.Application.Tests.Games.ManualGames;

public sealed class ManualGameUseCaseTests {
    [Theory(DisplayName = "Badge input uses transfer limit and retains invalid draft")]
    [InlineData(999)]
    [InlineData(1000)]
    [InlineData(1001)]
    public async Task BadgeInputUsesTransferLimitAndRetainsInvalidDraftAsync(int length) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake preferences = new();
        ManualGameEditorViewModel model = new(new(db, preferences), new(db, preferences), new(db, preferences), new EditorNavigationFake(), NullLogger<ManualGameEditorViewModel>.Instance);
        await model.LoadAsync(null, Token);
        model.GameName = "Grenzfall";
        model.BadgeText = "  " + new string('X', length) + "  ";
        Assert.Equal(length <= 1000, await model.SaveAsync(Token));
        Assert.Equal("  " + new string('X', length) + "  ", model.BadgeText);
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Equal(length <= 1000 ? 1 : 0, await verify.ManualGames.CountAsync(Token));
        if (length > 1000)
            Assert.Equal(AppResources.ManualBadgeTooLong, model.ErrorMessage);
        else
            Assert.Equal(new string('X', length), (await verify.Games.SingleAsync(game => game.Name == "Grenzfall", Token)).BadgeText);
    }

    [Fact(DisplayName = "Increasing the draft limit requires more colors and disabling capture retains the completed palette")]
    public async Task EditPaletteAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake preferences = new();
        ManualGameEditorViewModel editor = new(new(db, preferences), new(db, preferences), new(db, preferences),
            new EditorNavigationFake(), NullLogger<ManualGameEditorViewModel>.Instance);
        await editor.LoadAsync(null, Token);
        editor.GameName = "Palette";
        editor.BadgeText = "P";
        editor.CapturePlayerColors = true;
        Assert.Equal("12 von 12", editor.ColorCount);
        editor.MaximumPlayers = "2";
        editor.ApplyColors([PlayerColor.Red, PlayerColor.Gray]);
        editor.MaximumPlayers = "3";
        Assert.True(editor.HasTooFewColors);
        Assert.False(await editor.SaveAsync(Token));
        editor.ApplyColors([PlayerColor.Red, PlayerColor.Gray, PlayerColor.Blue]);
        editor.CapturePlayerColors = false;
        Assert.True(await editor.SaveAsync(Token));
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        ManualGame game = await verify.ManualGames.SingleAsync(Token);
        Assert.False(game.CapturePlayerColors);
        Assert.Equal([PlayerColor.Blue, PlayerColor.Red, PlayerColor.Gray], game.AllowedColors);
    }

    [Fact(DisplayName = "A hidden four-color selection survives raising the player limit to six and is completed only on save")]
    public async Task CompleteHiddenPaletteAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake preferences = new();
        ManualGameEditorViewModel editor = new(new(db, preferences), new(db, preferences), new(db, preferences),
            new EditorNavigationFake(), NullLogger<ManualGameEditorViewModel>.Instance);
        await editor.LoadAsync(null, Token);
        editor.GameName = "Palette";
        editor.BadgeText = "P";
        editor.MaximumPlayers = "4";
        editor.CapturePlayerColors = true;
        editor.ApplyColors([PlayerColor.Gray, PlayerColor.Green, PlayerColor.Pink, PlayerColor.Red]);
        editor.CapturePlayerColors = false;
        editor.MaximumPlayers = "6";
        Assert.False(editor.HasTooFewColors);
        editor.CapturePlayerColors = true;
        Assert.True(editor.HasTooFewColors);
        Assert.Equal("4 von 12", editor.ColorCount);
        Assert.False(await editor.SaveAsync(Token));

        editor.CapturePlayerColors = false;
        Assert.True(await editor.SaveAsync(Token));
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        ManualGame game = await verify.ManualGames.SingleAsync(Token);
        Assert.False(game.CapturePlayerColors);
        Assert.Equal(6, game.Game.MaxPlayers);
        Assert.Equal([PlayerColor.Blue, PlayerColor.Yellow, PlayerColor.Red, PlayerColor.Green, PlayerColor.Pink, PlayerColor.Gray],
            game.AllowedColors);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static ManualGameCommand Command(string name = "Manual", int min = 1, int max = 12)
        => new(null, name, " Tag ", min, max, new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, true, true, ManualPointsResultMode.Lowest, true, true));

    [Fact(DisplayName = "Manual game edits preserve identity and configuration")]
    public async Task ManualGameEditsPreserveIdentityConfigurationAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake store = new();
        ManualGameUseCase useCase = new(db, store);
        Guid id = await useCase.SaveAsync(Command("  Manual  "), Token);
        string key;
        await using (BoardgameTrackerDbContext verify = db.CreateDbContext()) {
            Game game = await verify.Games.SingleAsync(game => game.Id == id, Token);
            key = game.Key;
            Assert.True(ManualGame.MatchesKey(key));
            Assert.Equal("Manual", game.Name);
            Assert.Equal("Tag", game.BadgeText);
            ManualGame manual = await verify.ManualGames.SingleAsync(Token);
            Assert.Equal(id, manual.GameId);
            Assert.Equal(ManualPointsMode.PerPlayer, manual.PointsMode);
            Assert.True(manual.AllowNegativePoints);
            Assert.Equal(ManualResultMode.Placements, manual.ResultMode);
            Assert.True(manual.AllowTies);
            Assert.True(manual.CapturePlayerOrder);
            Assert.True(manual.CapturePlayerColors);
            Assert.Equal(ManualPointsResultMode.Lowest, manual.PointsResultMode);
        }
        Assert.True(store.IsEnabled(key));
        await useCase.SaveAsync(Command("Renamed", 2) with { GameId = id, Options = new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual) }, Token);
        ManualGameDetails changed = (await new ManualGameQuery(db, store).GetEditDetailsAsync(key, Token))!;
        Assert.Equal(id, changed.Configuration.GameId);
        Assert.Equal(key, changed.Configuration.Game.Key);
        Assert.Equal("Renamed", changed.Configuration.Game.Name);
        Assert.Equal(2, changed.Configuration.Game.MinPlayers);
        Assert.Equal(12, changed.Configuration.Game.MaxPlayers);
        Assert.Equal(ManualResultMode.None, changed.Configuration.ResultMode);
        Assert.Equal(ManualPointsMode.None, changed.Configuration.PointsMode);
    }

    [Theory(DisplayName = "Invalid input leaves no partial game")]
    [InlineData("", "Tag", 1, 4)]
    [InlineData("Name", " ", 1, 4)]
    [InlineData("Name", "Tag", 0, 4)]
    [InlineData("Name", "Tag", 5, 4)]
    [InlineData("Name", "Tag", 1, 13)]
    public async Task InvalidInputLeavesNoPartialGameAsync(string name, string badge, int min, int max) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        await Assert.ThrowsAnyAsync<ArgumentException>(() => new ManualGameUseCase(db, new GameEnabledStoreFake())
            .SaveAsync(Command(name, min, max) with { BadgeText = badge }, Token));
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Empty(await verify.ManualGames.ToArrayAsync(Token));
        Assert.Single(await verify.Games.ToArrayAsync(Token));
    }

    [Fact(DisplayName = "Hidden manual games still reserve their names")]
    public async Task HiddenManualGamesStillReserveTheirNamesAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake store = new();
        ManualGameUseCase useCase = new(db, store);
        string integratedName;
        await using (BoardgameTrackerDbContext verify = db.CreateDbContext())
            integratedName = (await verify.Games.SingleAsync(Token)).Name;
        Guid id = await useCase.SaveAsync(Command(integratedName), Token);
        string key;
        await using (BoardgameTrackerDbContext verify = db.CreateDbContext())
            key = (await verify.Games.SingleAsync(game => game.Id == id, Token)).Key;
        store.SetEnabled(key, false);
        ManualGameValidationException duplicate = await Assert.ThrowsAsync<ManualGameValidationException>(() =>
            useCase.SaveAsync(Command(" " + integratedName.ToUpperInvariant() + " "), Token));
        Assert.Equal(ManualGameError.DuplicateName, duplicate.Error);
        await using BoardgameTrackerDbContext direct = db.CreateDbContext();
        Game duplicateGame = new(ManualGame.CreateKey(), integratedName.ToLowerInvariant(), "D", 1, 4);
        direct.AddRange(duplicateGame, new ManualGame(duplicateGame, new()));
        await Assert.ThrowsAsync<DbUpdateException>(() => direct.SaveChangesAsync(Token));
    }

    [Fact(DisplayName = "Database failure rolls back both game and configuration")]
    public async Task DatabaseFailureRollsBackBothGameAndConfigurationAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext())
            await seed.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectManual BEFORE INSERT ON ManualGames BEGIN SELECT RAISE(ABORT, 'test'); END;", Token);
        await Assert.ThrowsAsync<DbUpdateException>(() => new ManualGameUseCase(db, new GameEnabledStoreFake()).SaveAsync(Command(), Token));
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Single(await verify.Games.ToArrayAsync(Token));
        Assert.Empty(await verify.ManualGames.ToArrayAsync(Token));
    }

    [Fact(DisplayName = "Player limits protect existing memberships and lock the maximum")]
    public async Task PlayerLimitsProtectExistingMembershipsLockMaximumAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        ManualGameUseCase useCase = new(db, new GameEnabledStoreFake());
        Guid id = await useCase.SaveAsync(Command(max: 4), Token);
        await new AddGroupGameUseCase(db).AddGroupGameAsync(db.Group.Id, id, Token);
        ManualGameValidationException locked = await Assert.ThrowsAsync<ManualGameValidationException>(() =>
            useCase.SaveAsync(Command(max: 5) with { GameId = id }, Token));
        Assert.Equal(ManualGameError.MaximumLocked, locked.Error);
        ManualGameValidationException assigned = await Assert.ThrowsAsync<ManualGameValidationException>(() =>
            useCase.SaveAsync(Command(min: 3, max: 4) with { GameId = id }, Token));
        Assert.Equal(ManualGameError.AssignedGroups, assigned.Error);
        await useCase.SaveAsync(Command(min: 2, max: 4) with { GameId = id }, Token);
        await new RemoveGroupGameUseCase(db).RemoveGroupGameAsync(db.Group.Id, id, Token);
        await useCase.SaveAsync(Command(min: 3, max: 4) with { GameId = id }, Token);
        await Assert.ThrowsAsync<GroupPlayerMinimumNotMetException>(() => new AddGroupGameUseCase(db).AddGroupGameAsync(db.Group.Id, id, Token));
    }

    [Fact(DisplayName = "Visibility and play entry share current metadata")]
    public async Task VisibilityPlayEntryShareCurrentMetadataAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake store = new();
        Guid id = await new ManualGameUseCase(db, store).SaveAsync(Command(), Token);
        SetGameEnabledUseCase setGameEnabledUseCase = new(db, store);
        GamesQuery query = new(db, store);
        GameEnablement state = (await query.ListAsync(Token)).Single(game => game.Game.Name == "Manual");
        GamesViewModel viewModel = new(query, [], NullLogger<GamesViewModel>.Instance);
        await viewModel.LoadAsync(Token);
        Assert.False(viewModel.Games.Single(game => game.Key == state.Game.Key).CanOpen);
        await setGameEnabledUseCase.SetEnabledAsync(state.Game.Key, false, Token);
        Assert.DoesNotContain(await query.ListEnabledForSelectionAsync(Token), game => game.Game.Id == id);
        Assert.False((await query.GetByKeyAsync(state.Game.Key, Token)).IsEnabled);
        await setGameEnabledUseCase.SetEnabledAsync(state.Game.Key, true, Token);
        Assert.Contains(await query.ListEnabledForSelectionAsync(Token), game => game.Game.Id == id);
    }

    [Theory(DisplayName = "Deletion rechecks all game states and preserves referenced data")]
    [InlineData(GameSessionStatus.Running)]
    [InlineData(GameSessionStatus.Scoring)]
    [InlineData(GameSessionStatus.Completed)]
    public async Task DeletionRechecksAllGameStatesPreservesReferencedDataAsync(GameSessionStatus status) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake store = new();
        ManualGameUseCase useCase = new(db, store);
        Guid id = await useCase.SaveAsync(Command(), Token);
        string key;
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            key = (await seed.Games.SingleAsync(game => game.Id == id, Token)).Key;
            GameSession gameSession = new(id, db.Group.Id, DateTimeOffset.UtcNow, [db.First.Id, db.Second.Id]);
            if (status != GameSessionStatus.Running)
                gameSession.BeginScoring(gameSession.StartedAt);
            if (status == GameSessionStatus.Completed)
                gameSession.Complete(gameSession.StartedAt);
            seed.GameSessions.Add(gameSession);
            await seed.SaveChangesAsync(Token);
        }
        Assert.True((await new ManualGameQuery(db, store).GetEditDetailsAsync(key, Token))!.HasGameSessions);
        ManualGameValidationException blocked = await Assert.ThrowsAsync<ManualGameValidationException>(() => useCase.DeleteAsync(id, Token));
        Assert.Equal(ManualGameError.HasSessions, blocked.Error);
        SetGameEnabledUseCase setGameEnabledUseCase = new(db, store);
        if (status == GameSessionStatus.Completed)
            await setGameEnabledUseCase.SetEnabledAsync(key, false, Token);
        else
            await Assert.ThrowsAsync<GameEnablementBlockedException>(() => setGameEnabledUseCase.SetEnabledAsync(key, false, Token));
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Single(await verify.ManualGames.ToArrayAsync(Token));
        Assert.Equal(2, await verify.Players.CountAsync(Token));
    }

    [Fact(DisplayName = "Cancelling creates nothing and saving normalizes dependent options")]
    public async Task CancellingCreatesNothingSavingNormalizesDependentOptionsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake store = new();
        ManualGameEditorViewModel canceled = new(new(db, store), new(db, store), new(db, store), new EditorNavigationFake(), NullLogger<ManualGameEditorViewModel>.Instance);
        await canceled.LoadAsync(null, Token);
        canceled.GameName = "Discarded";
        await using (BoardgameTrackerDbContext verify = db.CreateDbContext())
            Assert.Empty(await verify.ManualGames.ToArrayAsync(Token));
        ManualGameEditorViewModel editor = new(new(db, store), new(db, store), new(db, store), new EditorNavigationFake(), NullLogger<ManualGameEditorViewModel>.Instance);
        await editor.LoadAsync(null, Token);
        editor.GameName = "Editor";
        editor.BadgeText = "E";
        editor.AllowNegativePoints = editor.AllowTies = true;
        editor.PointsMode = ManualPointsMode.None;
        editor.ResultMode = ManualResultMode.Cooperative;
        Assert.False(editor.ShowPointsResult);
        Assert.True(await editor.SaveAsync(Token));
        await using BoardgameTrackerDbContext saved = db.CreateDbContext();
        ManualGame config = await saved.ManualGames.SingleAsync(Token);
        Assert.False(config.AllowNegativePoints);
        Assert.False(config.AllowTies);
        Assert.Equal(ManualResultMode.Cooperative, config.ResultMode);
        Assert.Equal(ManualPointsResultMode.Manual, config.PointsResultMode);
    }

    [Fact(DisplayName = "Deletion removes only the selected manual game and its settings")]
    public async Task DeletionRemovesOnlySelectedManualGameSettingsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake store = new();
        ManualGameUseCase useCase = new(db, store);
        Guid id = await useCase.SaveAsync(Command(), Token);
        await new AddGroupGameUseCase(db).AddGroupGameAsync(db.Group.Id, id, Token);
        await new AddGroupGameUseCase(db).AddGroupGameAsync(db.Group.Id, db.GameId, Token);
        string key;
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            key = (await seed.Games.SingleAsync(game => game.Id == id, Token)).Key;
            seed.GroupGamePlayerDefaults.AddRange(new(db.Group.Id, id, db.First.Id, PlayerColor.Blue),
                new(db.Group.Id, db.GameId, db.First.Id, PlayerColor.Blue));
            await seed.SaveChangesAsync(Token);
        }
        store.SetEnabled(key, false);
        Assert.False((await new ManualGameQuery(db, store).GetEditDetailsAsync(key, Token))!.HasGameSessions);
        await useCase.DeleteAsync(id, Token);
        Assert.True(store.IsEnabled(key));
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Empty(await verify.ManualGames.ToArrayAsync(Token));
        Assert.Equal(db.GameId, (await verify.Games.SingleAsync(Token)).Id);
        Assert.Equal(db.GameId, (await verify.GroupGames.SingleAsync(Token)).GameId);
        Assert.Equal(db.GameId, (await verify.GroupGamePlayerDefaults.SingleAsync(Token)).GameId);
        Assert.Equal(2, await verify.Players.CountAsync(Token));
        Assert.Single(await verify.Groups.ToArrayAsync(Token));
        await Assert.ThrowsAsync<ManualGameValidationException>(() => useCase.DeleteAsync(db.GameId, Token));
    }

    [Theory(DisplayName = "Failed deletion restores configuration, assignments and defaults")]
    [InlineData("database")]
    [InlineData("commit")]
    public async Task FailedDeletionRestoresConfigurationAssignmentsDefaultsAsync(string failure) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        FailingEnabledStoreStub store = new();
        ManualGameUseCase useCase = new(db, store);
        Guid id = await useCase.SaveAsync(Command(), Token);
        await new AddGroupGameUseCase(db).AddGroupGameAsync(db.Group.Id, id, Token);
        string key;
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            key = (await seed.Games.SingleAsync(game => game.Id == id, Token)).Key;
            seed.GroupGamePlayerDefaults.Add(new(db.Group.Id, id, db.First.Id, PlayerColor.Blue));
            await seed.SaveChangesAsync(Token);
            if (failure == "database")
                await seed.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectDelete BEFORE DELETE ON Games BEGIN SELECT RAISE(ABORT, 'test'); END;", Token);
            else {
                // A deferred foreign key fails at the outer transaction commit, after SaveChanges succeeds.
                await seed.Database.ExecuteSqlRawAsync("CREATE TABLE CommitGuard (GameId TEXT NOT NULL REFERENCES Games(Id) DEFERRABLE INITIALLY DEFERRED);", Token);
                await seed.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectCommit AFTER DELETE ON Games BEGIN INSERT INTO CommitGuard(GameId) VALUES (OLD.Id); END;", Token);
            }
        }
        store.SetEnabled(key, false);
        await Assert.ThrowsAnyAsync<Exception>(() => useCase.DeleteAsync(id, Token));
        Assert.False(store.IsEnabled(key));
        Assert.Equal(0, store.RemovalAttempts);
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Single(await verify.ManualGames.ToArrayAsync(Token));
        Assert.Single(await verify.GroupGames.Where(assignment => assignment.GameId == id).ToArrayAsync(Token));
        Assert.Single(await verify.GroupGamePlayerDefaults.Where(color => color.GameId == id).ToArrayAsync(Token));
    }

    [Theory(DisplayName = "Preference cleanup cannot undo committed deletion")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreferenceCleanupCannotUndoCommittedDeletionAsync(bool cleanupFails) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        FailingEnabledStoreStub store = new();
        ManualGameUseCase useCase = new(db, store);
        Guid id = await useCase.SaveAsync(Command(), Token);
        await new AddGroupGameUseCase(db).AddGroupGameAsync(db.Group.Id, id, Token);
        string key;
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            key = (await seed.Games.SingleAsync(game => game.Id == id, Token)).Key;
            seed.GroupGamePlayerDefaults.Add(new(db.Group.Id, id, db.First.Id, PlayerColor.Blue));
            await seed.SaveChangesAsync(Token);
        }
        store.SetEnabled(key, false);
        store.BeforeRemoval = () => {
            using BoardgameTrackerDbContext committed = db.CreateDbContext();
            // Starting another transaction on the shared connection proves the delete transaction ended.
            using var probeTransaction = committed.Database.BeginTransaction();
            Assert.False(committed.Games.Any(game => game.Id == id));
            Assert.Empty(committed.ManualGames);
            Assert.Empty(committed.GroupGames.Where(assignment => assignment.GameId == id));
            Assert.Empty(committed.GroupGamePlayerDefaults.Where(color => color.GameId == id));
        };
        store.FailNextRemoval = cleanupFails;
        if (cleanupFails) {
            ManualGamePreferenceCleanupException failure = await Assert.ThrowsAsync<ManualGamePreferenceCleanupException>(() => useCase.DeleteAsync(id, Token));
            Assert.Equal(id, failure.GameId);
            Assert.IsType<IOException>(failure.InnerException);
        } else {
            await useCase.DeleteAsync(id, Token);
        }
        Assert.Equal(1, store.RemovalAttempts);
        Assert.Equal(!cleanupFails, store.IsEnabled(key));
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.False(await verify.Games.AnyAsync(game => game.Id == id, Token));
        Assert.Empty(await verify.ManualGames.ToArrayAsync(Token));
        Assert.Empty(await verify.GroupGames.Where(assignment => assignment.GameId == id).ToArrayAsync(Token));
        Assert.Empty(await verify.GroupGamePlayerDefaults.Where(color => color.GameId == id).ToArrayAsync(Token));
        Assert.Single(await verify.Groups.ToArrayAsync(Token));
        Assert.Equal(2, await verify.Players.CountAsync(Token));
    }

    [Fact(DisplayName = "Cleanup failure warns without retrying deletion")]
    public async Task CleanupFailureWarnsWithoutRetryingDeletionAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        FailingEnabledStoreStub store = new();
        ManualGameUseCase useCase = new(db, store);
        Guid id = await useCase.SaveAsync(Command(), Token);
        string key;
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext())
            key = (await seed.Games.SingleAsync(game => game.Id == id, Token)).Key;
        store.SetEnabled(key, false);
        ManualGameEditorViewModel editor = new(new(db, store), useCase, new(db, store), new EditorNavigationFake(), NullLogger<ManualGameEditorViewModel>.Instance);
        await editor.LoadAsync(key, Token);
        store.FailNextRemoval = true;
        Assert.True(await editor.DeleteAsync(Token));
        Assert.False(editor.HasError);
        Assert.False(editor.IsBusy);
        Assert.Equal(BoardgameTracker.App.Resources.Localization.AppResources.ManualPreferenceCleanupFailed, editor.DeletionWarning);
        Assert.False(store.IsEnabled(key));
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.False(await verify.Games.AnyAsync(game => game.Id == id, Token));
    }

    [Theory(DisplayName = "Only confirmed manual deletion removes the game and leaves the editor")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyConfirmedDeletionRemovesGameAndLeavesEditorAsync(bool confirm) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        FailingEnabledStoreStub store = new();
        EditorNavigationFake navigation = new();
        (Guid gameId, EventBoundaryTestHost page) = await OpenDeletionEditorAsync(db, store, navigation);
        ManualGameEditorViewModel editor = page.ManualEditor!;
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        TaskCompletionSource<bool> confirmation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource shown = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<(string Title, string Message, string Accept, string? Cancel, bool Destructive)> dialogs = [];
        page.ShowDialogAsync = dialog => {
            dialogs.Add(dialog);
            shown.TrySetResult();
            return confirmation.Task;
        };

        Task deletion = page.InvokeAsync("OnDeleteClicked");
        try {
            await shown.Task.WaitAsync(TimeSpan.FromSeconds(5), Token);
            Assert.True(editor.IsModalDialogOpen);
            Assert.False(editor.CanInteract);
            Assert.Equal((AppResources.DeleteManualGame, AppResources.DeleteManualGameQuestion, AppResources.DeleteManualGame, AppResources.Cancel, true), Assert.Single(dialogs));
            await page.InvokeAsync("OnDeleteClicked").WaitAsync(TimeSpan.FromSeconds(5), Token);
            Assert.True(await verify.Games.AnyAsync(game => game.Id == gameId, Token));
            Assert.Empty(navigation.Calls);
        } finally {
            confirmation.SetResult(confirm);
        }
        await deletion;
        Assert.Single(dialogs);
        Assert.False(editor.IsModalDialogOpen);
        Assert.False(editor.HasError);
        Assert.Equal(confirm, editor.IsSaveCompleted);
        Assert.Equal(confirm ? 1 : 0, store.RemovalAttempts);
        Assert.Equal(!confirm, await verify.Games.AnyAsync(game => game.Id == gameId, Token));
        if (confirm)
            Assert.Equal("..", Assert.Single(navigation.Calls).Route);
        else
            Assert.Empty(navigation.Calls);
    }

    [Fact(DisplayName = "Cleanup warning blocks departure after committed manual deletion")]
    public async Task CleanupWarningBlocksDepartureAfterCommittedDeletionAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        FailingEnabledStoreStub store = new();
        EditorNavigationFake navigation = new();
        (Guid gameId, EventBoundaryTestHost page) = await OpenDeletionEditorAsync(db, store, navigation);
        ManualGameEditorViewModel editor = page.ManualEditor!;
        store.FailNextRemoval = true;
        TaskCompletionSource<bool> warning = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource shown = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<(string Title, string Message, string Accept, string? Cancel, bool Destructive)> dialogs = [];
        page.ShowDialogAsync = dialog => {
            dialogs.Add(dialog);
            if (dialog.Destructive)
                return Task.FromResult(true);

            shown.TrySetResult();
            return warning.Task;
        };

        Task deletion = page.InvokeAsync("OnDeleteClicked");
        try {
            await shown.Task.WaitAsync(TimeSpan.FromSeconds(5), Token);
            Assert.Equal(2, dialogs.Count);
            Assert.Equal(AppResources.DeleteManualGameQuestion, dialogs[0].Message);
            Assert.Equal((AppResources.DeleteManualGame, AppResources.ManualPreferenceCleanupFailed, AppResources.Ok, (string?)null, false), dialogs[1]);
            Assert.True(editor.IsModalDialogOpen);
            Assert.True(editor.IsSaveCompleted);
            await using BoardgameTrackerDbContext verify = db.CreateDbContext();
            Assert.False(await verify.Games.AnyAsync(game => game.Id == gameId, Token));
            await editor.GoBackCommand.ExecuteAsync(null);
            Assert.Empty(navigation.Calls);
        } finally {
            warning.SetResult(true);
        }
        await deletion;
        Assert.False(editor.IsModalDialogOpen);
        Assert.False(editor.HasError);
        Assert.Equal(1, store.RemovalAttempts);
        Assert.Equal("..", Assert.Single(navigation.Calls).Route);
    }

    private static async Task<(Guid GameId, EventBoundaryTestHost Page)> OpenDeletionEditorAsync(SliceDatabase db, FailingEnabledStoreStub store, EditorNavigationFake navigation) {
        ManualGameUseCase useCase = new(db, store);
        Guid gameId = await useCase.SaveAsync(Command(), Token);
        await using BoardgameTrackerDbContext seed = db.CreateDbContext();
        string key = await seed.Games.Where(game => game.Id == gameId).Select(game => game.Key).SingleAsync(Token);
        store.SetEnabled(key, false);
        ManualGameEditorViewModel editor = new(new(db, store), useCase, new(db, store), navigation, NullLogger<ManualGameEditorViewModel>.Instance);
        await editor.LoadAsync(key, Token);
        return (gameId, EventBoundaryTests.Create("ManualGameEditorPage.xaml.cs", manualEditor: editor));
    }

    private sealed class FailingEnabledStoreStub : IGameEnabledStore {
        private readonly GameEnabledStoreFake _store = new();
        public bool FailNextRemoval { get; set; }

        public int RemovalAttempts { get; private set; }

        public Action? BeforeRemoval { get; set; }

        public bool IsEnabled(string key)
            => _store.IsEnabled(key);

        public void SetEnabled(string key, bool enabled) {
            if (enabled) {
                RemovalAttempts++;
                BeforeRemoval?.Invoke();
            }
            if (enabled && FailNextRemoval) {
                FailNextRemoval = false;
                throw new IOException("Test preference failure.");
            }
            _store.SetEnabled(key, enabled);
        }
    }
}
