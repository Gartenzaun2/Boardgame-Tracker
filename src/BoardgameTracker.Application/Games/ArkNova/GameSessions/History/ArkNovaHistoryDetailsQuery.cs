using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.Application.Games.ArkNova.Settings;
using BoardgameTracker.Application.History;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.History;

/// <summary>Uses confirmed first places for the winning plans, independently of the current score display scale.</summary>
public sealed class ArkNovaHistoryDetailsQuery(ArkNovaContent content, IArkNovaSettingsStore settings,
    string winnerPlanDescription) : IHistoryDetailsQuery {
    public bool Supports(string gameKey)
        => gameKey == ArkNovaGame.Key;

    public async Task<Dictionary<Guid, HistoryDetails>> LoadAsync(BoardgameTrackerDbContext db, IQueryable<Guid> gameSessionIds, CancellationToken token) {
        var anSessionPlayers = await db.ArkNovaGameSessionPlayers.Where(anSessionPlayer => gameSessionIds.Contains(anSessionPlayer.GameSessionId))
            .Select(anSessionPlayer => new {
                anSessionPlayer.GameSessionId, anSessionPlayer.PlayerId, anSessionPlayer.SessionPlayer.Placement, anSessionPlayer.SelectedZooPlanNumber,
                anSessionPlayer.Attractiveness, anSessionPlayer.Conservation
            }).ToArrayAsync(token);
        IReadOnlyDictionary<int, string> plans = await content.ReadZooPlanNamesAsync(db, token);
        ArkNovaScoringDisplayMode mode = settings.Get().ScoringDisplayMode;
        return anSessionPlayers.GroupBy(anSessionPlayer => anSessionPlayer.GameSessionId).ToDictionary(group => group.Key, group => {
            string winnerPlans = string.Join(", ", group.Where(anSessionPlayer => anSessionPlayer.Placement == 1)
                .OrderBy(anSessionPlayer => anSessionPlayer.SelectedZooPlanNumber)
                .Select(anSessionPlayer => plans.GetValueOrDefault(anSessionPlayer.SelectedZooPlanNumber))
                .Where(name => !string.IsNullOrWhiteSpace(name)));
            bool hasWinnerPlan = winnerPlans.Length > 0;
            return new HistoryDetails(PrimaryInformation: hasWinnerPlan ? winnerPlans : null,
                TrophyDescription: hasWinnerPlan ? winnerPlanDescription : null,
                CalculatedPoints: group.ToDictionary(anSessionPlayer => anSessionPlayer.PlayerId,
                    anSessionPlayer => DisplayScore(anSessionPlayer.Attractiveness, anSessionPlayer.Conservation, mode)));
        });
    }

    /// <summary>History and preview share the current score scale. Incomplete historical inputs yield no score.</summary>
    public static int? DisplayScore(int? attractiveness, int? conservation, ArkNovaScoringDisplayMode mode) {
        if (attractiveness is not int appeal || conservation is not int value)
            return null;

        return mode == ArkNovaScoringDisplayMode.Old
            ? ArkNovaScoringRules.CalculateOldScore(appeal, value)
            : ArkNovaScoringRules.CalculateNewScore(appeal, value);
    }
}
