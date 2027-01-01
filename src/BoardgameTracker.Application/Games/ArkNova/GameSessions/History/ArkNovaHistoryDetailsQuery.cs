using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.Application.Games.ArkNova.Settings;
using BoardgameTracker.Application.History;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.History;

public sealed class ArkNovaHistoryDetailsQuery(ArkNovaContent content, IArkNovaSettingsStore settings) : IHistoryDetailsQuery {
    public bool Supports(string gameKey)
        => gameKey == ArkNovaGame.Key;

    public async Task<Dictionary<Guid, HistoryDetails>> LoadAsync(BoardgameTrackerDbContext db, IQueryable<Guid> sessionIds, CancellationToken token) {
        var players = await db.ArkNovaGameSessionPlayers.Where(player => sessionIds.Contains(player.GameSessionId))
            .Select(player => new {
                player.GameSessionId, player.PlayerId, player.SessionPlayer.Placement, player.SelectedZooPlanNumber,
                player.Attractiveness, player.Conservation
            }).ToArrayAsync(token);
        IReadOnlyDictionary<int, string> plans = await content.ReadZooPlanNamesAsync(db, token);
        ArkNovaScoringDisplayMode mode = settings.Get().ScoringDisplayMode;
        return players.GroupBy(player => player.GameSessionId).ToDictionary(group => group.Key, group => {
            string winners = string.Join(", ", group.Where(player => player.Placement == 1)
                .OrderBy(player => player.SelectedZooPlanNumber)
                .Select(player => plans.GetValueOrDefault(player.SelectedZooPlanNumber))
                .Where(name => !string.IsNullOrWhiteSpace(name)));
            return new HistoryDetails(First: winners, ShowTrophy: winners.Length > 0,
                CalculatedPoints: group.ToDictionary(player => player.PlayerId,
                    player => DisplayScore(player.Attractiveness, player.Conservation, mode)));
        });
    }

    public static int? DisplayScore(int? attractiveness, int? conservation, ArkNovaScoringDisplayMode mode) {
        if (attractiveness is not int appeal || conservation is not int value)
            return null;

        return mode == ArkNovaScoringDisplayMode.Old
            ? ArkNovaScoringRules.CalculateOldScore(appeal, value)
            : ArkNovaScoringRules.CalculateNewScore(appeal, value);
    }
}
