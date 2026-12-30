using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.History;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.Application.Tests.Presentation;
using BoardgameTracker.Application.Tests.Persistence;

using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.App.Games.ArkNova.Features.SpecialCards;
using Microsoft.Extensions.Logging.Abstractions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.History;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Application.Games.ArkNova.Persistence.Seeding;
using BoardgameTracker.Application.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Games.ArkNova.SpecialCards;

public sealed class SpecialCardTests {
    [Fact(DisplayName = "A failed card read blocks changes until retry restores the complete card")]
    public async Task RetryFailedCardReadAsync() {
        await using SpecialCardDatabase database = await SpecialCardDatabase.CreateAsync();
        Guid cardId = await database.Cards.CreateAsync("Original", ArkNovaCardSymbol.Africa, ArkNovaCardSymbol.Bear, null, Token);
        await database.Cards.SetArchivedAsync(cardId, true, Token);
        EditorNavigationFake navigation = new();
        ArkNovaSpecialCardEditorViewModel editor = new(database.CardQuery, database.Cards, navigation, NullLogger<ArkNovaSpecialCardEditorViewModel>.Instance);
        database.ReadInterceptor = new FailedCardRead();
        await editor.LoadAsync(cardId);
        database.ReadInterceptor = null;

        Assert.Null(editor.CardId);
        Assert.False(editor.CanEdit);
        Assert.True(editor.GoBackCommand.CanExecute(null));
        Assert.False(editor.OpenSymbolPickerCommand.CanExecute(0));
        editor.CardName = "Unexpected";
        editor.OpenSymbolPickerCommand.Execute(0);
        Assert.Equal(ArkNovaSpecialCardEditorSubdialog.None, editor.ActiveSubdialog);
        Assert.False(editor.SaveCommand.CanExecute(null));
        Assert.False(await editor.SaveAsync());
        Assert.Equal(AppResources.SpecialCardOperationFailed, editor.ErrorMessage);
        Assert.Empty(navigation.Calls);
        ArkNovaSpecialCardData stored = Assert.Single(await database.CardQuery.ListAsync(true, Token), card => card.Card.Id == cardId);
        Assert.Equal("Original", stored.Name);
        Assert.True(stored.Card.IsArchived);
        Assert.Equal(new[] { ArkNovaCardSymbol.Africa, ArkNovaCardSymbol.Bear }, stored.Symbols);

        Assert.True(editor.RetryLoadCommand.CanExecute(null));
        await editor.RetryLoadCommand.ExecuteAsync(null);
        Assert.False(editor.RetryLoadCommand.CanExecute(null));
        Assert.True(editor.OpenSymbolPickerCommand.CanExecute(0));
        Assert.True(editor.CanEdit);
        Assert.Equal(cardId, editor.CardId);
        Assert.Equal("Original", editor.CardName);
        Assert.True(editor.IsCardArchived);
        Assert.Equal(new[] { ArkNovaCardSymbol.Africa, ArkNovaCardSymbol.Bear }, editor.PreviewSymbols);
        editor.CardName = "Updated";
        await editor.LoadAsync(cardId);
        Assert.Equal("Updated", editor.CardName);
        Assert.True(await editor.SaveAsync());
        Assert.Equal("Updated", Assert.Single(await database.CardQuery.ListAsync(true, Token), card => card.Card.Id == cardId).Name);
    }

    private sealed class FailedCardRead : DbCommandInterceptor {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Card data unavailable.");
    }

    [Fact(DisplayName = "A missing card cannot be saved as a new card")]
    public async Task RejectMissingCardAsync() {
        await using SpecialCardDatabase database = await SpecialCardDatabase.CreateAsync();
        EditorNavigationFake navigation = new();
        ArkNovaSpecialCardEditorViewModel editor = new(database.CardQuery, database.Cards, navigation, NullLogger<ArkNovaSpecialCardEditorViewModel>.Instance);
        await editor.LoadAsync(Guid.NewGuid());
        editor.CardName = "Missing";
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.False(editor.IsSaveCompleted);
        Assert.False(editor.CanEdit);
        Assert.Empty(navigation.Calls);
        Assert.Equal(5, (await database.CardQuery.ListAsync(true, Token)).Count);
        await editor.GoBackCommand.ExecuteAsync(null);
        Assert.Equal("..", Assert.Single(navigation.Calls).Route);
    }

    [Fact(DisplayName = "Navigation retry retains the new card and locks its inputs")]
    public async Task NavigationRetryRetainsNewCardLocksInputsAsync() {
        await using SpecialCardDatabase database = await SpecialCardDatabase.CreateAsync();
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        EditorNavigationFake navigation = new() { NavigationGate = gate.Task, FailNavigation = true };
        ArkNovaSpecialCardEditorViewModel editor = new(database.CardQuery, database.Cards, navigation, NullLogger<ArkNovaSpecialCardEditorViewModel>.Instance);
        await editor.LoadAsync(null);
        editor.CardName = "Einmalige Karte";

        Task<bool> pending = editor.SaveAsync();
        await navigation.NavigationStarted.Task.WaitAsync(Token);
        Assert.True(editor.IsBusy);
        Assert.True(editor.IsSaveCompleted);
        Assert.False(editor.CanEdit);
        Assert.False(await editor.SaveAsync());
        Guid savedId = editor.CardId!.Value;
        gate.SetResult();
        Assert.False(await pending);
        Assert.Equal(AppResources.NavigationAfterSaveFailed, editor.ErrorMessage);
        Assert.True(editor.CanSave);
        editor.OpenSymbolPicker(0);
        Assert.Equal(ArkNovaSpecialCardEditorSubdialog.None, editor.ActiveSubdialog);
        navigation.FailNavigation = false;
        Assert.True(editor.GoBackCommand.CanExecute(null));
        await editor.GoBackCommand.ExecuteAsync(null);
        Assert.Equal(savedId, editor.CardId);
        Assert.Null(editor.ErrorMessage);
        Assert.Equal(2, navigation.Calls.Count);
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Equal(6, await verify.ArkNovaSpecialCards.CountAsync(Token));
        Assert.Equal(savedId.ToString(), (await verify.ArkNovaUserContent.SingleAsync(Token)).ObjectId);
        Assert.Equal("Einmalige Karte", (await database.CardQuery.ListAsync(true, Token)).Single(card => card.Card.Id == savedId).Name);
    }

    [Fact(DisplayName = "Failed card archival rolls back edits and keeps references")]
    public async Task FailedCardArchivalRollsBackEditsKeepsReferencesAsync() {
        await using SpecialCardDatabase database = await SpecialCardDatabase.CreateAsync();
        GameSession gameSession = await database.AddSessionAsync(completed: true);
        Guid id = ArkNovaSpecialCardDefaults.SunBear;
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            db.ArkNovaGameSessionSpecialCardAssignments.Add(new(gameSession.Id, database.A.Id, id));
            await db.SaveChangesAsync(Token);
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectCardArchive BEFORE UPDATE OF IsArchived ON ArkNovaSpecialCards WHEN NEW.IsArchived = 1 BEGIN SELECT RAISE(ABORT, 'test'); END;", Token);
        }
        ArkNovaSpecialCardData before = (await database.CardQuery.ListAsync(true, Token)).Single(card => card.Card.Id == id);
        ArkNovaSpecialCardEditorViewModel editor = new(database.CardQuery, database.Cards, new EditorNavigationFake(), NullLogger<ArkNovaSpecialCardEditorViewModel>.Instance);
        await editor.LoadAsync(id);
        editor.CardName = "Atomare Änderung";
        editor.OpenSymbolPicker(0);
        editor.SelectSymbol(editor.SymbolOptions.Single(option => option.Symbol == ArkNovaCardSymbol.Science));
        editor.IsCardArchived = true;
        Assert.False(await editor.SaveAsync());
        Assert.False(editor.IsSaveCompleted);
        Assert.True(editor.CanEdit);
        ArkNovaSpecialCardData failed = (await database.CardQuery.ListAsync(true, Token)).Single(card => card.Card.Id == id);
        Assert.Equal(before.Name, failed.Name);
        Assert.Equal(before.Symbols, failed.Symbols);
        Assert.False(failed.Card.IsArchived);
        await using (BoardgameTrackerDbContext verify = database.CreateDbContext()) {
            Assert.Empty(await verify.ArkNovaUserContent.ToArrayAsync(Token));
            Assert.Single(await verify.ArkNovaGameSessionSpecialCardAssignments.ToArrayAsync(Token));
            await verify.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectCardArchive;", Token);
        }
        Assert.True(await editor.SaveAsync());
        ArkNovaSpecialCardData saved = (await database.CardQuery.ListAsync(true, Token)).Single(card => card.Card.Id == id);
        Assert.Equal("Atomare Änderung", saved.Name);
        Assert.Equal(ArkNovaCardSymbol.Science, saved.Card.Symbol1);
        Assert.True(saved.Card.IsArchived);
        await using BoardgameTrackerDbContext final = database.CreateDbContext();
        Assert.Equal(id, (await final.ArkNovaGameSessionSpecialCardAssignments.SingleAsync(Token)).SpecialCardId);
        Assert.Equal(GameSessionStatus.Completed, (await final.GameSessions.SingleAsync(Token)).Status);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "The symbol picker temporarily disables editing and saving")]
    public async Task TheSymbolPickerTemporarilyDisablesEditingSavingAsync() {
        await using SpecialCardDatabase database = await SpecialCardDatabase.CreateAsync();
        ArkNovaSpecialCardEditorViewModel editor = new(database.CardQuery, database.Cards, new EditorNavigationFake(), NullLogger<ArkNovaSpecialCardEditorViewModel>.Instance);
        await editor.LoadAsync(null);
        editor.CardName = "Modaler Entwurf";
        List<string?> notifications = [];
        editor.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);
        Assert.True(editor.CanInteract);
        Assert.True(editor.CanSave);

        editor.OpenSymbolPicker(0);
        Assert.Equal(ArkNovaSpecialCardEditorSubdialog.SelectSymbol, editor.ActiveSubdialog);
        Assert.False(editor.IsBusy);
        Assert.False(editor.CanInteract);
        Assert.False(editor.CanSave);
        Assert.Contains(nameof(editor.CanInteract), notifications);
        Assert.Contains(nameof(editor.CanSave), notifications);
        Assert.False(await editor.SaveAsync());
        Assert.DoesNotContain(await database.CardQuery.ListAsync(cancellationToken: Token), card => card.Name == editor.CardName);

        notifications.Clear();
        editor.CloseSymbolPicker();
        Assert.True(editor.CanInteract);
        Assert.True(editor.CanSave);
        Assert.Contains(nameof(editor.CanInteract), notifications);
        Assert.Contains(nameof(editor.CanSave), notifications);

        editor.OpenSymbolPicker(0);
        editor.SelectSymbolCommand.Execute(editor.SymbolOptions.Single(option => option.Symbol == ArkNovaCardSymbol.Science) with { });
        Assert.Equal(ArkNovaSpecialCardEditorSubdialog.SelectSymbol, editor.ActiveSubdialog);
        Assert.Empty(editor.PreviewSymbols);
        editor.OpenSymbolPicker(1); // Background actions must not retarget an open picker.
        editor.SelectSymbol(editor.SymbolOptions.Single(option => option.Symbol == ArkNovaCardSymbol.Science));
        Assert.Equal(ArkNovaSpecialCardEditorSubdialog.None, editor.ActiveSubdialog);
        Assert.True(editor.CanInteract);
        Assert.Equal(ArkNovaCardSymbol.Science, editor.PreviewSymbols.Cast<ArkNovaCardSymbol?>().ElementAtOrDefault(0));
        Assert.Null(editor.PreviewSymbols.Cast<ArkNovaCardSymbol?>().ElementAtOrDefault(1));
    }

    [Fact(DisplayName = "Saving disables card inputs without opening the picker")]
    public async Task SavingDisablesCardInputsWithoutOpeningPickerAsync() {
        await using SpecialCardDatabase database = await SpecialCardDatabase.CreateAsync();
        ArkNovaSpecialCardEditorViewModel editor = new(database.CardQuery, database.Cards, new EditorNavigationFake(), NullLogger<ArkNovaSpecialCardEditorViewModel>.Instance);
        await editor.LoadAsync(null);
        editor.CardName = "Speichernder Entwurf";
        SaveProbe probe = new() { BlockFirstSave = true };
        database.SaveInterceptor = probe;
        Task<bool> save = editor.SaveAsync();
        try {
            await probe.FirstSaveStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), Token);
            Assert.True(editor.IsBusy);
            Assert.False(editor.CanInteract);
            Assert.False(editor.CanSave);
            editor.OpenSymbolPicker(0);
            Assert.Equal(ArkNovaSpecialCardEditorSubdialog.None, editor.ActiveSubdialog);
        } finally {
            probe.ReleaseFirstSave.TrySetResult();
        }
        Assert.True(await save);
        Assert.False(editor.IsBusy);
        Assert.True(editor.CanInteract);
        Assert.True(editor.CanSave);
    }

    [Fact(DisplayName = "Repeated symbols survive clearing an intermediate slot")]
    public async Task RepeatedSymbolsSurviveClearingIntermediateSlotAsync() {
        await using SpecialCardDatabase fixture = await SpecialCardDatabase.CreateAsync();
        ArkNovaSpecialCardEditorViewModel editor = new(fixture.CardQuery, fixture.Cards, new EditorNavigationFake(), NullLogger<ArkNovaSpecialCardEditorViewModel>.Instance);
        await editor.LoadAsync(null);
        Assert.False(editor.CanSave);
        Assert.False(editor.CanChooseSymbol2);
        editor.CardName = "Dreifach";
        for (int index = 0; index < 3; index++) {
            editor.OpenSymbolPicker(index);
            editor.SelectSymbol(editor.SymbolOptions.Single(option => option.Symbol == ArkNovaCardSymbol.Africa));
        }
        Assert.Equal(new[] { ArkNovaCardSymbol.Africa, ArkNovaCardSymbol.Africa, ArkNovaCardSymbol.Africa }, editor.PreviewSymbols);
        editor.OpenSymbolPicker(0);
        editor.SelectSymbol(editor.SymbolOptions.Single(option => option.Symbol == null));
        Assert.Equal(2, editor.PreviewSymbols.Count);
        Assert.Equal(ArkNovaCardSymbol.Africa, editor.PreviewSymbols.Cast<ArkNovaCardSymbol?>().ElementAtOrDefault(0));
        Assert.Equal(ArkNovaCardSymbol.Africa, editor.PreviewSymbols.Cast<ArkNovaCardSymbol?>().ElementAtOrDefault(1));
        Assert.Null(editor.PreviewSymbols.Cast<ArkNovaCardSymbol?>().ElementAtOrDefault(2));
        Assert.True(await editor.SaveAsync());
        Assert.Contains(await fixture.CardQuery.ListAsync(cancellationToken: Token), candidate => candidate.Name == "Dreifach" && candidate.Symbols.Count == 2);
    }

    [Fact(DisplayName = "Archival can be reversed before saving a card")]
    public async Task ArchivalCanBeReversedBeforeSavingCardAsync() {
        await using SpecialCardDatabase database = await SpecialCardDatabase.CreateAsync();
        Guid id = ArkNovaSpecialCardDefaults.SunBear;
        ArkNovaSpecialCardEditorViewModel editor = new(database.CardQuery, database.Cards, new EditorNavigationFake(), NullLogger<ArkNovaSpecialCardEditorViewModel>.Instance);
        await editor.LoadAsync(null);
        Assert.False(editor.IsEditing);
        await editor.LoadAsync(id);
        Assert.True(editor.IsEditing);
        Assert.False(editor.IsCardArchived);

        editor.IsCardArchived = true;
        Assert.Contains(await database.CardQuery.ListAsync(cancellationToken: Token), card => card.Card.Id == id);
        await editor.LoadAsync(id);
        Assert.True(editor.IsCardArchived);

        // A fresh editor discards the previous draft and reads the persisted archive state.
        editor = new(database.CardQuery, database.Cards, new EditorNavigationFake(), NullLogger<ArkNovaSpecialCardEditorViewModel>.Instance);
        await editor.LoadAsync(id);
        Assert.False(editor.IsCardArchived);

        editor.IsCardArchived = true;
        Assert.True(await editor.SaveAsync());
        Assert.DoesNotContain(await database.CardQuery.ListAsync(cancellationToken: Token), card => card.Card.Id == id);
        editor = new(database.CardQuery, database.Cards, new EditorNavigationFake(), NullLogger<ArkNovaSpecialCardEditorViewModel>.Instance);
        await editor.LoadAsync(id);
        Assert.True(editor.IsCardArchived);
        editor.IsCardArchived = false;
        Assert.True(await editor.SaveAsync());
        Assert.Contains(await database.CardQuery.ListAsync(cancellationToken: Token), card => card.Card.Id == id);
    }

    [Fact(DisplayName = "Editing keeps the card identity and archive state")]
    public async Task EditingKeepsCardIdentityArchiveStateAsync() {
        await using SpecialCardDatabase fixture = await SpecialCardDatabase.CreateAsync();
        Guid id = ArkNovaSpecialCardDefaults.SunBear;
        await fixture.Cards.SetArchivedAsync(id, true, Token);
        ArkNovaSpecialCardEditorViewModel editor = new(fixture.CardQuery, fixture.Cards, new EditorNavigationFake(), NullLogger<ArkNovaSpecialCardEditorViewModel>.Instance);
        await editor.LoadAsync(id);
        editor.CardName = "Mein Bär";
        Assert.True(await editor.SaveAsync());
        ArkNovaSpecialCardData edited = (await fixture.CardQuery.ListAsync(true, Token)).Single(candidate => candidate.Card.Id == id);
        Assert.Equal("Mein Bär", edited.Name);
        Assert.True(edited.Card.IsArchived);
        Assert.Equal(5, (await fixture.CardQuery.ListAsync(true, Token)).Count);
    }

    [Fact(DisplayName = "The active list follows card edits and archive changes")]
    public async Task TheActiveListFollowsCardEditsArchiveChangesAsync() {
        await using SpecialCardDatabase fixture = await SpecialCardDatabase.CreateAsync();
        Assert.Equal(5, (await fixture.CardQuery.ListAsync(cancellationToken: Token)).Count);
        Guid id = await fixture.Cards.CreateAsync("  Nashorn  ", ArkNovaCardSymbol.Africa, ArkNovaCardSymbol.Predator, ArkNovaCardSymbol.Bear, Token);
        Assert.Equal("Nashorn", (await fixture.CardQuery.ListAsync(cancellationToken: Token)).Single(candidate => candidate.Card.Id == id).Name);
        await fixture.Cards.UpdateAsync(id, "Ohne Symbole", null, null, null, Token);
        Assert.Empty((await fixture.CardQuery.ListAsync(cancellationToken: Token)).Single(candidate => candidate.Card.Id == id).Symbols);
        await fixture.Cards.UpdateAsync(id, "Doppelt", ArkNovaCardSymbol.Africa, ArkNovaCardSymbol.Africa, ArkNovaCardSymbol.Herbivore, Token);
        await fixture.Cards.SetArchivedAsync(id, true, Token);
        Assert.DoesNotContain(await fixture.CardQuery.ListAsync(cancellationToken: Token), candidate => candidate.Card.Id == id);
        Assert.True((await fixture.CardQuery.ListAsync(true, Token)).Single(candidate => candidate.Card.Id == id).Card.IsArchived);
        await fixture.Cards.SetArchivedAsync(id, false, Token);
        Assert.Equal(new[] { ArkNovaCardSymbol.Africa, ArkNovaCardSymbol.Africa, ArkNovaCardSymbol.Herbivore },
            (await fixture.CardQuery.ListAsync(cancellationToken: Token)).Single(candidate => candidate.Card.Id == id).Symbols);
        await fixture.Cards.UpdateAsync(id, "Forschung", ArkNovaCardSymbol.Science, null, null, Token);
        Assert.Equal(ArkNovaCardSymbol.Science, (await fixture.CardQuery.ListAsync(cancellationToken: Token)).Single(candidate => candidate.Card.Id == id).Card.Symbol1);
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Cards.CreateAsync(" ", null, null, null, Token));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Cards.UpdateAsync(id, "Gap", null, ArkNovaCardSymbol.Bird, null, Token));
    }

    [Fact(DisplayName = "Players can share active cards but cannot add archived or unknown cards")]
    public async Task PlayersCanShareActiveCardsButCannotAddArchivedOrUnknownCardsAsync() {
        await using SpecialCardDatabase fixture = await SpecialCardDatabase.CreateAsync();
        GameSession gameSession = await fixture.AddSessionAsync(false);
        ArkNovaScoringUseCase scoring = new(fixture, TimeProvider.System);
        Guid card = ArkNovaSpecialCardDefaults.SunBear;
        await scoring.AssignSpecialCardAsync(gameSession.Id, fixture.A.Id, card, Token);
        await scoring.AssignSpecialCardAsync(gameSession.Id, fixture.B.Id, card, Token);
        await scoring.AssignSpecialCardAsync(gameSession.Id, fixture.A.Id, card, Token);
        Assert.Equal(2, (await fixture.Scoring.GetResultAsync(gameSession.Id, Token))!.SpecialCards.Count);
        await fixture.Cards.SetArchivedAsync(card, true, Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => scoring.AssignSpecialCardAsync(gameSession.Id, fixture.A.Id, card, Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => scoring.AssignSpecialCardAsync(gameSession.Id, fixture.A.Id, Guid.NewGuid(), Token));
        await scoring.RemoveSpecialCardAsync(gameSession.Id, fixture.A.Id, card, Token);
        Assert.Single((await fixture.Scoring.GetResultAsync(gameSession.Id, Token))!.SpecialCards);
    }

    [Fact(DisplayName = "History shows current card details and allows archived card removal")]
    public async Task HistoryShowsCurrentCardDetailsAllowsArchivedCardRemovalAsync() {
        await using SpecialCardDatabase fixture = await SpecialCardDatabase.CreateAsync();
        GameSession gameSession = await fixture.AddSessionAsync(true);
        Guid card = ArkNovaSpecialCardDefaults.SunBear;
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext()) {
            db.Add(new ArkNovaGameSessionSpecialCardAssignment(gameSession.Id, fixture.A.Id, card));
            await db.SaveChangesAsync(Token);
        }
        await fixture.Cards.SetArchivedAsync(card, true, Token);
        await fixture.Cards.UpdateAsync(card, "Bär", ArkNovaCardSymbol.Bear, ArkNovaCardSymbol.Bear, null, Token);
        ArkNovaHistoryCorrectionUseCase correction = new(fixture, TimeProvider.System);
        ArkNovaHistoryCorrectionDraft draft = new((await fixture.Scoring.GetResultAsync(gameSession.Id, Token))!);
        Assert.Contains(draft.Data.SpecialCards, candidate => candidate.SpecialCardId == card);
        ArkNovaSpecialCardData current = draft.Data.CardCatalog.Single(candidate => candidate.Card.Id == card);
        Assert.Equal("Bär", current.Name);
        Assert.Equal(new[] { ArkNovaCardSymbol.Bear, ArkNovaCardSymbol.Bear }, current.Symbols);
        Assert.True(current.Card.IsArchived);
        Assert.Throws<InvalidOperationException>(() => draft.SetCard(fixture.B.Id, card, true));
        await correction.SaveCorrectionAsync(draft, correction.CreateCorrectionCompletionPlan(draft).DefaultPlacementsByPlayerId, Token);
        draft = new((await fixture.Scoring.GetResultAsync(gameSession.Id, Token))!);
        Assert.Contains(draft.Data.SpecialCards, candidate => candidate.SpecialCardId == card);
        draft.SetCard(fixture.A.Id, card, false);
        Assert.Throws<InvalidOperationException>(() => draft.SetCard(fixture.A.Id, card, true));
        await correction.SaveCorrectionAsync(draft, correction.CreateCorrectionCompletionPlan(draft).DefaultPlacementsByPlayerId, Token);
        Assert.Empty((await fixture.Scoring.GetResultAsync(gameSession.Id, Token))!.SpecialCards);
        Assert.Equal(GameSessionStatus.Completed, (await fixture.Scoring.GetResultAsync(gameSession.Id, Token))!.GameSession.Status);
    }

    [Fact(DisplayName = "Correction rechecks card availability at save time")]
    public async Task CorrectionRechecksCardAvailabilityAtSaveTimeAsync() {
        await using SpecialCardDatabase fixture = await SpecialCardDatabase.CreateAsync();
        GameSession gameSession = await fixture.AddSessionAsync(true);
        ArkNovaHistoryCorrectionUseCase correction = new(fixture, TimeProvider.System);
        ArkNovaHistoryCorrectionDraft draft = new((await fixture.Scoring.GetResultAsync(gameSession.Id, Token))!);
        draft.SetCard(fixture.A.Id, ArkNovaSpecialCardDefaults.SunBear, true);
        await fixture.Cards.SetArchivedAsync(ArkNovaSpecialCardDefaults.SunBear, true, Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => correction.SaveCorrectionAsync(draft, correction.CreateCorrectionCompletionPlan(draft).DefaultPlacementsByPlayerId, Token));
        Assert.Empty((await fixture.Scoring.GetResultAsync(gameSession.Id, Token))!.SpecialCards);
    }

    [Fact(DisplayName = "Card deletion is restricted while game deletion removes assignments")]
    public async Task CardDeletionIsRestrictedWhileGameDeletionRemovesAssignmentsAsync() {
        await using SpecialCardDatabase fixture = await SpecialCardDatabase.CreateAsync();
        GameSession gameSession = await fixture.AddSessionAsync(true);
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext()) {
            db.Add(new ArkNovaGameSessionSpecialCardAssignment(gameSession.Id, fixture.A.Id, ArkNovaSpecialCardDefaults.SunBear));
            await db.SaveChangesAsync(Token);
            db.ChangeTracker.Clear(); // Exercise the SQLite FK, not EF's tracked-relationship guard.
            ArkNovaSpecialCard card = await db.ArkNovaSpecialCards.SingleAsync(candidate => candidate.Id == ArkNovaSpecialCardDefaults.SunBear, Token);
            db.Remove(card);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));
        }
        await new DeleteCompletedGameSessionUseCase(fixture).DeleteAsync(gameSession.Id, ArkNovaGame.Key, Token);
        await using BoardgameTrackerDbContext check = fixture.CreateDbContext();
        Assert.Empty(await check.ArkNovaGameSessionSpecialCardAssignments.ToListAsync(Token));
        Assert.Equal(5, await check.ArkNovaSpecialCards.CountAsync(Token));
    }

    [Fact(DisplayName = "Initialization creates current schema and reference data")]
    public async Task InitializationCreatesCurrentSchemaAndReferenceDataAsync() {
        await using SpecialCardDatabase fixture = await SpecialCardDatabase.CreateAsync();
        await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
        Assert.Single(await db.Games.ToListAsync(Token));
        Assert.NotEmpty(await db.ArkNovaZooPlans.ToListAsync(Token));
        // Stable transfer identities defined in docs/Games/ArkNova/DATA_MODEL.md, section 5.
        Assert.Equal(new Guid[] {
            new("a11c0001-0000-4000-8000-000000000001"),
            new("a11c0001-0000-4000-8000-000000000002"),
            new("a11c0001-0000-4000-8000-000000000003"),
            new("a11c0001-0000-4000-8000-000000000004"),
            new("a11c0001-0000-4000-8000-000000000005")
        },
            (await db.ArkNovaSpecialCards.Select(card => card.Id).ToArrayAsync(Token)).Order());
        Assert.Empty(await db.ArkNovaGameSessionSpecialCardAssignments.ToListAsync(Token));
    }

    [Fact(DisplayName = "Repeated initialization preserves card edits and assignments")]
    public async Task RepeatedInitializationPreservesCardEditsAssignmentsAsync() {
        await using SpecialCardDatabase fixture = await SpecialCardDatabase.CreateAsync();
        GameSession gameSession = await fixture.AddSessionAsync(true);
        Guid cardId = ArkNovaSpecialCardDefaults.SunBear;
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext()) {
            db.Add(new ArkNovaGameSessionSpecialCardAssignment(gameSession.Id, fixture.A.Id, cardId));
            await db.SaveChangesAsync(Token);
        }
        await fixture.Cards.UpdateAsync(cardId, "Mein Bär", ArkNovaCardSymbol.Science, null, null, Token);
        await fixture.Cards.SetArchivedAsync(cardId, true, Token);
        Guid customId = await fixture.Cards.CreateAsync("Eigene Karte", null, null, null, Token);

        await new DatabaseInitializer(fixture, [new ArkNovaReferenceDataSeeder()]).InitializeAsync(Token);
        await new DatabaseInitializer(fixture, [new ArkNovaReferenceDataSeeder()]).InitializeAsync(Token);

        IReadOnlyList<ArkNovaSpecialCardData> cards = await fixture.CardQuery.ListAsync(true, Token);
        Assert.Equal(6, cards.Count);
        Assert.Contains(cards, card => card.Card.Id == customId);
        ArkNovaSpecialCardData edited = cards.Single(card => card.Card.Id == cardId);
        Assert.Equal("Mein Bär", edited.Name);
        Assert.Equal(ArkNovaCardSymbol.Science, edited.Card.Symbol1);
        Assert.True(edited.Card.IsArchived);
        ArkNovaGameSessionResultData data = (await fixture.Scoring.GetResultAsync(gameSession.Id, Token))!;
        Assert.Equal(GameSessionStatus.Completed, data.GameSession.Status);
        Assert.Equal(2, data.GameSession.Players.Count);
        Assert.Equal(cardId, Assert.Single(data.SpecialCards).SpecialCardId);
    }
}

internal sealed class SpecialCardDatabase : IDbContextFactory<BoardgameTrackerDbContext>, IAsyncDisposable {
    public SaveProbe? SaveInterceptor { get; set; }

    public Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor? ReadInterceptor { get; set; }

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    public Player A { get; } = new("Anna");
    public Player B { get; } = new("Ben");
    public Group Group { get; private set; } = null!;
    private Guid _gameId;
    public ArkNovaSessionQuery Scoring => new(this, TestGameContent.Create());
    public ArkNovaSpecialCardQuery CardQuery => new(this, TestGameContent.Create());
    public ArkNovaSpecialCardUseCase Cards => new(this, TestGameContent.Create());
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    public BoardgameTrackerDbContext CreateDbContext() {
        DbContextOptionsBuilder<BoardgameTrackerDbContext> options = new();
        options.UseTestSqlite(_connection);
        if (SaveInterceptor != null)
            options.AddInterceptors(SaveInterceptor);
        if (ReadInterceptor != null)
            options.AddInterceptors(ReadInterceptor);
        return new(options.Options);
    }

    public static async Task<SpecialCardDatabase> CreateAsync() {
        SpecialCardDatabase fixture = new();
        await fixture._connection.OpenAsync(Token);
        await new DatabaseInitializer(fixture, [new ArkNovaReferenceDataSeeder()]).InitializeAsync(Token);
        await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
        fixture._gameId = await db.Games.Select(game => game.Id).SingleAsync(Token);
        fixture.Group = new("Freitag", [fixture.A.Id, fixture.B.Id]);
        db.AddRange(fixture.A, fixture.B, fixture.Group);
        await db.SaveChangesAsync(Token);
        return fixture;
    }

    public async Task<GameSession> AddSessionAsync(bool completed) {
        DateTimeOffset start = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);
        GameSession gameSession = new(_gameId, Group.Id, start, [A.Id, B.Id]);
        gameSession.BeginScoring(start.AddHours(1));
        if (completed) {
            gameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == A.Id).Placement = 1;
            gameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == B.Id).Placement = 2;
            gameSession.Complete(start.AddHours(2));
        }
        ArkNovaGameSessionPlayer firstAnSessionPlayer = new(gameSession.Id, A.Id, 1);
        ArkNovaGameSessionPlayer secondAnSessionPlayer = new(gameSession.Id, B.Id, 3);
        firstAnSessionPlayer.SetScoreValues(90, 7, 10);
        secondAnSessionPlayer.SetScoreValues(70, 7, 9);
        await using BoardgameTrackerDbContext db = CreateDbContext();
        db.AddRange(gameSession, firstAnSessionPlayer, secondAnSessionPlayer);
        gameSession.CaptureColors(new Dictionary<Guid, PlayerColor> { [A.Id] = PlayerColor.Blue, [B.Id] = PlayerColor.Red });
        await db.SaveChangesAsync(Token);
        return gameSession;
    }

    public ValueTask DisposeAsync()
        => _connection.DisposeAsync();
}
