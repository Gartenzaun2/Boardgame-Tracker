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

    public async Task<JsonElement> ReadSnapshotAsync(BoardgameTrackerDbContext db, CancellationToken cancellationToken)
        => JsonSerializer.SerializeToElement(await db.Set<TerraformingMarsMaterial>()
            .OrderBy(item => item.Kind).ThenBy(item => item.Id)
            .Select(item => new { item.Kind, item.Id, item.UserName, item.IsArchived }).ToArrayAsync(cancellationToken), BgtFormat.JsonOptions);

    public async Task<JsonElement> ExportReferencesAsync(BoardgameTrackerDbContext db, Guid[] gameSessionIds, CancellationToken cancellationToken) {
        TerraformingMarsMaterial[] materials = await db.Set<TerraformingMarsMaterial>().Where(item => item.UserName != null
            && (item.Kind == TerraformingMarsMaterialKind.Plan
                ? db.Set<TerraformingMarsGameSession>().Any(detail => gameSessionIds.Contains(detail.GameSessionId) && detail.PlanId == item.Id)
                : db.Set<TerraformingMarsGameSessionPlayer>().Any(player => gameSessionIds.Contains(player.GameSessionId) && player.CorporationId == item.Id)))
            .OrderBy(item => item.Id).ToArrayAsync(cancellationToken);
        return Serialize(materials);
    }

    /// <summary>Only referenced user materials with stored names reach the transfer document.</summary>
    private static JsonElement Serialize(TerraformingMarsMaterial[] materials) {
        TerraformingMarsTransferMaterial[] Entries(TerraformingMarsMaterialKind kind)
            => materials.Where(item => item.Kind == kind)
                .Select(item => new TerraformingMarsTransferMaterial(Guid.Parse(item.Id), item.UserName!, item.IsArchived)).ToArray();

        return JsonSerializer.SerializeToElement(new TerraformingMarsTransferGame(Entries(TerraformingMarsMaterialKind.Plan),
            Entries(TerraformingMarsMaterialKind.Corporation)), BgtFormat.JsonOptions);
    }

    public async Task<IReadOnlyDictionary<Guid, JsonElement>> ExportGameSessionsAsync(BoardgameTrackerDbContext db, Guid[] gameSessionIds, CancellationToken cancellationToken) {
        TerraformingMarsGameSession[] sessions = await db.Set<TerraformingMarsGameSession>().IgnoreAutoIncludes()
            .Where(detail => gameSessionIds.Contains(detail.GameSessionId)).Include(detail => detail.Generations)
            .ToArrayAsync(cancellationToken);
        // Export includes only completed sessions, where every module participant has points.
        var participants = await db.GameSessionPlayers.Where(player => gameSessionIds.Contains(player.GameSessionId))
            .Select(player => new {
                player.GameSessionId,
                Data = new TerraformingMarsTransferPlayer(player.PlayerId, player.ColorSnapshot == null ? null : player.ColorSnapshot.Color,
                    player.TerraformingMars!.CorporationId, player.TerraformingMars.Points!.Value)
            }).ToArrayAsync(cancellationToken);
        ILookup<Guid, TerraformingMarsTransferPlayer> playersBySessionId = participants.ToLookup(item => item.GameSessionId, item => item.Data);
        return sessions.ToDictionary(detail => detail.GameSessionId, detail => JsonSerializer.SerializeToElement(
            new TerraformingMarsTransferSession(detail.PlanId, detail.CaptureCorporations, detail.CaptureGenerations, detail.Drafting,
                detail.CaptureGenerations == true ? detail.Generations.OrderBy(segment => segment.Number)
                    .Select(segment => segment.Duration.Ticks).ToArray() : null,
                playersBySessionId[detail.GameSessionId].ToArray()), BgtFormat.JsonOptions));
    }

    public async Task<TransferReferenceCount[]> PreviewAsync(BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> gameSessions, CancellationToken cancellationToken) {
        TerraformingMarsMaterial[] needed = GetRequiredMaterials(game, gameSessions);
        HashSet<TerraformingMarsMaterial> local = [.. await LoadLocalMaterialsAsync(db, cancellationToken)];
        return [Count(TerraformingMarsMaterialKind.Plan, planLabel), Count(TerraformingMarsMaterialKind.Corporation, corporationLabel)];

        TransferReferenceCount Count(TerraformingMarsMaterialKind kind, string label) {
            TerraformingMarsMaterial[] entries = needed.Where(item => item.Kind == kind).ToArray();
            int existing = entries.Count(local.Contains);
            return new(existing, entries.Length - existing, label);
        }
    }

    public async Task ImportAsync(BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> gameSessions, IReadOnlyDictionary<Guid, Guid> localPlayerIdsByImportedPlayerId, CancellationToken cancellationToken) {
        db.AddRange(GetRequiredMaterials(game, gameSessions).Except(await LoadLocalMaterialsAsync(db, cancellationToken)));
        foreach (BgtGameSession session in gameSessions) {
            TerraformingMarsTransferSession data = Read<TerraformingMarsTransferSession>(session.Data);
            db.Add(new TerraformingMarsGameSession(session.Id, Canonical(data.PlanId), data.CaptureCorporations,
                data.CaptureGenerations, data.Drafting, data.GenerationDurationTicks));
            foreach (TerraformingMarsTransferPlayer player in data.Players) {
                Guid playerId = localPlayerIdsByImportedPlayerId[player.PlayerId];
                db.Add(new TerraformingMarsGameSessionPlayer(session.Id, playerId, Canonical(player.CorporationId), player.Points));
                if (player.Color is PlayerColor color)
                    db.GameSessionPlayerColors.Add(new(session.Id, playerId, color));
            }
        }
    }

    private static Task<TerraformingMarsMaterial[]> LoadLocalMaterialsAsync(BoardgameTrackerDbContext db, CancellationToken token)
        => db.Set<TerraformingMarsMaterial>().Where(item => item.UserName != null).ToArrayAsync(token);

    private static TerraformingMarsMaterial[] GetRequiredMaterials(BgtGame game, IReadOnlyList<BgtGameSession> sessions) {
        TerraformingMarsTransferGame content = Read<TerraformingMarsTransferGame>(game.Data);
        HashSet<(TerraformingMarsMaterialKind, string?)> used = [];
        foreach (BgtGameSession session in sessions) {
            TerraformingMarsTransferSession data = Read<TerraformingMarsTransferSession>(session.Data);
            used.Add((TerraformingMarsMaterialKind.Plan, Canonical(data.PlanId)));
            foreach (TerraformingMarsTransferPlayer player in data.Players)
                used.Add((TerraformingMarsMaterialKind.Corporation, Canonical(player.CorporationId)));
        }

        return [.. Filter(content.Plans, TerraformingMarsMaterialKind.Plan), .. Filter(content.Corporations, TerraformingMarsMaterialKind.Corporation)];

        IEnumerable<TerraformingMarsMaterial> Filter(TerraformingMarsTransferMaterial[] entries, TerraformingMarsMaterialKind kind)
            => entries.Where(entry => used.Contains((kind, entry.Id.ToString())))
                .Select(entry => new TerraformingMarsMaterial(kind, entry.Id, entry.UserName, entry.IsArchived));
    }
}
