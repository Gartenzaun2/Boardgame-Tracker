using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Names;
using System.Text.Json;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames.History.Transfer;

/// <summary>
/// Transfers user-defined games that share a module but have separate local identities.
/// A matching name prompts a decision. Reusing a local game keeps its configuration,
/// while creating a separate game assigns a fresh key and imports the source options.
/// </summary>
public sealed class ManualTransferPersistence : IGameTransferPersistence {
    public string GameKey => ManualTransferSchema.ModuleKey;
    public bool CanHandle(string key)
        => ManualGame.MatchesKey(key);

    public int SchemaVersion => 1;
    private sealed record LocalManualGame(Guid Id, string Key, ManualTransferGame Data);
    private static IQueryable<LocalManualGame> ProjectGames(IQueryable<ManualGame> games)
        => from manual in games
            let game = manual.Game
            orderby game.Id
            select new LocalManualGame(game.Id, game.Key, new(game.Name, game.BadgeText, game.MinPlayers, game.MaxPlayers,
                ManualTransferSchema.Wire(manual.ResultMode), ManualTransferSchema.Wire(manual.PointsMode), manual.AllowNegativePoints, manual.AllowTies,
                ManualTransferSchema.Wire(manual.PointsResultMode), manual.CapturePlayerOrder, manual.CapturePlayerColors));

    public async Task<JsonElement> ReadSnapshotAsync(BoardgameTrackerDbContext db, CancellationToken cancellationToken)
        => JsonSerializer.SerializeToElement(await ProjectGames(db.ManualGames).ToArrayAsync(cancellationToken), BgtFormat.JsonOptions);

    /// <summary>Plans which user-defined games to create and which local identities to reuse.</summary>
    /// <remarks>
    /// Reserve all explicit targets before listing candidates so two imported games cannot claim
    /// the same local game. A decision without a local ID requests a separate game. Without a decision,
    /// a name match remains unresolved even if there is only one candidate.
    /// </remarks>
    public (PlannedGame[] Games, GameConflict[] Conflicts) PlanGames(BgtGame[] games, TransferSnapshot snapshot, GameResolution[] resolutions) {
        LocalManualGame[] local = snapshot.ModuleState?.TryGetValue(GameKey, out JsonElement state) == true
            ? ManualTransferSchema.Read<LocalManualGame[]>(state) : [];
        List<PlannedGame> planned = [];
        List<GameConflict> conflicts = [];
        Guid[] targets = resolutions.Where(decision => decision.LocalId.HasValue).Select(decision => decision.LocalId!.Value).ToArray();
        if (targets.Distinct().Count() != targets.Length)
            throw new InvalidDataException("GameMappingConflict");
        HashSet<Guid> used = targets.ToHashSet();
        HashSet<string> names = new(local.Select(game => game.Data.Name.Trim()), StringComparer.OrdinalIgnoreCase);
        foreach (BgtGame game in games.OrderBy(game => game.Id)) {
            ManualTransferGame source = ManualTransferSchema.Read<ManualTransferGame>(game.Data);
            LocalManualGame[] candidates = local.Where(candidate => string.Equals(candidate.Data.Name.Trim(), source.Name.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            GameResolution? decision = resolutions.SingleOrDefault(candidate => candidate.SourceId == game.Id);
            if (decision?.LocalId is Guid localId) {
                LocalManualGame match = candidates.SingleOrDefault(candidate => candidate.Id == localId)
                    ?? throw new InvalidDataException("InvalidGameResolution");
                planned.Add(new(game.Id, localId, match.Data.Name, source.Name));
            } else if (decision == null && candidates.Length > 0)
                conflicts.Add(new(game.Id, source.Name, candidates.Where(candidate => !used.Contains(candidate.Id)).Select(candidate => new GameCandidate(candidate.Id, candidate.Data.Name)).ToArray()));
            else {
                string name = source.Name.Trim();
                int suffix = 1;
                while (names.Contains(name)) {
                    string tail = "-Importiert" + suffix++;
                    name = source.Name.Trim()[..Math.Min(source.Name.Trim().Length, EntityName.MaximumLength - tail.Length)] + tail;
                }
                names.Add(name);
                planned.Add(new(game.Id, null, name, source.Name));
            }
        }
        return (planned.ToArray(), conflicts.ToArray());
    }

    public async Task<Game> ResolveGameAsync(BoardgameTrackerDbContext db, BgtGame game, PlannedGame? planned, CancellationToken cancellationToken) {
        if (planned == null)
            throw new InvalidDataException("UnresolvedGame");
        if (planned.LocalId is Guid id)
            return await db.Games.SingleAsync(candidate => candidate.Id == id, cancellationToken);
        ManualTransferGame data = ManualTransferSchema.Read<ManualTransferGame>(game.Data);
        Game created = new(ManualGame.CreateKey(), planned.Name, data.BadgeText, data.MinPlayers, data.MaxPlayers);
        db.AddRange(created, new ManualGame(created, data.Options));
        return created;
    }

    public async Task<JsonElement> ExportReferencesAsync(BoardgameTrackerDbContext db, Guid[] gameSessionIds, CancellationToken cancellationToken) {
        IQueryable<ManualGame> selected = db.ManualGames.Where(manual => db.GameSessions.Any(gameSession =>
            gameSessionIds.Contains(gameSession.Id) && gameSession.GameId == manual.GameId));
        LocalManualGame game = await ProjectGames(selected).SingleAsync(cancellationToken);
        return JsonSerializer.SerializeToElement(game.Data, BgtFormat.JsonOptions);
    }

    public async Task<IReadOnlyDictionary<Guid, JsonElement>> ExportGameSessionsAsync(BoardgameTrackerDbContext db, Guid[] gameSessionIds, CancellationToken cancellationToken) {
        ManualGameSession[] manualSessions = await db.ManualGameSessions.Where(manualSession => gameSessionIds.Contains(manualSession.GameSessionId)).ToArrayAsync(cancellationToken);
        var sessionPlayers = await (from sessionPlayer in db.GameSessionPlayers
            where gameSessionIds.Contains(sessionPlayer.GameSessionId)
            select new { sessionPlayer.GameSessionId, sessionPlayer.PlayerId, sessionPlayer.Placement, sessionPlayer.Points, sessionPlayer.Color }).ToArrayAsync(cancellationToken);
        var sessionPlayersByGameSessionId = sessionPlayers.ToLookup(sessionPlayer => sessionPlayer.GameSessionId);
        return manualSessions.ToDictionary(manualSession => manualSession.GameSessionId, manualSession => {
            var rows = sessionPlayersByGameSessionId[manualSession.GameSessionId];
            ManualHistoricalResult form = ManualHistoricalResult.FromValues(rows.Select(sessionPlayer => new ManualScoreInput(sessionPlayer.PlayerId, sessionPlayer.Points, sessionPlayer.Placement)).ToArray(), manualSession.ScoringRulesSnapshot, manualSession.CooperativeWon, manualSession.SharedPoints);
            return JsonSerializer.SerializeToElement(new ManualTransferSession(ManualTransferSchema.Wire(form.ResultMode), ManualTransferSchema.Wire(form.PointsMode), manualSession.CooperativeWon, manualSession.SharedPoints, rows.Select(sessionPlayer => new ManualTransferPlayer(sessionPlayer.PlayerId, sessionPlayer.Points, sessionPlayer.Color)).ToArray()), BgtFormat.JsonOptions);
        });
    }

    public Task<TransferReferenceCount[]> PreviewAsync(BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> gameSessions, CancellationToken cancellationToken)
        => Task.FromResult<TransferReferenceCount[]>([]);

    public Task ImportAsync(BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> gameSessions,
        IReadOnlyDictionary<Guid, GameSession> sessionsById, IReadOnlyDictionary<Guid, Guid> localPlayerIdsByImportedPlayerId, CancellationToken cancellationToken) {
        foreach (BgtGameSession gameSession in gameSessions) {
            ManualTransferSession data = ManualTransferSchema.Read<ManualTransferSession>(gameSession.Data);
            ManualGameSession manualSession = ManualGameSession.CreateFromImportedResult(gameSession.Id, ManualTransferSchema.ImportedSnapshot(data, gameSession.Players));
            manualSession.SetResult(data.CooperativeWon, data.SharedPoints);
            db.ManualGameSessions.Add(manualSession);
            GameSession importedGameSession = sessionsById[gameSession.Id];
            Dictionary<Guid, ManualTransferPlayer> inputsByPlayerId = data.Players.ToDictionary(player => localPlayerIdsByImportedPlayerId[player.PlayerId]);
            if (inputsByPlayerId.Count != importedGameSession.Players.Count)
                throw new InvalidOperationException("Incomplete imported roster.");
            importedGameSession.CaptureColors(inputsByPlayerId.Where(pair => pair.Value.Color.HasValue)
                .ToDictionary(pair => pair.Key, pair => pair.Value.Color!.Value));
            foreach (GameSessionPlayer sessionPlayer in importedGameSession.Players) {
                ManualTransferPlayer input = inputsByPlayerId[sessionPlayer.PlayerId];
                sessionPlayer.Points = input.Points;
            }
        }
        return Task.CompletedTask;
    }
}
