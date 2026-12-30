using BoardgameTracker.Application.Groups;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Application.Persistence;
using System.Text.Json;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.History.Transfer;

/// <summary>Collects one consistent export snapshot and coordinates module writes within the shared import transaction.</summary>
public sealed class HistoryTransferPersistence {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly IEnumerable<IGameTransferPersistence> _transferModules;

    public HistoryTransferPersistence(IDbContextFactory<BoardgameTrackerDbContext> factory, IEnumerable<IGameTransferPersistence> modules) {
        _contextFactory = factory;
        _transferModules = modules;
    }

    public ImportPlan Analyze(BgtFile file, TransferSnapshot snapshot, IReadOnlyList<GroupResolution>? resolutions = null,
        IReadOnlyList<GameResolution>? gameResolutions = null) {
        ImportPlan plan = ImportPlanner.Analyze(file, snapshot, resolutions);
        GameResolution[] decisions = gameResolutions?.ToArray() ?? [];
        BgtGame[] neededGames = file.Games.Where(game => plan.GameSessions.Any(session => session.GameId == game.Id)).ToArray();
        if (decisions.Select(decision => decision.SourceId).Distinct().Count() != decisions.Length
            || decisions.Any(decision => !neededGames.Any(game => game.Id == decision.SourceId)))
            throw new InvalidDataException("InvalidGameResolution");
        List<PlannedGame> games = [];
        List<GameConflict> conflicts = [];
        foreach (IGameTransferPersistence module in _transferModules) {
            BgtGame[] inputs = neededGames.Where(game => module.CanHandle(game.Key)).ToArray();
            GameResolution[] moduleDecisions = decisions.Where(decision => inputs.Any(game => game.Id == decision.SourceId)).ToArray();
            (PlannedGame[] plannedGames, GameConflict[] gameConflicts) = module.PlanGames(inputs, snapshot, moduleDecisions);
            games.AddRange(plannedGames);
            conflicts.AddRange(gameConflicts);
        }
        return plan with { Games = games.ToArray(), GameConflicts = conflicts.ToArray(), GameResolutions = decisions };
    }

    public async Task<TransferSnapshot> ReadSnapshotAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await ReadSnapshotAsync(db, cancellationToken);
    }

    private async Task<TransferSnapshot> ReadSnapshotAsync(BoardgameTrackerDbContext db, CancellationToken cancellationToken) {
        LocalPlayer[] players = await db.Players.OrderBy(player => player.Id)
            .Select(player => new LocalPlayer(player.Id, player.Name)).ToArrayAsync(cancellationToken);
        var groups = await db.Groups.OrderBy(group => group.Id)
            .Select(group => new { group.Id, group.Name }).ToArrayAsync(cancellationToken);
        var groupPlayers = await db.GroupPlayers.OrderBy(groupPlayer => groupPlayer.PlayerId)
            .Select(groupPlayer => new { groupPlayer.GroupId, groupPlayer.PlayerId }).ToArrayAsync(cancellationToken);
        Guid[] gameSessionIds = await db.GameSessions.OrderBy(gameSession => gameSession.Id).Select(gameSession => gameSession.Id).ToArrayAsync(cancellationToken);
        Dictionary<string, JsonElement> moduleStateByGameKey = [];
        foreach (IGameTransferPersistence module in _transferModules.OrderBy(module => module.GameKey, StringComparer.Ordinal))
            moduleStateByGameKey[module.GameKey] = await module.ReadSnapshotAsync(db, cancellationToken);
        ILookup<Guid, Guid> playerIdsByGroupId = groupPlayers.ToLookup(row => row.GroupId, row => row.PlayerId);
        LocalGroup[] localGroups = groups.Select(group => new LocalGroup(group.Id, group.Name, playerIdsByGroupId[group.Id].ToArray())).ToArray();
        return new(players, localGroups, gameSessionIds, moduleStateByGameKey);
    }

    public async Task<BgtFile> ExportAsync(IReadOnlyCollection<Guid> gameSessionIds, string appVersion, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        Guid[] selectedGameSessionIds = gameSessionIds.Distinct().ToArray();
        var gameSessions = await db.GameSessions.Where(gameSession => selectedGameSessionIds.Contains(gameSession.Id) && gameSession.Status == GameSessionStatus.Completed)
            .Select(gameSession => new { gameSession.Id, gameSession.GameId, gameSession.GroupId, gameSession.StartedAt,
                gameSession.EndedAt, gameSession.ModifiedAt, gameSession.PausedDuration, gameSession.AdministrationDuration }).ToArrayAsync(cancellationToken);
        if (gameSessions.Length != selectedGameSessionIds.Length)
            throw new InvalidOperationException("HistoryChanged");
        Guid[] groupIds = gameSessions.Select(gameSession => gameSession.GroupId).Distinct().ToArray();
        Guid[] gameIds = gameSessions.Select(gameSession => gameSession.GameId).Distinct().ToArray();
        var groups = await db.Groups.Where(group => groupIds.Contains(group.Id))
            .Select(group => new { group.Id, group.Name, group.IsArchived }).ToArrayAsync(cancellationToken);
        var groupPlayers = await db.GroupPlayers.Where(groupPlayer => groupIds.Contains(groupPlayer.GroupId))
            .Select(groupPlayer => new { groupPlayer.GroupId, groupPlayer.PlayerId, groupPlayer.DefaultOrder }).ToArrayAsync(cancellationToken);
        Guid[] playerIds = groupPlayers.Select(player => player.PlayerId).Distinct().ToArray();
        BgtPlayer[] players = await db.Players.Where(player => playerIds.Contains(player.Id))
            .Select(player => new BgtPlayer(player.Id, player.Name, player.IsGuest, player.IsArchived, player.CreatedAt)).ToArrayAsync(cancellationToken);
        var gameData = await db.Games.Where(game => gameIds.Contains(game.Id)).Select(game => new { game.Id, game.Key }).ToArrayAsync(cancellationToken);
        var gameSessionPlayers = await db.GameSessionPlayers.Where(sessionPlayer => selectedGameSessionIds.Contains(sessionPlayer.GameSessionId))
            .Select(sessionPlayer => new { sessionPlayer.GameSessionId, sessionPlayer.PlayerId, sessionPlayer.Order, sessionPlayer.Placement }).ToArrayAsync(cancellationToken);
        var sessionsByGameId = gameSessions.ToLookup(gameSession => gameSession.GameId);
        var playersBySessionId = gameSessionPlayers.ToLookup(player => player.GameSessionId);
        var playersByGroupId = groupPlayers.ToLookup(player => player.GroupId);
        List<BgtGame> games = [];
        List<BgtGameSession> output = [];
        foreach (var game in gameData) {
            IGameTransferPersistence module = _transferModules.Single(module => module.CanHandle(game.Key));
            Guid[] sessionIdsForGame = sessionsByGameId[game.Id].Select(gameSession => gameSession.Id).ToArray();
            JsonElement references = await module.ExportReferencesAsync(db, sessionIdsForGame, cancellationToken);
            games.Add(new(game.Id, game.Key, module.SchemaVersion, references));
            IReadOnlyDictionary<Guid, JsonElement> detailsBySessionId = await module.ExportGameSessionsAsync(db, sessionIdsForGame, cancellationToken);
            foreach (var gameSession in sessionsByGameId[game.Id])
                output.Add(new(gameSession.Id, gameSession.GameId, gameSession.GroupId, gameSession.StartedAt, gameSession.EndedAt!.Value, gameSession.ModifiedAt,
                    playersBySessionId[gameSession.Id].Select(player => new BgtGameSessionPlayer(player.PlayerId, player.Order, player.Placement)).ToArray(),
                    detailsBySessionId[gameSession.Id], gameSession.PausedDuration.Ticks, gameSession.AdministrationDuration?.Ticks));
        }
        await transaction.CommitAsync(cancellationToken);
        return new(BgtFormat.CurrentVersion, appVersion, DateTimeOffset.UtcNow, games.ToArray(), players,
            groups.Select(group => new BgtGroup(group.Id, group.Name, false, group.IsArchived,
                playersByGroupId[group.Id].Select(player => new BgtGroupPlayer(player.PlayerId, player.DefaultOrder)).ToArray())).ToArray(), output.ToArray());
    }

    public async Task<TransferPreview> PreviewAsync(ImportPlan plan, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        int games = 0;
        List<TransferReferenceCount> references = [];
        var sessionsByGameId = plan.GameSessions.ToLookup(session => session.GameId);
        BgtGame[] selected = [.. plan.Source.Games.Where(game => sessionsByGameId.Contains(game.Id))];
        var plannedById = plan.Games.ToDictionary(game => game.SourceId);
        string[] requiredKeys = [.. selected.Where(game => !plannedById.ContainsKey(game.Id))
            .Select(game => game.Key)];
        HashSet<string> availableKeys = requiredKeys.Length == 0 ? [] : await db.Games
            .Where(game => requiredKeys.Contains(game.Key)).Select(game => game.Key).ToHashSetAsync(cancellationToken);
        foreach (BgtGame game in selected) {
            if (!plannedById.TryGetValue(game.Id, out var planned) && !availableKeys.Contains(game.Key))
                throw new InvalidDataException("UpdateRequired");
            TransferReferenceCount[] counts = await _transferModules.Single(module => module.CanHandle(game.Key)).PreviewAsync(db, game,
                sessionsByGameId[game.Id].ToArray(), cancellationToken);
            if (planned?.IsNew != true)
                games++;
            references.AddRange(counts);
        }
        return new(games, references);
    }

    /// <summary>Rechecks the previewed import against local state and commits all participating modules together.</summary>
    /// <remarks>
    /// The preview holds no database lock while the user resolves conflicts. Inside the transaction,
    /// compare the serialized snapshots and replay the decisions before creating entities.
    /// Stable ordering matters because a different array order also fails the comparison.
    /// If a module fails before commit, disposing the transaction rolls back earlier database writes.
    /// </remarks>
    public async Task CommitAsync(ImportPlan plan, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        TransferSnapshot current = await ReadSnapshotAsync(db, cancellationToken);
        if (JsonSerializer.Serialize(current) != JsonSerializer.Serialize(plan.Snapshot))
            throw new InvalidOperationException("ImportStateChanged");
        plan = Analyze(plan.Source, current, plan.Resolutions, plan.GameResolutions);
        if (!plan.CanCommit)
            throw new InvalidOperationException("UnresolvedImport");
        Dictionary<Guid, Guid> localPlayerIdsByImportedPlayerId = plan.Players.ToDictionary(player => player.Imported.Id, player => player.LocalId);
        Dictionary<Guid, Guid> localGroupIdsByImportedGroupId = plan.Groups.ToDictionary(group => group.Imported.Id, group => group.LocalId);
        foreach (PlannedPlayer planned in plan.Players.Where(player => player.IsNew)) {
            BgtPlayer input = planned.Imported;
            Player player = new(input.Name, input.IsGuest, input.Id, input.CreatedAt);
            player.IsArchived = input.IsArchived;
            db.Players.Add(player);
        }
        Dictionary<Guid, Group> newGroupsByLocalId = [];
        foreach (PlannedGroup planned in plan.Groups.Where(group => group.IsNew)) {
            Guid[] orderedLocalPlayerIds = planned.Imported.GroupPlayers
                .OrderBy(player => player.DefaultOrder)
                .Select(player => localPlayerIdsByImportedPlayerId[player.PlayerId])
                .ToArray();
            Group group = Group.CreateFromImportedMembership(planned.Name, orderedLocalPlayerIds, planned.LocalId);
            group.IsArchived = planned.Imported.IsArchived;
            db.Groups.Add(group);
            newGroupsByLocalId.Add(group.Id, group);
        }
        HashSet<Guid> newImportedGroupIds = plan.Groups.Where(group => group.IsNew).Select(group => group.Imported.Id).ToHashSet();
        Guid[] neededGameIds = plan.GameSessions.Select(gameSession => gameSession.GameId).Distinct().ToArray();
        foreach (BgtGame game in plan.Source.Games.Where(game => neededGameIds.Contains(game.Id))) {
            IGameTransferPersistence module = _transferModules.Single(module => module.CanHandle(game.Key));
            Game localGame = await module.ResolveGameAsync(db, game, plan.Games.SingleOrDefault(candidate => candidate.SourceId == game.Id), cancellationToken);
            BgtGameSession[] sessionsForGame = plan.GameSessions.Where(session => session.GameId == game.Id).ToArray();
            // Only newly created groups acquire assignments, from sessions surviving pruning.
            IEnumerable<Guid> assignedLocalGroupIds = sessionsForGame
                .Where(session => newImportedGroupIds.Contains(session.GroupId))
                .Select(session => localGroupIdsByImportedGroupId[session.GroupId])
                .Distinct();
            foreach (Guid groupId in assignedLocalGroupIds) {
                Group group = newGroupsByLocalId[groupId];
                if (localGame.SupportsPlayerCount(group.Players.Count))
                    db.GroupGames.Add(GroupGame.Create(group, localGame));
            }

            Dictionary<Guid, GameSession> sessionsById = [];
            foreach (BgtGameSession input in sessionsForGame) {
                GameSession gameSession = GameSession.CreateFromCompletedHistory(localGame.Id, localGroupIdsByImportedGroupId[input.GroupId], input.StartedAt,
                    input.Players.OrderBy(player => player.Order).Select(player => localPlayerIdsByImportedPlayerId[player.PlayerId]).ToArray(), input.Id,
                    recordStartingOrder: input.Players.All(player => player.Order.HasValue), input.EndedAt, input.ModifiedAt,
                    TimeSpan.FromTicks(input.PausedDurationTicks),
                    input.AdministrationDurationTicks is long ticks ? TimeSpan.FromTicks(ticks) : null);
                foreach (BgtGameSessionPlayer player in input.Players)
                    gameSession.Players.Single(candidate => candidate.PlayerId == localPlayerIdsByImportedPlayerId[player.PlayerId]).Placement = player.Placement;
                sessionsById.Add(input.Id, gameSession);
                db.GameSessions.Add(gameSession);
            }
            await module.ImportAsync(db, game, sessionsForGame, sessionsById, localPlayerIdsByImportedPlayerId, cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
