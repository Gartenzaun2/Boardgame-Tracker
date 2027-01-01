using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.Settings;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.History;

using BoardgameTracker.Application.Games.ArkNova.Persistence.Seeding;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.History;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.GameSessions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Games.ArkNova.GameSessions.History;

public sealed class HistoryTests {
    private sealed class SettingsStub : IArkNovaSettingsStore {
        public ArkNovaSettings Get() => ArkNovaSettings.Default;
        public void Save(ArkNovaSettings settings) => throw new NotSupportedException();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "History orders completed games and shows current player names")]
    public async Task HistoryOrdersCompletedGamesShowsCurrentPlayerNamesAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(Token);
        GameSession newer = await fixture.AddAsync(GameSessionStatus.Completed, 2, Token);
        await fixture.AddAsync(GameSessionStatus.Running, 3, Token);
        await fixture.AddAsync(GameSessionStatus.Scoring, 4, Token);
        IReadOnlyList<HistoryGameSession> rows = await new CompletedGameSessionsQuery(fixture).ListAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, rows.Count);
        Assert.Equal(newer.Id, rows[0].GameSessionId);
        Assert.Equal(fixture.B.Id, rows[0].Players[0].PlayerId);
        Assert.Empty(await new CompletedGameSessionsQuery(fixture).ListAsync("other", cancellationToken: Token));
        Assert.Empty(await new CompletedGameSessionsQuery(fixture).ListAsync(groupId: Guid.NewGuid(), cancellationToken: Token));
        Assert.Equal(2, (await new CompletedGameSessionsQuery(fixture).ListAsync(ArkNovaGame.Key, fixture.Group.Id, Token)).Count);
        await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
        Player player = await db.Players.AsTracking().SingleAsync(candidate => candidate.Id == fixture.B.Id, Token);
        player.Name = "Renamed";
        Group group = await db.Groups.AsTracking().SingleAsync(Token);
        group.Name = "Current group";
        await db.SaveChangesAsync(Token);
        rows = await new CompletedGameSessionsQuery(fixture).ListAsync(cancellationToken: Token);
        Assert.Equal("Renamed", rows[0].Players[0].Name);
        Assert.Equal("Current group", rows[0].GroupName);
    }

    [Fact(DisplayName = "Correction recalculates ties and preserves setup atomically")]
    public async Task CorrectionRecalculatesTiesPreservesSetupAtomicallyAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(Token);
        ArkNovaHistoryCorrectionUseCase useCase = new(fixture, TimeProvider.System);
        ArkNovaHistoryCorrectionDraft draft = new((await new ArkNovaSessionQuery(fixture, TestGameContent.Create()).GetResultAsync(fixture.Completed.Id, Token))!);
        Assert.Equal(fixture.B.Id, draft.PlayersByPlacement().ElementAt(0).PlayerId);
        CompletedGameSessionsQuery history = new(fixture, [new ArkNovaHistoryDetailsQuery(TestGameContent.Create(), new SettingsStub(), AppResources.ArkNovaWinnerPlan)]);
        HistoryGameSession original = Assert.Single(await history.ListAsync(cancellationToken: Token));
        Assert.Equal("Silbersee", original.Details.PrimaryInformation);
        Assert.True(original.Details.ShowTrophy);
        Assert.Equal("Zooplan des Siegers", original.Details.TrophyDescription);
        draft.SetScore(fixture.A.Id, 80, 7, 10);
        draft.SetCard(fixture.B.Id, ArkNovaSpecialCardDefaults.SunBear, true);
        draft.SetCard(fixture.A.Id, ArkNovaSpecialCardDefaults.AfricanElephant, false);
        ArkNovaHistoryCorrectionDraft before = new((await new ArkNovaSessionQuery(fixture, TestGameContent.Create()).GetResultAsync(fixture.Completed.Id, Token))!);
        Assert.Equal(70, before.Data.Players.Single(anSessionPlayer => anSessionPlayer.PlayerId == fixture.A.Id).Attractiveness);
        Assert.Contains(before.Data.SpecialCards, assignment => assignment.SpecialCardId == ArkNovaSpecialCardDefaults.AfricanElephant);
        ArkNovaGameSessionCompletionPlan plan = useCase.CreateCorrectionCompletionPlan(draft);
        Assert.True(plan.HasTies);
        await Assert.ThrowsAsync<ArgumentException>(() => useCase.SaveCorrectionAsync(draft, new Dictionary<Guid, int> { [fixture.A.Id] = 4, [fixture.B.Id] = 1 }, Token));
        await useCase.SaveCorrectionAsync(draft, new Dictionary<Guid, int> { [fixture.A.Id] = 1, [fixture.B.Id] = 2 }, Token);
        ArkNovaHistoryCorrectionDraft saved = new((await new ArkNovaSessionQuery(fixture, TestGameContent.Create()).GetResultAsync(fixture.Completed.Id, Token))!);
        Assert.Equal(fixture.A.Id, saved.PlayersByPlacement().ElementAt(0).PlayerId);
        HistoryGameSession updated = Assert.Single(await history.ListAsync(cancellationToken: Token));
        Assert.Equal(fixture.A.Id, updated.Players[0].PlayerId);
        Assert.Equal("Aussichtsplattform", updated.Details.PrimaryInformation);
        Assert.NotEqual(original.Players[1].Points, updated.Players[0].Points);
        Assert.Equal(GameSessionStatus.Completed, saved.Data.GameSession.Status);
        Assert.Equal(fixture.Completed.StartedAt, saved.Data.GameSession.GetTiming().StartedAt);
        Assert.Equal(fixture.Completed.EndedAt, saved.Data.GameSession.GetTiming().EndedAt);
        Assert.Equal(fixture.Completed.PausedDuration, saved.Data.GameSession.GetTiming().PausedDuration);
        Assert.Null(saved.Data.GameSession.GetTiming().PausedAt);
        Assert.Contains(saved.Data.SpecialCards, assignment => assignment.PlayerId == fixture.B.Id && assignment.SpecialCardId == ArkNovaSpecialCardDefaults.SunBear);
        Assert.DoesNotContain(saved.Data.SpecialCards, assignment => assignment.SpecialCardId == ArkNovaSpecialCardDefaults.AfricanElephant);
        Assert.Equal(PlayerColor.Blue, saved.Data.GameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == fixture.A.Id).Color!.Value);
        Assert.Equal(1, saved.Data.Players.Single(anSessionPlayer => anSessionPlayer.PlayerId == fixture.A.Id).SelectedZooPlanNumber);
        Assert.False(useCase.CreateCorrectionCompletionPlan(saved).HasTies); // Existing resolved tie preserved.
        saved.SetScore(fixture.A.Id, 90, 7, null);
        ArkNovaGameSessionCompletionPlan noTie = useCase.CreateCorrectionCompletionPlan(saved);
        Assert.False(noTie.HasTies);
        Assert.Equal(1, noTie.DefaultPlacementsByPlayerId[fixture.A.Id]);
        await useCase.SaveCorrectionAsync(saved, noTie.DefaultPlacementsByPlayerId, Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ArkNovaScoringUseCase(fixture, TimeProvider.System).SavePlayerScoreAsync(fixture.Completed.Id, fixture.A.Id, 1, 1, null, Token));
    }

    [Fact(DisplayName = "Deleting history removes dependents and protects running games")]
    public async Task DeletingHistoryRemovesDependentsProtectsRunningGamesAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(Token);
        DeleteCompletedGameSessionUseCase useCase = new(fixture);
        GameSession running = await fixture.AddAsync(GameSessionStatus.Running, 3, Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.DeleteAsync(running.Id, ArkNovaGame.Key, Token));
        ArkNovaSessionQuery query = new(fixture, TestGameContent.Create());
        ArkNovaGameSessionResultData result = Assert.IsType<ArkNovaGameSessionResultData>(await query.GetResultAsync(running.Id, Token));
        Assert.Throws<InvalidOperationException>(() => new ArkNovaHistoryCorrectionDraft(result));
        await useCase.DeleteAsync(fixture.Completed.Id, ArkNovaGame.Key, Token);
        await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
        Assert.False(await db.GameSessionPlayers.AnyAsync(sessionPlayer => sessionPlayer.GameSessionId == fixture.Completed.Id, Token));
        Assert.False(await db.ArkNovaGameSessionPlayers.AnyAsync(anSessionPlayer => anSessionPlayer.GameSessionId == fixture.Completed.Id, Token));
        Assert.False(await db.ArkNovaGameSessionSpecialCardAssignments.AnyAsync(assignment => assignment.GameSessionId == fixture.Completed.Id, Token));
        Assert.Equal(2, await db.Players.CountAsync(Token));
        Assert.Equal(1, await db.Groups.CountAsync(Token));
    }

    [Theory(DisplayName = "Navigation, live play and results resolve the same session according to status")]
    [InlineData(GameSessionStatus.Running)]
    [InlineData(GameSessionStatus.Scoring)]
    [InlineData(GameSessionStatus.Completed)]
    public async Task ReadsSessionByStatusAsync(GameSessionStatus status) {
        await using Fixture fixture = await Fixture.CreateAsync(Token);
        GameSession gameSession = await fixture.AddAsync(status, 2, Token);
        ServiceCollection services = new();
        services.AddSingleton<IDbContextFactory<BoardgameTrackerDbContext>>(fixture);
        services.AddSingleton(TestGameContent.Create());
        await using ServiceProvider provider = services.BuildServiceProvider();
        ArkNovaSessionQuery query = ActivatorUtilities.CreateInstance<ArkNovaSessionQuery>(provider);
        GameSessionsQuery shared = ActivatorUtilities.CreateInstance<GameSessionsQuery>(provider);

        Assert.Equal(status, await query.GetStatusAsync(gameSession.Id, Token));
        Assert.Equal(status != GameSessionStatus.Completed, await shared.GetOpenAsync(gameSession.Id, Token) != null);
        Assert.Equal(status == GameSessionStatus.Running, await shared.GetRunningAsync(gameSession.Id, Token) != null);
        Assert.Equal(status == GameSessionStatus.Running, await query.GetRunningAsync(gameSession.Id, Token) != null);
        ArkNovaGameSessionResultData result = Assert.IsType<ArkNovaGameSessionResultData>(await query.GetResultAsync(gameSession.Id, Token));
        Assert.Equal(status, result.GameSession.Status);
        Assert.Single(result.SpecialCards);
        Assert.Equal(2, result.Players.Count);
        Assert.All(result.Players, player => Assert.Same(player.SessionPlayer,
            result.GameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == player.PlayerId)));
        ArkNovaScoringQuery scoring = new(fixture);
        Assert.Equal(fixture.A.Id, (await scoring.FindSessionPlayerAsync(gameSession.Id, fixture.A.Id, Token))!.SessionPlayer.PlayerId);
    }

    private sealed class Fixture : IDbContextFactory<BoardgameTrackerDbContext>, IAsyncDisposable {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        public Player A { get; } = new("Anna"); public Player B { get; } = new("Ben");
        public Group Group { get; private set; } = null!;

        private Game game = new(ArkNovaGame.Key, ArkNovaGame.Name, ArkNovaGame.BadgeText, ArkNovaGame.MinPlayers, ArkNovaGame.MaxPlayers);
        public GameSession Completed { get; private set; } = null!;

        public BoardgameTrackerDbContext CreateDbContext()
            => new(new DbContextOptionsBuilder<BoardgameTrackerDbContext>().UseTestSqlite(connection).Options);

        public static async Task<Fixture> CreateAsync(CancellationToken cancellationToken) {
            Fixture fixture = new();
            await fixture.connection.OpenAsync(cancellationToken);
            await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
            await db.Database.EnsureCreatedAsync(cancellationToken);
            db.AddRange(ArkNovaSpecialCardDefaults.Create());
            fixture.Group = new("Group", [fixture.A.Id, fixture.B.Id]);
            db.AddRange(fixture.A, fixture.B, fixture.Group, fixture.game, new ArkNovaZooPlan(1), new ArkNovaZooPlan(2), new ArkNovaZooPlan(3), new ArkNovaZooPlan(4));
            await db.SaveChangesAsync(cancellationToken);
            fixture.Completed = await fixture.AddAsync(GameSessionStatus.Completed, 1, cancellationToken);
            return fixture;
        }

        public async Task<GameSession> AddAsync(GameSessionStatus status, int day, CancellationToken cancellationToken) {
            DateTimeOffset start = new(2026, 10, day, 12, 0, 0, TimeSpan.Zero);
            GameSession gameSession = new(game.Id, Group.Id, start, [A.Id, B.Id]);
            if (status != GameSessionStatus.Running) {
                gameSession.SetPaused(true, start.AddMinutes(50));
                gameSession.BeginScoring(start.AddHours(1));
            }
            if (status == GameSessionStatus.Completed) {
                gameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == A.Id).Placement = 2;
                gameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == B.Id).Placement = 1;
                gameSession.Complete(start.AddHours(2));
            }
            await using BoardgameTrackerDbContext db = CreateDbContext();
            db.Add(gameSession);
            ArkNovaGameSessionPlayer firstAnSessionPlayer = new(gameSession.Id, A.Id, 1);
            gameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == A.Id).CaptureColor(PlayerColor.Blue);
            firstAnSessionPlayer.SetScoreValues(70, 7, null);
            ArkNovaGameSessionPlayer secondAnSessionPlayer = new(gameSession.Id, B.Id, 3);
            gameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == B.Id).CaptureColor(PlayerColor.Red);
            secondAnSessionPlayer.SetScoreValues(80, 7, null);
            db.AddRange(firstAnSessionPlayer, secondAnSessionPlayer, new ArkNovaGameSessionSpecialCardAssignment(gameSession.Id, A.Id, ArkNovaSpecialCardDefaults.AfricanElephant));
            await db.SaveChangesAsync(cancellationToken);
            return gameSession;
        }

        public ValueTask DisposeAsync()
            => connection.DisposeAsync();
    }
}
