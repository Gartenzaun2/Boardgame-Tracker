using BoardgameTracker.Application.Groups;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Setup;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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

        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        Game game = await db.Games.AsTracking().SingleOrDefaultAsync(game => game.Key == ArkNovaGame.Key, cancellationToken)
            ?? throw new InvalidOperationException("Ark Nova reference data is missing from the database.");
        Group group = await GroupsQuery.FindEligibleForGameSessionStartAsync(db, game, command.GroupId, trackChanges: true, cancellationToken)
            ?? throw new InvalidOperationException("The selected group is unavailable for a new game session.");

        ArkNovaGameSessionSetup.Validate(command.Players);

        HashSet<Guid> groupPlayers = [.. group.Players.Select(groupPlayer => groupPlayer.PlayerId)];
        HashSet<Guid> gameSessionPlayers = [.. command.Players.Select(player => player.PlayerId)];

        if (!groupPlayers.SetEquals(gameSessionPlayers))
            throw new InvalidOperationException("The game session players must match the fixed group membership.");

        HashSet<int> availableZooPlanNumbers = await db.ArkNovaZooPlans.Select(plan => plan.Number).ToHashSetAsync(cancellationToken);
        if (command.Players.Any(player => !availableZooPlanNumbers.Contains(player.SelectedZooPlanNumber!.Value)))
            throw new InvalidOperationException("The game session contains an unknown Ark Nova zoo plan.");

        IReadOnlyList<Guid> playerIds = [.. command.Players.Select(player => player.PlayerId)];
        GameSession gameSession = new(game, group, command.StartedAt, playerIds, preparation: command.Preparation);

        Dictionary<Guid, int> zooPlanNumbersByPlayerId = command.Players.ToDictionary(player => player.PlayerId, player => player.SelectedZooPlanNumber!.Value);
        foreach (GameSessionPlayer participant in gameSession.Players)
            db.ArkNovaGameSessionPlayers.Add(new(participant, zooPlanNumbersByPlayerId[participant.PlayerId]));

        gameSession.CaptureColors(command.Players.ToDictionary(player => player.PlayerId, player => player.Color));
        await GroupGameDefaults.SaveAsync(db, gameSession, cancellationToken);
        db.GameSessions.Add(gameSession);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return gameSession.Id;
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
