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
                .Any(tfmSession => gameSessionIds.Contains(tfmSession.GameSessionId) && tfmSession.PlanId == plan.Id))
            .OrderBy(plan => plan.Id)
            .Select(plan => new TerraformingMarsTransferMaterial(Guid.Parse(plan.Id.Value), plan.UserName!, plan.IsArchived))
            .ToArrayAsync(cancellationToken);
        TerraformingMarsTransferMaterial[] corporations = await db.Set<TerraformingMarsCorporation>()
            .Where(corporation => corporation.UserName != null && db.Set<TerraformingMarsGameSessionPlayer>()
                .Any(tfmSessionPlayer => gameSessionIds.Contains(tfmSessionPlayer.GameSessionId) && tfmSessionPlayer.CorporationId == corporation.Id))
            .OrderBy(corporation => corporation.Id)
            .Select(corporation => new TerraformingMarsTransferMaterial(Guid.Parse(corporation.Id.Value), corporation.UserName!, corporation.IsArchived))
            .ToArrayAsync(cancellationToken);
        return JsonSerializer.SerializeToElement(new TerraformingMarsTransferGame(plans, corporations), BgtFormat.JsonOptions);
    }

    public async Task<IReadOnlyDictionary<Guid, JsonElement>> ExportGameSessionsAsync(BoardgameTrackerDbContext db, Guid[] gameSessionIds, CancellationToken cancellationToken) {
        TerraformingMarsGameSession[] tfmSessions = await db.Set<TerraformingMarsGameSession>().IgnoreAutoIncludes()
            .Where(tfmSession => gameSessionIds.Contains(tfmSession.GameSessionId)).Include(tfmSession => tfmSession.Generations)
            .ToArrayAsync(cancellationToken);
        // Export includes only completed sessions, where every module participant has points.
        var participants = await db.Set<TerraformingMarsGameSessionPlayer>().Where(tfmSessionPlayer => gameSessionIds.Contains(tfmSessionPlayer.GameSessionId))
            .Select(tfmSessionPlayer => new {
                tfmSessionPlayer.GameSessionId,
                Data = new TerraformingMarsTransferPlayer(tfmSessionPlayer.PlayerId, tfmSessionPlayer.SessionPlayer.Color,
                    CorporationKey(tfmSessionPlayer.CorporationId), tfmSessionPlayer.SessionPlayer.Points!.Value)
            }).ToArrayAsync(cancellationToken);
        ILookup<Guid, TerraformingMarsTransferPlayer> playersBySessionId = participants.ToLookup(item => item.GameSessionId, item => item.Data);
        return tfmSessions.ToDictionary(tfmSession => tfmSession.GameSessionId, tfmSession => JsonSerializer.SerializeToElement(
            new TerraformingMarsTransferSession(tfmSession.PlanId?.Value, tfmSession.CaptureCorporations, tfmSession.CaptureGenerations, tfmSession.Drafting,
                tfmSession.CaptureGenerations == true ? tfmSession.Generations.OrderBy(segment => segment.Number)
                    .Select(segment => segment.Duration.Ticks).ToArray() : null,
                playersBySessionId[tfmSession.GameSessionId].ToArray()), BgtFormat.JsonOptions));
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
        foreach (BgtGameSession gameSession in gameSessions) {
            TerraformingMarsTransferSession data = Read<TerraformingMarsTransferSession>(gameSession.Data);
            db.Add(TerraformingMarsGameSession.CreateHistorical(gameSession.Id, ReadPlanId(data.PlanId), data.CaptureCorporations,
                data.CaptureGenerations, data.Drafting, data.GenerationDurationTicks));
            GameSession importedGameSession = sessionsById[gameSession.Id];
            Dictionary<Guid, TerraformingMarsTransferPlayer> inputsByPlayerId = data.Players.ToDictionary(player => localPlayerIdsByImportedPlayerId[player.PlayerId]);
            if (inputsByPlayerId.Count != importedGameSession.Players.Count)
                throw new InvalidOperationException("Incomplete imported roster.");
            importedGameSession.CaptureColors(inputsByPlayerId.Where(pair => pair.Value.Color.HasValue)
                .ToDictionary(pair => pair.Key, pair => pair.Value.Color!.Value));
            foreach (GameSessionPlayer sessionPlayer in importedGameSession.Players) {
                TerraformingMarsTransferPlayer input = inputsByPlayerId[sessionPlayer.PlayerId];
                sessionPlayer.Points = input.Points;
                db.Add(TerraformingMarsGameSessionPlayer.CreateHistorical(sessionPlayer, ReadCorporationId(input.CorporationId)));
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
        foreach (BgtGameSession gameSession in sessions) {
            TerraformingMarsTransferSession data = Read<TerraformingMarsTransferSession>(gameSession.Data);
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
