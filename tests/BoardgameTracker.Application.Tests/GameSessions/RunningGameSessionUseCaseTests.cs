using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Application.Persistence;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Application.Tests.GameSessions;

public sealed class RunningGameSessionUseCaseTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "Pause survives reload and can be repeated before scoring")]
    public async Task PauseSurvivesReloadAndCanBeRepeatedBeforeScoringAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        GameSession gameSession = await database.AddSessionAsync();
        DateTimeOffset start = gameSession.StartedAt;
        RunningGameSessionUseCase running = new(database);

        GameSessionTiming paused = await running.SetPausedAsync(gameSession.Id, true, start.AddMinutes(10), Token);
        Assert.Equal(paused, await running.SetPausedAsync(gameSession.Id, true, start.AddMinutes(12), Token));
        await using (BoardgameTrackerDbContext reopened = database.CreateDbContext()) {
            GameSession loaded = await reopened.GameSessions.SingleAsync(Token);
            Assert.Equal(GameSessionStatus.Running, loaded.Status);
            Assert.Equal(paused, loaded.GetTiming());
            Assert.Equal(TimeSpan.FromMinutes(10), loaded.GetTiming().GetNetDuration(start.AddMinutes(22)));
        }

        GameSessionTiming resumed = await new RunningGameSessionUseCase(database).SetPausedAsync(
            gameSession.Id, false, start.AddMinutes(25), Token);
        Assert.Equal(TimeSpan.FromMinutes(15), resumed.PausedDuration);
        Assert.Equal(resumed, await running.SetPausedAsync(gameSession.Id, false, start.AddMinutes(28), Token));
        await running.SetPausedAsync(gameSession.Id, true, start.AddMinutes(30), Token);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            running.SetPausedAsync(gameSession.Id, false, start.AddMinutes(29), Token));

        DateTimeOffset end = start.AddMinutes(45);
        await running.BeginScoringAsync(gameSession.Id, end, Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => running.SetPausedAsync(gameSession.Id, true, end, Token));
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        GameSession scoring = await db.GameSessions.SingleAsync(Token);
        Assert.Null(scoring.PausedAt);
        Assert.Equal(start, scoring.StartedAt);
        Assert.Equal(end, scoring.EndedAt);
        Assert.Equal(TimeSpan.FromMinutes(30), scoring.PausedDuration);
        Assert.Equal(TimeSpan.FromMinutes(15), scoring.GetTiming().GetNetDuration(end.AddDays(1)));
    }

    [Fact(DisplayName = "Starting scoring persists the new state")]
    public async Task StartingScoringPersistsNewStateAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        GameSession gameSession = await database.AddSessionAsync();

        RunningGameSessionUseCase useCase = new(database);
        DateTimeOffset endedAt = gameSession.StartedAt.AddHours(2);

        await useCase.BeginScoringAsync(gameSession.Id, endedAt, Token);

        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        gameSession = await db.GameSessions.SingleAsync(Token);
        Assert.Equal(GameSessionStatus.Scoring, gameSession.Status);
        Assert.Equal(endedAt, gameSession.EndedAt);
        Assert.Equal(TimeSpan.Zero, gameSession.PausedDuration);
        Assert.Equal(TimeSpan.FromHours(2), gameSession.GetTiming().GetNetDuration(endedAt));
    }

    [Fact(DisplayName = "Discarding deletes the running game")]
    public async Task DiscardingDeletesRunningGameAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        GameSession gameSession = await database.AddSessionAsync();

        RunningGameSessionUseCase useCase = new(database);

        await useCase.SetPausedAsync(gameSession.Id, true, gameSession.StartedAt.AddMinutes(1), Token);
        await useCase.DiscardAsync(gameSession.Id, Token);

        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Assert.Empty(await db.GameSessions.ToArrayAsync(Token));
        Assert.Empty(await db.GameSessionPlayers.ToArrayAsync(Token));
    }

    [Fact(DisplayName = "Only running games can enter scoring")]
    public async Task OnlyRunningGamesCanEnterScoringAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        GameSession gameSession = await database.AddSessionAsync();
        RunningGameSessionUseCase useCase = new(database);
        DateTimeOffset endedAt = gameSession.StartedAt.AddMinutes(1);
        await useCase.BeginScoringAsync(gameSession.Id, endedAt, Token);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            useCase.BeginScoringAsync(gameSession.Id, endedAt.AddMinutes(1), Token));

        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        GameSession stored = await verify.GameSessions.SingleAsync(Token);
        Assert.Equal(GameSessionStatus.Scoring, stored.Status);
        Assert.Equal(endedAt, stored.EndedAt);
        Assert.Equal(endedAt, stored.ModifiedAt);
    }
}
