using System.Data.Common;
using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;
using BoardgameTracker.App.Games.ArkNova.Features.SpecialCards;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ArkNova.Persistence.Seeding;
using BoardgameTracker.Application.Games.ArkNova.Settings;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Games.ArkNova.SpecialCards;

public sealed class ArkNovaScoringAndFilterTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "Card filtering publishes the latest selection after a pending read")]
    public async Task CardFilteringPublishesLatestSelectionAfterPendingReadAsync() {
        await using SpecialCardDatabase database = await SpecialCardDatabase.CreateAsync();
        await database.Cards.SetArchivedAsync(ArkNovaSpecialCardDefaults.SunBear, true, Token);
        CardReadProbe read = new();
        database.ReadInterceptor = read;
        ArkNovaSpecialCardsViewModel vm = new(database.CardQuery, NullLogger<ArkNovaSpecialCardsViewModel>.Instance);

        Task load = vm.LoadAsync();
        await read.Started.Task.WaitAsync(Token);
        try {
            Assert.True(vm.IsBusy);
            vm.ShowArchived = true;
        } finally {
            read.Release.TrySetResult();
        }
        await load;

        Assert.False(vm.IsBusy);
        Assert.Null(vm.ErrorMessage);
        Assert.Contains(vm.Cards, item => item.Card.Card.Id == ArkNovaSpecialCardDefaults.SunBear && item.IsArchived);
    }

    [Fact(DisplayName = "Deleted Ark Nova corrections remain locked when the page reappears")]
    public async Task DeletedCorrectionStaysLockedAsync() {
        await using SpecialCardDatabase database = await SpecialCardDatabase.CreateAsync();
        GameSession gameSession = await database.AddSessionAsync(true);
        ArkNovaScoringViewModel editor = new(new(database), new(database, TimeProvider.System), database.Scoring, new(database, TimeProvider.System),
            new ScoringSettingsStub(), new(null!, null!), NullLogger<ArkNovaScoringViewModel>.Instance);
        await editor.LoadAsync(gameSession.Id, Token);
        Assert.True(editor.CanComplete);

        editor.MarkDeleted();
        await editor.LoadAsync(gameSession.Id, Token);

        Assert.True(editor.IsScoringContentEnabled);
        Assert.False(editor.CanEditScoring);
        Assert.False(editor.TryBeginNavigation());
        Assert.False(editor.CanComplete);
        Assert.True(editor.TryBeginNavigation(isReturn: true));
        Assert.False(editor.TryBeginNavigation(isReturn: true));
        editor.EndNavigation();
        Assert.True(editor.TryBeginNavigation(isReturn: true));
    }

    [Fact(DisplayName = "Tie resolution changes the save label when a correction draft arrives")]
    public async Task TieResolutionLabelsCorrectionAsync() {
        await using SpecialCardDatabase database = await SpecialCardDatabase.CreateAsync();
        GameSession gameSession = await database.AddSessionAsync(true);
        ArkNovaTieResolutionViewModel ties = new(new(database, TimeProvider.System), database.Scoring, new(database, TimeProvider.System));
        Assert.Equal("Wertung speichern", ties.FinishText);

        ties.Draft = new((await database.Scoring.GetResultAsync(gameSession.Id, Token))!);

        Assert.Equal("Korrektur speichern", ties.FinishText);
    }

    [Theory(DisplayName = "Retrying navigation after scoring skips the completed write")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetryingNavigationAfterScoringSkipsCompletedWriteAsync(bool historical) {
        await using SpecialCardDatabase database = await SpecialCardDatabase.CreateAsync();
        GameSession gameSession = await database.AddSessionAsync(historical);
        ArkNovaScoringViewModel vm = new(new(database), new(database, TimeProvider.System), database.Scoring, new(database, TimeProvider.System),
            new ScoringSettingsStub(), new(null!, null!), NullLogger<ArkNovaScoringViewModel>.Instance);
        await vm.LoadAsync(gameSession.Id, Token);
        Assert.True(vm.CanComplete);
        Assert.Equal(historical, vm.IsHistorical);

        // Exercise the retry after an actual correction. An unchanged draft needs no write.
        if (historical)
            vm.Draft!.SetScore(database.A.Id, 90, 7, 11);

        SaveProbe writes = new();
        database.SaveInterceptor = writes;
        TaskCompletionSource<bool> navigationStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource navigation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int attempts = 0;
        Task complete = vm.CompleteAsync(hasTies => {
            attempts++;
            navigationStarted.SetResult(hasTies);
            return navigation.Task;
        }, Token);

        try {
            Assert.False(await navigationStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), Token));
            Assert.True(vm.IsSaveCompleted);
            Assert.False(vm.CanComplete);
            await vm.CompleteAsync(_ => {
                attempts++;
                return Task.CompletedTask;
            }, Token);
            Assert.Equal(1, attempts);
        } finally {
            navigation.TrySetException(new InvalidOperationException("Navigation failed."));
        }
        await complete;
        Assert.Equal(AppResources.NavigationAfterSaveFailed, vm.ErrorMessage);
        Assert.False(vm.CanEditScoring);
        int writesAfterCompletion = writes.SaveCount;
        Assert.True(writesAfterCompletion > 0);

        await vm.LoadAsync(gameSession.Id, Token);
        Assert.True(vm.CanComplete);
        Assert.Equal(historical, vm.IsHistorical);
        bool? retryHasTies = null;
        await vm.CompleteAsync(hasTies => {
            retryHasTies = hasTies;
            attempts++;
            return Task.CompletedTask;
        }, Token);

        Assert.False(retryHasTies);
        Assert.Equal(2, attempts);
        Assert.Equal(writesAfterCompletion, writes.SaveCount);
        Assert.Null(vm.ErrorMessage);
        Assert.Equal(GameSessionStatus.Completed, (await database.Scoring.GetResultAsync(gameSession.Id, Token))!.GameSession.Status);
    }

    private sealed class ScoringSettingsStub : IArkNovaSettingsStore {
        public ArkNovaSettings Get()
            => ArkNovaSettings.Default;

        public void Save(ArkNovaSettings settings)
            => throw new NotSupportedException();
    }

    private sealed class CardReadProbe : DbCommandInterceptor {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) {
            if (Started.TrySetResult())
                await Release.Task.WaitAsync(Token);
            return result;
        }
    }
}
