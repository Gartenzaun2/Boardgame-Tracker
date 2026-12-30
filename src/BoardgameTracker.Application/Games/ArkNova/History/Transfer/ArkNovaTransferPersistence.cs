using System.Text.Json;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.History;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ArkNova.History.Transfer;

/// <summary>Transfers player scores, zoo plans and colors with the special cards referenced by the selected sessions. Imports reuse existing cards by ID.</summary>
public sealed class ArkNovaTransferPersistence : IGameTransferPersistence {
    public string GameKey => ArkNovaGame.Key;
    public int SchemaVersion => 3;
    public async Task<JsonElement> ReadSnapshotAsync(BoardgameTrackerDbContext db, CancellationToken cancellationToken) {
        var cards = await db.ArkNovaSpecialCards.OrderBy(card => card.Id)
            .Select(card => new { card.Id, card.Symbol1, card.Symbol2, card.Symbol3, card.IsArchived }).ToArrayAsync(cancellationToken);
        var names = await db.ArkNovaUserContent.Where(value => value.ResourceType == ArkNovaUserContent.SpecialCard)
            .OrderBy(value => value.ObjectId).Select(value => new { value.ObjectId, value.Name }).ToArrayAsync(cancellationToken);
        return JsonSerializer.SerializeToElement(new { Cards = cards, UserNames = names }, BgtFormat.JsonOptions);
    }

    public async Task<JsonElement> ExportReferencesAsync(BoardgameTrackerDbContext db, Guid[] gameSessionIds, CancellationToken cancellationToken) {
        Guid[] ids = await db.ArkNovaGameSessionSpecialCardAssignments.Where(assignment => gameSessionIds.Contains(assignment.GameSessionId))
            .Select(assignment => assignment.SpecialCardId).Distinct().ToArrayAsync(cancellationToken);
        var rows = await db.ArkNovaSpecialCards.Where(card => ids.Contains(card.Id))
            .Select(card => new { card.Id, card.Symbol1, card.Symbol2, card.Symbol3, card.IsArchived }).ToArrayAsync(cancellationToken);
        Dictionary<string, string> names = await db.ArkNovaUserContent
            .Where(value => value.ResourceType == ArkNovaUserContent.SpecialCard)
            .ToDictionaryAsync(value => value.ObjectId, value => value.Name, cancellationToken);
        ArkNovaTransferCard[] cards = rows.Select(card => new ArkNovaTransferCard(card.Id,
            names.GetValueOrDefault(card.Id.ToString()), card.Symbol1, card.Symbol2, card.Symbol3, card.IsArchived)).ToArray();
        return JsonSerializer.SerializeToElement(new ArkNovaTransferReferences(cards), BgtFormat.JsonOptions);
    }

    public async Task<IReadOnlyDictionary<Guid, JsonElement>> ExportGameSessionsAsync(BoardgameTrackerDbContext db, Guid[] gameSessionIds, CancellationToken cancellationToken) {
        var players = await db.ArkNovaGameSessionPlayers.Where(player => gameSessionIds.Contains(player.GameSessionId))
            .Select(player => new {
                player.GameSessionId,
                player.PlayerId,
                Color = player.SessionPlayer.Color!.Value,
                player.SelectedZooPlanNumber,
                player.Attractiveness,
                player.Conservation,
                player.Reputation
            }).ToArrayAsync(cancellationToken);
        var assignments = await db.ArkNovaGameSessionSpecialCardAssignments.Where(assignment => gameSessionIds.Contains(assignment.GameSessionId))
            .Select(assignment => new { assignment.GameSessionId, assignment.PlayerId, assignment.SpecialCardId }).ToArrayAsync(cancellationToken);
        var playersBySessionId = players.ToLookup(player => player.GameSessionId);
        var cardIdsBySessionAndPlayer = assignments.ToLookup(
            assignment => (assignment.GameSessionId, assignment.PlayerId), assignment => assignment.SpecialCardId);
        return gameSessionIds.ToDictionary(gameSessionId => gameSessionId, gameSessionId => {
            ArkNovaTransferPlayer[] results = playersBySessionId[gameSessionId]
                .Select(player => new ArkNovaTransferPlayer(player.PlayerId, player.Color, player.SelectedZooPlanNumber,
                    player.Attractiveness!.Value, player.Conservation!.Value, player.Reputation,
                    cardIdsBySessionAndPlayer[(gameSessionId, player.PlayerId)].ToArray()))
                .ToArray();
            return JsonSerializer.SerializeToElement(new ArkNovaTransferGameSession(results), BgtFormat.JsonOptions);
        });
    }

    public async Task<TransferReferenceCount[]> PreviewAsync(BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> gameSessions, CancellationToken cancellationToken) {
        HashSet<Guid> needed = gameSessions.SelectMany(gameSession => ArkNovaTransferSchema.ReadGameSession(game.SchemaVersion, gameSession.Data).Players).SelectMany(player => player.SpecialCardIds).ToHashSet();
        Guid[] local = await db.ArkNovaSpecialCards.Select(card => card.Id).ToArrayAsync(cancellationToken);
        int existing = 0;
        int added = 0;
        foreach (ArkNovaTransferCard input in ArkNovaTransferSchema.Read<ArkNovaTransferReferences>(game.Data).SpecialCards.Where(card => needed.Contains(card.Id))) {
            if (local.Contains(input.Id))
                existing++;
            else
                added++;
        }
        return [new(existing, added)];
    }

    public async Task ImportAsync(BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> gameSessions,
        IReadOnlyDictionary<Guid, GameSession> sessionsById, IReadOnlyDictionary<Guid, Guid> localPlayerIdsByImportedPlayerId, CancellationToken cancellationToken) {
        ArkNovaTransferReferences references = ArkNovaTransferSchema.Read<ArkNovaTransferReferences>(game.Data);
        HashSet<Guid> needed = gameSessions.SelectMany(gameSession => ArkNovaTransferSchema.ReadGameSession(game.SchemaVersion, gameSession.Data).Players)
            .SelectMany(player => player.SpecialCardIds).ToHashSet();
        Guid[] local = await db.ArkNovaSpecialCards.Select(card => card.Id).ToArrayAsync(cancellationToken);
        HashSet<string> localNames = (await db.ArkNovaUserContent
            .Where(value => value.ResourceType == ArkNovaUserContent.SpecialCard)
            .Select(value => value.ObjectId).ToArrayAsync(cancellationToken)).ToHashSet(StringComparer.Ordinal);
        foreach (ArkNovaTransferCard input in references.SpecialCards.Where(card => needed.Contains(card.Id))) {
            if (!local.Contains(input.Id)) {
                ArkNovaSpecialCard card = new(input.Id, input.Symbol1, input.Symbol2, input.Symbol3);
                card.IsArchived = input.IsArchived;
                db.ArkNovaSpecialCards.Add(card);
            }
            // A shipped card row does not itself provide user content. Existing user names win.
            if (input.UserName != null && !localNames.Contains(input.Id.ToString()))
                db.ArkNovaUserContent.Add(new(ArkNovaUserContent.SpecialCard, input.Id.ToString(), input.UserName));
        }
        foreach (BgtGameSession gameSession in gameSessions) {
            GameSession target = sessionsById[gameSession.Id];
            var inputsByPlayerId = ArkNovaTransferSchema.ReadGameSession(game.SchemaVersion, gameSession.Data).Players
                .ToDictionary(input => localPlayerIdsByImportedPlayerId[input.PlayerId]);
            if (inputsByPlayerId.Count != target.Players.Count)
                throw new InvalidOperationException("Incomplete imported roster.");
            target.CaptureColors(inputsByPlayerId.ToDictionary(pair => pair.Key, pair => pair.Value.Color));
            foreach (GameSessionPlayer participant in target.Players) {
                ArkNovaTransferPlayer input = inputsByPlayerId[participant.PlayerId];
                ArkNovaGameSessionPlayer player = new(participant, input.SelectedZooPlanNumber);
                player.SetScoreValues(input.Attractiveness, input.Conservation, input.Reputation);
                if (!ArkNovaPlayerColors.Rules.Allows(input.Color))
                    throw new ArgumentOutOfRangeException(nameof(input.Color));
                db.ArkNovaGameSessionPlayers.Add(player);
                foreach (Guid card in input.SpecialCardIds)
                    db.ArkNovaGameSessionSpecialCardAssignments.Add(new(gameSession.Id, participant.PlayerId, card));
            }
        }
    }
}
