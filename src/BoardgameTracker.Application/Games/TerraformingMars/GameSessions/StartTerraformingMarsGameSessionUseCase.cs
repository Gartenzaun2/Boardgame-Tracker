using BoardgameTracker.Core.Games;
using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.TerraformingMars.GameSessions;

/// <summary>Rechecks the group and captures the effective tracking options before saving the start and updated defaults together.</summary>
public sealed class StartTerraformingMarsGameSessionUseCase(
    IDbContextFactory<BoardgameTrackerDbContext> contextFactory, ITerraformingMarsSettings settings,
    TerraformingMarsContent content, TerraformingMarsCatalog catalog) {
    public async Task<Guid> StartAsync(StartTerraformingMarsGameSessionCommand command, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Players);

        await using BoardgameTrackerDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        (Game game, Group group) = await TerraformingMarsPreparationQuery.LoadEligibleGameAndGroupAsync(db, command.GameKey, command.GroupId, trackChanges: true, cancellationToken);

        Guid[] playerIds = [.. command.Players.Select(player => player.PlayerId)];
        HashSet<Guid> distinctPlayerIds = [.. playerIds];
        if (playerIds.Length != group.Players.Count || distinctPlayerIds.Count != playerIds.Length
            || !distinctPlayerIds.SetEquals(group.Players.Select(player => player.PlayerId)))
            throw new InvalidOperationException("Session participants must exactly match the complete group membership.");

        GameSession.ValidateStartingOrder(command.Players.Select(player => player.Order).ToArray());
        if (command.Players.Any(player => player.Order == null || player.Color == null))
            throw new InvalidOperationException("Order and colors are required.");
        TerraformingMarsPlayerColors.Rules.Validate(command.Players.Select(player => player.Color));
        bool corporations = settings.CaptureCorporations;
        bool generations = settings.CaptureGenerations;
        string?[] selections = command.Players.Select(player => corporations ? player.CorporationId : null).ToArray();
        catalog.ValidateSelection(corporations, selections);
        TerraformingMarsMaterial[] materials = await db.Set<TerraformingMarsMaterial>()
            .Where(item => item.Kind == TerraformingMarsMaterialKind.Plan ? item.Id == command.PlanId : selections.Contains(item.Id))
            .ToArrayAsync(cancellationToken);
        if (!materials.Any(item => item.Kind == TerraformingMarsMaterialKind.Plan)
            || selections.OfType<string>().Any(id => !materials.Any(item => item.Kind == TerraformingMarsMaterialKind.Corporation && item.Id == id))
            || !materials.All(content.IsSelectable))
            throw new InvalidOperationException("Selection is unavailable.");

        Guid[] orderedPlayerIds = [.. command.Players.OrderBy(player => player.Order).Select(player => player.PlayerId)];
        GameSession gameSession = new(game, group, command.StartedAt, orderedPlayerIds, preparation: command.Preparation);
        db.GameSessions.Add(gameSession);
        db.Add(new TerraformingMarsGameSession(gameSession.Id, command.PlanId, corporations, generations, generations && settings.Drafting));
        foreach (TerraformingMarsStartingPlayer player in command.Players)
            db.Add(new TerraformingMarsGameSessionPlayer(gameSession.Id, player.PlayerId, corporations ? player.CorporationId : null));

        // Free the unique order index before applying a permutation, within the same transaction.
        await db.GroupPlayers.Where(player => player.GroupId == group.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(player => player.DefaultOrder, player => player.DefaultOrder + 1000), cancellationToken);
        foreach (GameSessionPlayer player in gameSession.Players)
            await db.GroupPlayers.Where(candidate => candidate.GroupId == group.Id && candidate.PlayerId == player.PlayerId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.DefaultOrder, player.Order!.Value), cancellationToken);

        Dictionary<Guid, PlayerColor> colors = command.Players.ToDictionary(player => player.PlayerId, player => player.Color!.Value);
        db.GameSessionPlayerColors.AddRange(GameSessionPlayerColor.Create(gameSession, colors));
        IReadOnlyList<GroupGamePlayerColor> defaults = GroupGamePlayerColor.Create(group, game.Id, colors);
        await db.GroupGamePlayerColors.Where(color => color.GroupId == group.Id && color.GameId == game.Id)
            .ExecuteDeleteAsync(cancellationToken);
        db.GroupGamePlayerColors.AddRange(defaults);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return gameSession.Id;
    }
}

public sealed record StartTerraformingMarsGameSessionCommand(string GameKey, Guid GroupId, DateTimeOffset StartedAt, IReadOnlyList<TerraformingMarsStartingPlayer> Players, string PlanId, PreparationTiming? Preparation = null);
public sealed record TerraformingMarsStartingPlayer(Guid PlayerId, int? Order, PlayerColor? Color, string? CorporationId);
