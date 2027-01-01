using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Application.Persistence;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;

/// <summary>Reads live score inputs and previews the ranking without committing a result.</summary>
public sealed class ArkNovaScoringQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public ArkNovaScoringQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    /// <summary>Finds a participant in any session phase. Only score writes require the scoring phase.</summary>
    public async Task<ArkNovaScoringPlayer?> FindSessionPlayerAsync(Guid gameSessionId, Guid playerId, CancellationToken token = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(token);
        return await (from anSessionPlayer in db.ArkNovaGameSessionPlayers
                      join gameSession in db.GameSessions on anSessionPlayer.GameSessionId equals gameSession.Id
                      where gameSession.Id == gameSessionId && anSessionPlayer.PlayerId == playerId && gameSession.Game.Key == ArkNovaGame.Key
                      select new ArkNovaScoringPlayer(anSessionPlayer, gameSession.Group.Name,
                          new GameSessionTiming(gameSession.StartedAt, gameSession.EndedAt, gameSession.PausedAt,
                              gameSession.PausedDuration, gameSession.AdministrationDuration)))
            .SingleOrDefaultAsync(token);
    }

    public async Task<ArkNovaGameSessionCompletionPlan> PrepareCompletionAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var (gameSession, anSessionPlayers) = await ArkNovaSessionQuery.LoadAsync(db, gameSessionId, GameSessionStatus.Scoring, trackChanges: false, cancellationToken)
            ?? throw new InvalidOperationException("Missing scoring session.");
        return ArkNovaGameSessionCompletionPlan.CreateForScoring(gameSession, anSessionPlayers);
    }
}

/// <summary>Loads the single-player input and its header context together, including the end time fixed before scoring.</summary>
public sealed record ArkNovaScoringPlayer(ArkNovaGameSessionPlayer SessionPlayer, string GroupName, GameSessionTiming Timing);
