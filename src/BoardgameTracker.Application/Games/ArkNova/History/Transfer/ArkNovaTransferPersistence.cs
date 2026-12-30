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
        var rows = await db.ArkNovaSpecialCards.Where(card => db.ArkNovaGameSessionSpecialCardAssignments.Any(assignment =>
                gameSessionIds.Contains(assignment.GameSessionId) && assignment.SpecialCardId == card.Id))
            .Select(card => new { card.Id, card.Symbol1, card.Symbol2, card.Symbol3, card.IsArchived }).ToArrayAsync(cancellationToken);
        string[] cardIds = [.. rows.Select(card => card.Id.ToString())];
        Dictionary<string, string> names = cardIds.Length == 0 ? [] : await db.ArkNovaUserContent
            .Where(value => value.ResourceType == ArkNovaUserContent.SpecialCard && cardIds.Contains(value.ObjectId))
            .ToDictionaryAsync(value => value.ObjectId, value => value.Name, cancellationToken);
        ArkNovaTransferCard[] cards = rows.Select(card => new ArkNovaTransferCard(card.Id,
            names.GetValueOrDefault(card.Id.ToString()), card.Symbol1, card.Symbol2, card.Symbol3, card.IsArchived)).ToArray();
        return JsonSerializer.SerializeToElement(new ArkNovaTransferReferences(cards), BgtFormat.JsonOptions);
    }

    public async Task<IReadOnlyDictionary<Guid, JsonElement>> ExportGameSessionsAsync(BoardgameTrackerDbContext db, Guid[] gameSessionIds, CancellationToken cancellationToken) {
        var players = await db.ArkNovaGameSessionPlayers.Where(anSessionPlayer => gameSessionIds.Contains(anSessionPlayer.GameSessionId))
            .Select(anSessionPlayer => new {
                anSessionPlayer.GameSessionId,
                anSessionPlayer.PlayerId,
                Color = anSessionPlayer.SessionPlayer.Color!.Value,
                anSessionPlayer.SelectedZooPlanNumber,
                anSessionPlayer.Attractiveness,
                anSessionPlayer.Conservation,
                anSessionPlayer.Reputation
            }).ToArrayAsync(cancellationToken);
        var assignments = await db.ArkNovaGameSessionSpecialCardAssignments.Where(assignment => gameSessionIds.Contains(assignment.GameSessionId))
            .Select(assignment => new { assignment.GameSessionId, assignment.PlayerId, assignment.SpecialCardId }).ToArrayAsync(cancellationToken);
        var playersBySessionId = players.ToLookup(player => player.GameSessionId);
        var cardIdsBySessionAndPlayer = assignments.ToLookup(
            assignment => (assignment.GameSessionId, assignment.PlayerId), assignment => assignment.SpecialCardId);
        return gameSessionIds.ToDictionary(gameSessionId => gameSessionId, gameSessionId => {
            // Module data is keyed by player ID. Keep the payload stable across imports even without a recorded seating order.
            ArkNovaTransferPlayer[] results = playersBySessionId[gameSessionId]
                .OrderBy(player => player.PlayerId)
                .Select(player => new ArkNovaTransferPlayer(player.PlayerId, player.Color, player.SelectedZooPlanNumber,
                    player.Attractiveness!.Value, player.Conservation!.Value, player.Reputation,
                    cardIdsBySessionAndPlayer[(gameSessionId, player.PlayerId)].Order().ToArray()))
                .ToArray();
            return JsonSerializer.SerializeToElement(new ArkNovaTransferGameSession(results), BgtFormat.JsonOptions);
        });
    }

    public async Task<TransferReferenceCount[]> PreviewAsync(BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> gameSessions, CancellationToken cancellationToken) {
        var sessions = ReadSessions(game, gameSessions);
        var (cards, local) = await ReadReferencedCardsAsync(db, game, sessions.Values, cancellationToken);
        int existing = cards.Count(card => local.Contains(card.Id));
        return [new(existing, cards.Length - existing)];
    }

    private static Dictionary<Guid, ArkNovaTransferGameSession> ReadSessions(BgtGame game, IReadOnlyList<BgtGameSession> sessions)
        => sessions.ToDictionary(session => session.Id, session => ArkNovaTransferSchema.ReadGameSession(game.SchemaVersion, session.Data));

    private static async Task<(ArkNovaTransferCard[] Cards, HashSet<Guid> LocalIds)> ReadReferencedCardsAsync(
        BoardgameTrackerDbContext db, BgtGame game, IEnumerable<ArkNovaTransferGameSession> sessions, CancellationToken cancellationToken) {
        HashSet<Guid> needed = sessions.SelectMany(session => session.Players).SelectMany(player => player.SpecialCardIds).ToHashSet();
        ArkNovaTransferReferences references = ArkNovaTransferSchema.Read<ArkNovaTransferReferences>(game.Data);
        ArkNovaTransferCard[] cards = [.. references.SpecialCards.Where(card => needed.Contains(card.Id))];
        HashSet<Guid> localIds = needed.Count == 0 ? [] : await db.ArkNovaSpecialCards
            .Where(card => needed.Contains(card.Id)).Select(card => card.Id).ToHashSetAsync(cancellationToken);
        return (cards, localIds);
    }

    public async Task ImportAsync(BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> gameSessions,
        IReadOnlyDictionary<Guid, GameSession> sessionsById, IReadOnlyDictionary<Guid, Guid> localPlayerIdsByImportedPlayerId, CancellationToken cancellationToken) {
        var sessions = ReadSessions(game, gameSessions);
        var (cards, local) = await ReadReferencedCardsAsync(db, game, sessions.Values, cancellationToken);
        string[] namedIds = [.. cards.Where(card => card.UserName != null).Select(card => card.Id.ToString())];
        HashSet<string> localNames = namedIds.Length == 0 ? [] : await db.ArkNovaUserContent
            .Where(value => value.ResourceType == ArkNovaUserContent.SpecialCard && namedIds.Contains(value.ObjectId))
            .Select(value => value.ObjectId).ToHashSetAsync(cancellationToken);
        foreach (ArkNovaTransferCard input in cards) {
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
            var inputsByPlayerId = sessions[gameSession.Id].Players
                .ToDictionary(input => localPlayerIdsByImportedPlayerId[input.PlayerId]);
            if (inputsByPlayerId.Count != target.Players.Count)
                throw new InvalidOperationException("Incomplete imported roster.");
            target.CaptureColors(inputsByPlayerId.ToDictionary(pair => pair.Key, pair => pair.Value.Color));
            foreach (GameSessionPlayer sessionPlayer in target.Players) {
                ArkNovaTransferPlayer input = inputsByPlayerId[sessionPlayer.PlayerId];
                ArkNovaGameSessionPlayer anSessionPlayer = new(sessionPlayer, input.SelectedZooPlanNumber);
                anSessionPlayer.SetScoreValues(input.Attractiveness, input.Conservation, input.Reputation);
                if (!ArkNovaPlayerColors.Rules.Allows(input.Color))
                    throw new ArgumentOutOfRangeException(nameof(input.Color));
                db.ArkNovaGameSessionPlayers.Add(anSessionPlayer);
                foreach (Guid card in input.SpecialCardIds)
                    db.ArkNovaGameSessionSpecialCardAssignments.Add(new(gameSession.Id, sessionPlayer.PlayerId, card));
            }
        }
    }
}
