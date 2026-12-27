using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Groups;

/// <summary>Explicitly creates a new group, including when another group has the same players.</summary>
public sealed class CreateGroupUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory)
{
    public async Task<Guid> CreateGroupAsync(CreateGroupCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Name);
        ArgumentNullException.ThrowIfNull(command.Players);
        ArgumentNullException.ThrowIfNull(command.GameIds);
        if (command.Players.Count == 0)
            throw new ArgumentException("A group must contain at least one player.", nameof(command));

        Guid[] existingPlayerIds = command.Players.Where(player => player.ExistingPlayerId.HasValue)
            .Select(player => player.ExistingPlayerId!.Value).ToArray();
        if (existingPlayerIds.Contains(Guid.Empty) || existingPlayerIds.Distinct().Count() != existingPlayerIds.Length)
            throw new ArgumentException("Existing players must have distinct nonempty IDs.", nameof(command));
        Guid[] gameIds = command.GameIds.Distinct().ToArray();
        if (gameIds.Contains(Guid.Empty))
            throw new ArgumentException("Game IDs must not be empty.", nameof(command));

        await using BoardgameTrackerDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        // Validation and all inserts share a transaction, including new players in the draft.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var existing = await db.Players.AsTracking().Where(player => existingPlayerIds.Contains(player.Id) && !player.IsArchived)
            .ToDictionaryAsync(player => player.Id, cancellationToken);
        if (existing.Count != existingPlayerIds.Length)
            throw new InvalidOperationException("At least one selected player does not exist or is inactive.");
        Game[] games = await db.Games.Where(game => gameIds.Contains(game.Id)).ToArrayAsync(cancellationToken);
        if (games.Length != gameIds.Length)
            throw new InvalidOperationException("At least one selected game does not exist.");

        Player[] players = command.Players.Select(input => input.ExistingPlayerId is Guid id
            ? existing[id] : new Player(input.Name, input.IsGuest)).ToArray();
        Group group = new(command.Name, players);
        db.Groups.Add(group);
        db.GroupGames.AddRange(games.Select(game => GroupGame.Create(group, game)));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return group.Id;
    }

    public async Task<IReadOnlyList<Player>> GetSelectablePlayersAsync(CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Players.Where(player => !player.IsArchived).OrderBy(player => player.Name)
            .ToArrayAsync(cancellationToken);
    }
}

/// <summary>A deliberate new identity; duplicate membership does not trigger automatic reuse.</summary>
public sealed record CreateGroupCommand(string Name, IReadOnlyList<CreateGroupPlayerInput> Players, IReadOnlyCollection<Guid> GameIds);
public sealed record CreateGroupPlayerInput(Guid? ExistingPlayerId, string Name, bool IsGuest);
