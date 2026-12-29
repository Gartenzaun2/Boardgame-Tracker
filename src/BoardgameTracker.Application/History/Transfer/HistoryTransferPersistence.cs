using BoardgameTracker.Application.Groups;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Application.Persistence;
using System.Text.Json;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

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
        BgtGame[] needed = file.Games.Where(game => plan.GameSessions.Any(session => session.GameId == game.Id)).ToArray();
        if (decisions.Select(decision => decision.SourceId).Distinct().Count() != decisions.Length
            || decisions.Any(decision => !needed.Any(game => game.Id == decision.SourceId)))
            throw new InvalidDataException("InvalidGameResolution");
        List<PlannedGame> games = [];
        List<GameConflict> conflicts = [];
        foreach (IGameTransferPersistence module in _transferModules) {
            BgtGame[] inputs = needed.Where(game => module.CanHandle(game.Key)).ToArray();
            var result = module.PlanGames(inputs, snapshot, decisions.Where(decision => inputs.Any(game => game.Id == decision.SourceId)).ToArray());
            games.AddRange(result.Games);
            conflicts.AddRange(result.Conflicts);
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
        var groupPlayers = await db.GroupPlayers.OrderBy(player => player.PlayerId)
            .Select(player => new { player.GroupId, player.PlayerId }).ToArrayAsync(cancellationToken);
        Guid[] ids = await db.GameSessions.OrderBy(gameSession => gameSession.Id).Select(gameSession => gameSession.Id).ToArrayAsync(cancellationToken);
        Dictionary<string, JsonElement> moduleState = [];
        foreach (IGameTransferPersistence module in _transferModules.OrderBy(module => module.GameKey, StringComparer.Ordinal))
            moduleState[module.GameKey] = await module.ReadSnapshotAsync(db, cancellationToken);
        ILookup<Guid, Guid> playerIdsByGroupId = groupPlayers.ToLookup(row => row.GroupId, row => row.PlayerId);
        return new(players, groups.Select(group => new LocalGroup(group.Id, group.Name,
            playerIdsByGroupId[group.Id].ToArray())).ToArray(), ids, moduleState);
    }

    public async Task<BgtFile> ExportAsync(IReadOnlyCollection<Guid> gameSessionIds, string appVersion, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        Guid[] ids = gameSessionIds.Distinct().ToArray();
        var gameSessions = await db.GameSessions.Where(gameSession => ids.Contains(gameSession.Id) && gameSession.Status == GameSessionStatus.Completed)
            .Select(gameSession => new { gameSession.Id, gameSession.GameId, gameSession.GroupId, gameSession.StartedAt,
                gameSession.EndedAt, gameSession.ModifiedAt, gameSession.PausedDuration, gameSession.AdministrationDuration }).ToArrayAsync(cancellationToken);
        if (gameSessions.Length != ids.Length)
            throw new InvalidOperationException("HistoryChanged");
        Guid[] groupIds = gameSessions.Select(gameSession => gameSession.GroupId).Distinct().ToArray();
        Guid[] gameIds = gameSessions.Select(gameSession => gameSession.GameId).Distinct().ToArray();
        var groups = await db.Groups.Where(group => groupIds.Contains(group.Id))
            .Select(group => new { group.Id, group.Name, group.IsArchived }).ToArrayAsync(cancellationToken);
        var groupPlayers = await db.GroupPlayers.Where(player => groupIds.Contains(player.GroupId))
            .Select(player => new { player.GroupId, player.PlayerId, player.DefaultOrder }).ToArrayAsync(cancellationToken);
        Guid[] playerIds = groupPlayers.Select(player => player.PlayerId).Distinct().ToArray();
        BgtPlayer[] players = await db.Players.Where(player => playerIds.Contains(player.Id))
            .Select(player => new BgtPlayer(player.Id, player.Name, player.IsGuest, player.IsArchived, player.CreatedAt)).ToArrayAsync(cancellationToken);
        var gameData = await db.Games.Where(game => gameIds.Contains(game.Id)).Select(game => new { game.Id, game.Key }).ToArrayAsync(cancellationToken);
        var gameSessionPlayers = await db.GameSessionPlayers.Where(player => ids.Contains(player.GameSessionId))
            .Select(player => new { player.GameSessionId, player.PlayerId, player.Order, player.Placement }).ToArrayAsync(cancellationToken);
        var sessionsByGameId = gameSessions.ToLookup(gameSession => gameSession.GameId);
        var playersBySessionId = gameSessionPlayers.ToLookup(player => player.GameSessionId);
        var playersByGroupId = groupPlayers.ToLookup(player => player.GroupId);
        List<BgtGame> games = [];
        List<BgtGameSession> output = [];
        foreach (var game in gameData) {
            IGameTransferPersistence module = _transferModules.Single(module => module.CanHandle(game.Key));
            Guid[] selected = sessionsByGameId[game.Id].Select(gameSession => gameSession.Id).ToArray();
            games.Add(new(game.Id, game.Key, module.SchemaVersion, await module.ExportReferencesAsync(db, selected, cancellationToken)));
            IReadOnlyDictionary<Guid, System.Text.Json.JsonElement> details = await module.ExportGameSessionsAsync(db, selected, cancellationToken);
            foreach (var gameSession in sessionsByGameId[game.Id])
                output.Add(new(gameSession.Id, gameSession.GameId, gameSession.GroupId, gameSession.StartedAt, gameSession.EndedAt!.Value, gameSession.ModifiedAt,
                    playersBySessionId[gameSession.Id].Select(player => new BgtGameSessionPlayer(player.PlayerId, player.Order, player.Placement)).ToArray(),
                    details[gameSession.Id], gameSession.PausedDuration.Ticks, gameSession.AdministrationDuration?.Ticks));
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
        foreach (BgtGame game in plan.Source.Games.Where(game => plan.GameSessions.Any(gameSession => gameSession.GameId == game.Id))) {
            if (!plan.Games.Any(candidate => candidate.SourceId == game.Id)
                && !await db.Games.AnyAsync(candidate => candidate.Key == game.Key, cancellationToken))
                throw new InvalidDataException("UpdateRequired");
            TransferReferenceCount[] counts = await _transferModules.Single(module => module.CanHandle(game.Key)).PreviewAsync(db, game,
                plan.GameSessions.Where(gameSession => gameSession.GameId == game.Id).ToArray(), cancellationToken);
            if (!plan.Games.Any(planned => planned.SourceId == game.Id && planned.IsNew))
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
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        TransferSnapshot current = await ReadSnapshotAsync(db, cancellationToken);
        if (JsonSerializer.Serialize(current) != JsonSerializer.Serialize(plan.Snapshot))
            throw new InvalidOperationException("ImportStateChanged");
        plan = Analyze(plan.Source, current, plan.Resolutions, plan.GameResolutions);
        if (!plan.CanCommit)
            throw new InvalidOperationException("UnresolvedImport");
        Dictionary<Guid, Guid> playerMap = plan.Players.ToDictionary(player => player.Imported.Id, player => player.LocalId);
        Dictionary<Guid, Guid> groupMap = plan.Groups.ToDictionary(group => group.Imported.Id, group => group.LocalId);
        foreach (PlannedPlayer planned in plan.Players.Where(player => player.IsNew)) {
            BgtPlayer input = planned.Imported;
            Player player = new(input.Name, input.IsGuest, input.Id, input.CreatedAt);
            player.IsArchived = input.IsArchived;
            db.Players.Add(player);
        }
        Dictionary<Guid, Group> newGroups = [];
        foreach (PlannedGroup planned in plan.Groups.Where(group => group.IsNew)) {
            Group group = Group.CreateFromImportedMembership(planned.Name,
                planned.Imported.GroupPlayers.OrderBy(player => player.DefaultOrder).Select(player => playerMap[player.PlayerId]).ToArray(), planned.LocalId);
            group.IsArchived = planned.Imported.IsArchived;
            db.Groups.Add(group);
            newGroups.Add(group.Id, group);
        }
        HashSet<Guid> newGroupIds = plan.Groups.Where(group => group.IsNew).Select(group => group.Imported.Id).ToHashSet();
        Guid[] neededGames = plan.GameSessions.Select(gameSession => gameSession.GameId).Distinct().ToArray();
        foreach (BgtGame game in plan.Source.Games.Where(game => neededGames.Contains(game.Id))) {
            IGameTransferPersistence module = _transferModules.Single(module => module.CanHandle(game.Key));
            Game localGame = await module.ResolveGameAsync(db, game, plan.Games.SingleOrDefault(candidate => candidate.SourceId == game.Id), cancellationToken);
            Guid localId = localGame.Id;
            // Only newly created groups acquire assignments, from sessions surviving pruning.
            foreach (Guid groupId in plan.GameSessions.Where(session => session.GameId == game.Id && newGroupIds.Contains(session.GroupId))
                .Select(session => groupMap[session.GroupId]).Distinct()) {
                Group group = newGroups[groupId];
                if (localGame.SupportsPlayerCount(group.Players.Count))
                    db.GroupGames.Add(GroupGame.Create(group, localGame));
            }

            foreach (BgtGameSession input in plan.GameSessions.Where(gameSession => gameSession.GameId == game.Id)) {
                GameSession gameSession = GameSession.CreateFromCompletedHistory(localId, groupMap[input.GroupId], input.StartedAt,
                    input.Players.OrderBy(player => player.Order).Select(player => playerMap[player.PlayerId]).ToArray(), input.Id,
                    recordStartingOrder: input.Players.All(player => player.Order.HasValue), input.EndedAt, input.ModifiedAt,
                    TimeSpan.FromTicks(input.PausedDurationTicks),
                    input.AdministrationDurationTicks is long ticks ? TimeSpan.FromTicks(ticks) : null);
                foreach (BgtGameSessionPlayer player in input.Players)
                    gameSession.Players.Single(candidate => candidate.PlayerId == playerMap[player.PlayerId]).Placement = player.Placement;
                db.GameSessions.Add(gameSession);
            }
            await _transferModules.Single(module => module.CanHandle(game.Key)).ImportAsync(db, game,
                plan.GameSessions.Where(gameSession => gameSession.GameId == game.Id).ToArray(), playerMap, cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
