using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.History;

/// <summary>Opens a detached draft only for completed games. Changes stay local until the correction is saved.</summary>
public sealed class ArkNovaHistoryCorrectionQuery {
    private readonly ArkNovaGameSessionResultQuery _resultQuery;

    public ArkNovaHistoryCorrectionQuery(ArkNovaGameSessionResultQuery resultQuery) {
        _resultQuery = resultQuery;
    }

    public async Task<ArkNovaHistoryCorrectionDraft> LoadCorrectionDraftAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        ArkNovaGameSessionResultData? gameSessionResult = await _resultQuery.LoadGameSessionResultAsync(gameSessionId, cancellationToken);
        if (gameSessionResult?.Session.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Only completed sessions can be corrected.");
        return new(gameSessionResult);
    }
}
