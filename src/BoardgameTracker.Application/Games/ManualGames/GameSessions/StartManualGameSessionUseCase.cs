using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

/// <summary>Rechecks the group and captures the active scoring rules before saving the start and updated defaults together.</summary>
public sealed class StartManualGameSessionUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public StartManualGameSessionUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task<Guid> StartAsync(StartManualGameSessionCommand command, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Players);

        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        (ManualGame configuration, Group group) = await ManualPreparationQuery.LoadEligibleGameAndGroupAsync(db, command.GameKey, command.GroupId, trackChanges: true, cancellationToken);

        Guid[] playerIds = [.. command.Players.Select(player => player.PlayerId)];
        HashSet<Guid> distinctPlayerIds = [.. playerIds];
        if (playerIds.Length != group.Players.Count || distinctPlayerIds.Count != playerIds.Length
            || !distinctPlayerIds.SetEquals(group.Players.Select(player => player.PlayerId)))
            throw new InvalidOperationException("Session participants must exactly match the complete group membership.");

        GameSession.ValidateStartingOrder(command.Players.Select(player => player.Order).ToArray());
        if (command.Players.Any(player => player.Order.HasValue != configuration.CapturePlayerOrder))
            throw new InvalidOperationException("Starting order no longer matches the saved configuration.");
        if (command.Players.Any(player => player.Color.HasValue != configuration.CapturePlayerColors))
            throw new InvalidOperationException("Player colors no longer match the saved configuration.");

        Guid[] orderedPlayerIds = configuration.CapturePlayerOrder
            ? command.Players.OrderBy(player => player.Order).Select(player => player.PlayerId).ToArray()
            : playerIds;
        GameSession gameSession = new(configuration.Game, group, command.StartedAt, orderedPlayerIds, recordStartingOrder: configuration.CapturePlayerOrder, preparation: command.Preparation);
        db.GameSessions.Add(gameSession);
        db.ManualGameSessions.Add(new(gameSession, configuration));

        if (configuration.CapturePlayerOrder) {
            // Free the unique order index before applying a permutation, within the same transaction.
            await db.GroupPlayers.Where(player => player.GroupId == group.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(player => player.DefaultOrder, player => player.DefaultOrder + 1000), cancellationToken);
            foreach (GameSessionPlayer player in gameSession.Players)
                await db.GroupPlayers.Where(candidate => candidate.GroupId == group.Id && candidate.PlayerId == player.PlayerId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.DefaultOrder, player.Order!.Value), cancellationToken);
        }

        if (configuration.CapturePlayerColors) {
            Dictionary<Guid, PlayerColor> colorsByPlayerId = command.Players.ToDictionary(player => player.PlayerId, player => player.Color!.Value);
            db.GameSessionPlayerColors.AddRange(GameSessionPlayerColor.Create(gameSession, colorsByPlayerId));
            IReadOnlyList<GroupGamePlayerColor> defaults = GroupGamePlayerColor.Create(group, configuration.GameId, colorsByPlayerId);
            await db.GroupGamePlayerColors.Where(color => color.GroupId == group.Id && color.GameId == configuration.GameId)
                .ExecuteDeleteAsync(cancellationToken);
            db.GroupGamePlayerColors.AddRange(defaults);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return gameSession.Id;
    }
}

public sealed record StartManualGameSessionCommand(string GameKey, Guid GroupId, DateTimeOffset StartedAt, IReadOnlyList<ManualStartingPlayer> Players, PreparationTiming? Preparation = null);
public sealed record ManualStartingPlayer(Guid PlayerId, int? Order, PlayerColor? Color);
