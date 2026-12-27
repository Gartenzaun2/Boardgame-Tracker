using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Setup;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Application.Persistence;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions;

/// <summary>Validates persisted group/reference data before creating the complete session snapshot.</summary>
public sealed class StartArkNovaGameSessionUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public StartArkNovaGameSessionUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task<Guid> StartAsync(StartArkNovaGameSessionCommand command, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentOutOfRangeException.ThrowIfEqual(command.GroupId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(command.Players);

        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        Game game = await dbContext.Games.AsTracking().SingleOrDefaultAsync(game => game.Key == ArkNovaGame.Key, cancellationToken)
            ?? throw new InvalidOperationException("Ark Nova reference data is missing from the database.");
        Group group = await GameSessionStartGroup.FindAsync(dbContext, dbContext.Groups.AsTracking(), game, command.GroupId, cancellationToken)
            ?? throw new InvalidOperationException("The selected group is unavailable for a new game session.");

        ArkNovaGameSessionSetup.Validate(command.Players);

        HashSet<Guid> groupPlayers = [.. group.Players.Select(groupPlayer => groupPlayer.PlayerId)];
        HashSet<Guid> gameSessionPlayers = [.. command.Players.Select(player => player.PlayerId)];

        if (!groupPlayers.SetEquals(gameSessionPlayers))
            throw new InvalidOperationException("The game session players must match the fixed group membership.");

        HashSet<int> availableZooPlanNumbers = await dbContext.ArkNovaZooPlans.Select(plan => plan.Number).ToHashSetAsync(cancellationToken);
        if (command.Players.Any(player => !availableZooPlanNumbers.Contains(player.SelectedZooPlanNumber!.Value)))
            throw new InvalidOperationException("The game session contains an unknown Ark Nova zoo plan.");

        IReadOnlyList<Guid> playerIds = [.. command.Players.Select(player => player.PlayerId)];
        GameSession gameSession = new(game, group, command.StartedAt, playerIds, preparation: command.Preparation);

        Dictionary<Guid, int> zooPlanNumbersByPlayerId = command.Players.ToDictionary(player => player.PlayerId, player => player.SelectedZooPlanNumber!.Value);
        foreach (GameSessionPlayer gameSessionPlayer in gameSession.Players)
            gameSessionPlayer.SelectZooPlan(zooPlanNumbersByPlayerId[gameSessionPlayer.PlayerId]);

        await SaveDefaultsAsync(dbContext, command, gameSession, cancellationToken);
        dbContext.GameSessionPlayerColors.AddRange(GameSessionPlayerColor.Create(gameSession,
            command.Players.ToDictionary(player => player.PlayerId, player => player.Color)));

        await dbContext.GameSessions.AddAsync(gameSession, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return gameSession.Id;
    }

    private static async Task SaveDefaultsAsync(
        BoardgameTrackerDbContext dbContext,
        StartArkNovaGameSessionCommand command,
        GameSession gameSession,
        CancellationToken cancellationToken) {
        Group group = gameSession.Group;
        if (gameSession.HasStartingOrder) {
            // Free the unique order index before applying a permutation.
            await dbContext.GroupPlayers.Where(player => player.GroupId == group.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    player => player.DefaultOrder, player => player.DefaultOrder + 1000), cancellationToken);
            foreach (GameSessionPlayer player in gameSession.Players)
                await dbContext.GroupPlayers.Where(candidate => candidate.GroupId == group.Id && candidate.PlayerId == player.PlayerId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.DefaultOrder, player.Order!.Value), cancellationToken);
        }

        // Replacing the optional rows permits full color swaps without invalid temporary colors.
        // Deletion and insertion are protected by the same transaction as the session snapshots.
        IReadOnlyList<GroupGamePlayerColor> colors = GroupGamePlayerColor.Create(group, gameSession.GameId,
            command.Players.ToDictionary(player => player.PlayerId, player => player.Color));
        await dbContext.GroupGamePlayerColors.Where(color => color.GroupId == group.Id && color.GameId == gameSession.GameId)
            .ExecuteDeleteAsync(cancellationToken);
        dbContext.GroupGamePlayerColors.AddRange(colors);
    }
}

/// <summary>
/// Describes the complete user request to turn an already prepared Ark Nova setup
/// into a persisted running game session. The player setup objects are Core types
/// because they represent the same domain setup state that Core validates; no
/// second Application DTO is needed for identical data.
/// </summary>
public sealed record StartArkNovaGameSessionCommand(Guid GroupId, DateTimeOffset StartedAt,
    IReadOnlyList<ArkNovaGameSessionSetupPlayer> Players, PreparationTiming? Preparation = null);
