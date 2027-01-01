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
        return await (from player in db.ArkNovaGameSessionPlayers
                      join session in db.GameSessions on player.GameSessionId equals session.Id
                      where session.Id == gameSessionId && player.PlayerId == playerId && session.Game.Key == ArkNovaGame.Key
                      select new ArkNovaScoringPlayer(player, session.Group.Name,
                          new GameSessionTiming(session.StartedAt, session.EndedAt, null, session.PausedDuration, session.AdministrationDuration)))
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

public sealed record ArkNovaScoringPlayer(ArkNovaGameSessionPlayer Player, string GroupName, GameSessionTiming Timing);
