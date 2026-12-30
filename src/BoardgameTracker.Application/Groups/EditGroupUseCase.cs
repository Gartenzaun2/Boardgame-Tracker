using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.Groups;

/// <summary>Changes group metadata, fixed-member order and current game assignments atomically.</summary>
public sealed class EditGroupUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public EditGroupUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task UpdateGroupAsync(EditGroupCommand command, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentOutOfRangeException.ThrowIfEqual(command.GroupId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Name);
        ArgumentNullException.ThrowIfNull(command.OrderedPlayerIds);
        ArgumentNullException.ThrowIfNull(command.GameIds);
        Guid[] gameIds = command.GameIds.Distinct().ToArray();
        if (gameIds.Contains(Guid.Empty))
            throw new ArgumentException("Game IDs must not be empty.", nameof(command));

        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        // Keep the group detached. The direct updates below bypass EF change tracking, and the final
        // SaveChanges must not replay the order changes when it inserts new assignments.
        Group group = await dbContext.Groups.IgnoreAutoIncludes().Include(group => group.Players)
            .SingleOrDefaultAsync(group => group.Id == command.GroupId, cancellationToken)
            ?? throw new InvalidOperationException("The group does not exist.");
        group.Name = command.Name;
        group.IsArchived = command.IsArchived;
        group.SetDefaultOrder(command.OrderedPlayerIds);

        if (command.IsArchived) {
            bool hasOpenSessions = await dbContext.GameSessions.AnyAsync(gameSession => gameSession.GroupId == group.Id
                && GameSessionStatusSets.Open.Contains(gameSession.Status), cancellationToken);
            if (hasOpenSessions)
                throw new InvalidOperationException("A group with an open game session cannot be archived.");
        }

        Game[] games = await GroupsQuery.LoadSelectedGamesAsync(dbContext, gameIds, cancellationToken);
        Guid[] assignedIds = await GroupsQuery.ListAssignedGameIdsAsync(dbContext, group.Id, cancellationToken);
        Guid[] removedIds = assignedIds.Except(gameIds).ToArray();
        if (await dbContext.GameSessions.AnyAsync(gameSession => gameSession.GroupId == group.Id && removedIds.Contains(gameSession.GameId)
            && GameSessionStatusSets.Open.Contains(gameSession.Status), cancellationToken))
            throw new InvalidOperationException("A game assignment with an open game session cannot be removed.");

        await SaveGroupChangesAsync(dbContext, group, cancellationToken);
        await dbContext.GroupGames.Where(assignment => assignment.GroupId == group.Id && removedIds.Contains(assignment.GameId))
            .ExecuteDeleteAsync(cancellationToken);
        dbContext.GroupGames.AddRange(games.Where(game => !assignedIds.Contains(game.Id))
            .Select(game => GroupGame.Create(group, game)));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Writes metadata and reorders members inside the caller's transaction so a failed assignment change also rolls back the temporary positions.</summary>
    private static async Task SaveGroupChangesAsync(BoardgameTrackerDbContext dbContext, Group group, CancellationToken cancellationToken) {
        int updatedGroups = await dbContext.Groups
            .Where(candidate => candidate.Id == group.Id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(candidate => candidate.Name, group.Name)
                    .SetProperty(candidate => candidate.IsArchived, group.IsArchived),
                cancellationToken);

        if (updatedGroups != 1)
            throw new InvalidOperationException("The group no longer exists.");

        // Move all persisted orders outside the normal 1..n range first.
        // This avoids transient collisions with the unique (GroupId, DefaultOrder)
        // index while two players swap their positions.
        int orderOffset = group.Players.Count + 1000;

        await dbContext.GroupPlayers
            .Where(groupPlayer => groupPlayer.GroupId == group.Id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    groupPlayer => groupPlayer.DefaultOrder,
                    groupPlayer => groupPlayer.DefaultOrder + orderOffset),
                cancellationToken);

        foreach (GroupPlayer groupPlayer in group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder)) {
            int updatedPlayers = await dbContext.GroupPlayers
                .Where(candidate =>
                    candidate.GroupId == group.Id
                    && candidate.PlayerId == groupPlayer.PlayerId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        candidate => candidate.DefaultOrder,
                        groupPlayer.DefaultOrder),
                    cancellationToken);

            if (updatedPlayers != 1) {
                throw new InvalidOperationException(
                    "A group player no longer exists.");
            }
        }
    }
}

public sealed record EditGroupCommand(Guid GroupId, string Name, bool IsArchived,
    IReadOnlyList<Guid> OrderedPlayerIds, IReadOnlyCollection<Guid> GameIds);
