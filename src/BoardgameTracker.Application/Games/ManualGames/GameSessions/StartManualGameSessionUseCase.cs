using BoardgameTracker.Application.Groups;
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

        Guid[] orderedPlayerIds = configuration.CapturePlayerOrder
            ? command.Players.OrderBy(player => player.Order).Select(player => player.PlayerId).ToArray()
            : command.Players.Select(player => player.PlayerId).ToArray();
        GameSession gameSession = new(configuration.Game, group, command.StartedAt, orderedPlayerIds, recordStartingOrder: configuration.CapturePlayerOrder, preparation: command.Preparation);

        GameSession.ValidateStartingOrder(command.Players.Select(player => player.Order).ToArray());
        if (command.Players.Any(player => player.Order.HasValue != configuration.CapturePlayerOrder))
            throw new InvalidOperationException("Starting order no longer matches the saved configuration.");
        if (command.Players.Any(player => player.Color.HasValue != configuration.CapturePlayerColors))
            throw new InvalidOperationException("Player colors no longer match the saved configuration.");

        IReadOnlyList<PlayerColor> allowedColors = configuration.AllowedColors;
        if (command.Players.Any(player => player.Color is PlayerColor color && !allowedColors.Contains(color)))
            throw new ArgumentOutOfRangeException(nameof(command), "A selected color is not allowed for this game.");

        db.GameSessions.Add(gameSession);
        db.ManualGameSessions.Add(new(gameSession, configuration));

        if (configuration.CapturePlayerColors)
            gameSession.CaptureColors(command.Players.ToDictionary(player => player.PlayerId, player => player.Color!.Value));
        await GroupGameDefaults.SaveAsync(db, gameSession, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return gameSession.Id;
    }
}

public sealed record StartManualGameSessionCommand(string GameKey, Guid GroupId, DateTimeOffset StartedAt, IReadOnlyList<ManualStartingPlayer> Players, PreparationTiming? Preparation = null);
public sealed record ManualStartingPlayer(Guid PlayerId, int? Order, PlayerColor? Color);
