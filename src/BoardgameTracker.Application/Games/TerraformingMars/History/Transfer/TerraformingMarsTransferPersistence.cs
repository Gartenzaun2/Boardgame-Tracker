using BoardgameTracker.Core.GameSessions;
using System.Text.Json;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using static BoardgameTracker.Application.Games.TerraformingMars.History.Transfer.TerraformingMarsTransferSchema;

namespace BoardgameTracker.Application.Games.TerraformingMars.History.Transfer;

/// <summary>Matches only referenced user material by typed GUID. Local edits always survive import.</summary>
public sealed class TerraformingMarsTransferPersistence(string planLabel = "Plans", string corporationLabel = "Corporations") : IGameTransferPersistence {
    public string GameKey => TerraformingMarsGame.Key;
    public int SchemaVersion => 1;

    public async Task<JsonElement> ReadSnapshotAsync(BoardgameTrackerDbContext db, CancellationToken cancellationToken) {
        var plans = await db.Set<TerraformingMarsPlan>().OrderBy(plan => plan.Id)
            .Select(plan => new { Id = plan.Id.Value, plan.UserName, plan.IsArchived }).ToArrayAsync(cancellationToken);
        var corporations = await db.Set<TerraformingMarsCorporation>().OrderBy(corporation => corporation.Id)
            .Select(corporation => new { Id = corporation.Id.Value, corporation.UserName, corporation.IsArchived }).ToArrayAsync(cancellationToken);
        return JsonSerializer.SerializeToElement(new { plans, corporations }, BgtFormat.JsonOptions);
    }

    public async Task<JsonElement> ExportReferencesAsync(BoardgameTrackerDbContext db, Guid[] gameSessionIds, CancellationToken cancellationToken) {
        TerraformingMarsTransferMaterial[] plans = await db.Set<TerraformingMarsPlan>()
            .Where(plan => plan.UserName != null && db.Set<TerraformingMarsGameSession>()
                .Any(detail => gameSessionIds.Contains(detail.GameSessionId) && detail.PlanId == plan.Id))
            .OrderBy(plan => plan.Id)
            .Select(plan => new TerraformingMarsTransferMaterial(Guid.Parse(plan.Id.Value), plan.UserName!, plan.IsArchived))
            .ToArrayAsync(cancellationToken);
        TerraformingMarsTransferMaterial[] corporations = await db.Set<TerraformingMarsCorporation>()
            .Where(corporation => corporation.UserName != null && db.Set<TerraformingMarsGameSessionPlayer>()
                .Any(player => gameSessionIds.Contains(player.GameSessionId) && player.CorporationId == corporation.Id))
            .OrderBy(corporation => corporation.Id)
            .Select(corporation => new TerraformingMarsTransferMaterial(Guid.Parse(corporation.Id.Value), corporation.UserName!, corporation.IsArchived))
            .ToArrayAsync(cancellationToken);
        return JsonSerializer.SerializeToElement(new TerraformingMarsTransferGame(plans, corporations), BgtFormat.JsonOptions);
    }

    public async Task<IReadOnlyDictionary<Guid, JsonElement>> ExportGameSessionsAsync(BoardgameTrackerDbContext db, Guid[] gameSessionIds, CancellationToken cancellationToken) {
        TerraformingMarsGameSession[] sessions = await db.Set<TerraformingMarsGameSession>().IgnoreAutoIncludes()
            .Where(detail => gameSessionIds.Contains(detail.GameSessionId)).Include(detail => detail.Generations)
            .ToArrayAsync(cancellationToken);
        // Export includes only completed sessions, where every module participant has points.
        var participants = await db.Set<TerraformingMarsGameSessionPlayer>().Where(player => gameSessionIds.Contains(player.GameSessionId))
            .Select(player => new {
                player.GameSessionId,
                Data = new TerraformingMarsTransferPlayer(player.PlayerId, player.SessionPlayer.Color,
                    CorporationKey(player.CorporationId), player.SessionPlayer.Points!.Value)
            }).ToArrayAsync(cancellationToken);
        ILookup<Guid, TerraformingMarsTransferPlayer> playersBySessionId = participants.ToLookup(item => item.GameSessionId, item => item.Data);
        return sessions.ToDictionary(detail => detail.GameSessionId, detail => JsonSerializer.SerializeToElement(
            new TerraformingMarsTransferSession(detail.PlanId?.Value, detail.CaptureCorporations, detail.CaptureGenerations, detail.Drafting,
                detail.CaptureGenerations == true ? detail.Generations.OrderBy(segment => segment.Number)
                    .Select(segment => segment.Duration.Ticks).ToArray() : null,
                playersBySessionId[detail.GameSessionId].ToArray()), BgtFormat.JsonOptions));
    }

    private static string? CorporationKey(TerraformingMarsCorporationId? id)
        => id?.Value;

    public async Task<TransferReferenceCount[]> PreviewAsync(BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> gameSessions, CancellationToken cancellationToken) {
        var (plans, corporations) = await MatchMaterialsAsync(db, game, gameSessions, cancellationToken);
        return [new(plans.Existing, plans.Missing.Length, planLabel), new(corporations.Existing, corporations.Missing.Length, corporationLabel)];
    }

    public async Task ImportAsync(BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> gameSessions,
        IReadOnlyDictionary<Guid, GameSession> sessionsById, IReadOnlyDictionary<Guid, Guid> localPlayerIdsByImportedPlayerId, CancellationToken cancellationToken) {
        var (plans, corporations) = await MatchMaterialsAsync(db, game, gameSessions, cancellationToken);
        db.AddRange(plans.Missing);
        db.AddRange(corporations.Missing);
        foreach (BgtGameSession session in gameSessions) {
            TerraformingMarsTransferSession data = Read<TerraformingMarsTransferSession>(session.Data);
            db.Add(TerraformingMarsGameSession.CreateHistorical(session.Id, ReadPlanId(data.PlanId), data.CaptureCorporations,
                data.CaptureGenerations, data.Drafting, data.GenerationDurationTicks));
            GameSession target = sessionsById[session.Id];
            Dictionary<Guid, TerraformingMarsTransferPlayer> inputsByPlayerId = data.Players.ToDictionary(player => localPlayerIdsByImportedPlayerId[player.PlayerId]);
            if (inputsByPlayerId.Count != target.Players.Count)
                throw new InvalidOperationException("Incomplete imported roster.");
            target.CaptureColors(inputsByPlayerId.Where(pair => pair.Value.Color.HasValue)
                .ToDictionary(pair => pair.Key, pair => pair.Value.Color!.Value));
            foreach (GameSessionPlayer participant in target.Players) {
                TerraformingMarsTransferPlayer input = inputsByPlayerId[participant.PlayerId];
                participant.Points = input.Points;
                db.Add(TerraformingMarsGameSessionPlayer.CreateHistorical(participant, ReadCorporationId(input.CorporationId)));
            }
        }
    }

    private sealed record Matches<T>(int Existing, T[] Missing);

    /// <summary>Prunes references after known sessions have been skipped. Only missing identities are inserted, so local edits win.</summary>
    private static async Task<(Matches<TerraformingMarsPlan> Plans, Matches<TerraformingMarsCorporation> Corporations)> MatchMaterialsAsync(
        BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> sessions, CancellationToken cancellationToken) {
        TerraformingMarsTransferGame content = Read<TerraformingMarsTransferGame>(game.Data);
        HashSet<TerraformingMarsPlanId> usedPlans = [];
        HashSet<TerraformingMarsCorporationId> usedCorporations = [];
        foreach (BgtGameSession session in sessions) {
            TerraformingMarsTransferSession data = Read<TerraformingMarsTransferSession>(session.Data);
            if (ReadPlanId(data.PlanId) is TerraformingMarsPlanId planId)
                usedPlans.Add(planId);
            foreach (TerraformingMarsTransferPlayer player in data.Players) {
                if (ReadCorporationId(player.CorporationId) is TerraformingMarsCorporationId corporationId)
                    usedCorporations.Add(corporationId);
            }
        }

        TerraformingMarsPlan[] plans = content.Plans.Where(entry => usedPlans.Contains(new(entry.Id)))
            .Select(entry => TerraformingMarsPlan.CreateUserDefined(entry.UserName, entry.IsArchived, entry.Id)).ToArray();
        TerraformingMarsCorporation[] corporations = content.Corporations.Where(entry => usedCorporations.Contains(new(entry.Id)))
            .Select(entry => TerraformingMarsCorporation.CreateUserDefined(entry.UserName, entry.IsArchived, entry.Id)).ToArray();

        TerraformingMarsPlan[] localPlans = await db.Set<TerraformingMarsPlan>().Where(plan => plan.UserName != null).ToArrayAsync(cancellationToken);
        TerraformingMarsCorporation[] localCorporations = await db.Set<TerraformingMarsCorporation>()
            .Where(corporation => corporation.UserName != null).ToArrayAsync(cancellationToken);
        TerraformingMarsPlan[] missingPlans = plans.Except(localPlans).ToArray();
        TerraformingMarsCorporation[] missingCorporations = corporations.Except(localCorporations).ToArray();
        return (new(plans.Length - missingPlans.Length, missingPlans), new(corporations.Length - missingCorporations.Length, missingCorporations));
    }
}
