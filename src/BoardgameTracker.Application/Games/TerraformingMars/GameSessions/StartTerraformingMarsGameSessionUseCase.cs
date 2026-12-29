using Microsoft.EntityFrameworkCore.Storage;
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
public sealed class StartTerraformingMarsGameSessionUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly ITerraformingMarsSettings _settings;
    private readonly TerraformingMarsContent _content;
    private readonly TerraformingMarsCatalog _catalog;

    public StartTerraformingMarsGameSessionUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, ITerraformingMarsSettings settings, TerraformingMarsContent content, TerraformingMarsCatalog catalog) {
        _contextFactory = contextFactory;
        _settings = settings;
        _content = content;
        _catalog = catalog;
    }

    public async Task<Guid> StartAsync(StartTerraformingMarsGameSessionCommand command, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Players);

        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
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
        bool captureCorporations = _settings.CaptureCorporations;
        bool captureGenerations = _settings.CaptureGenerations;
        TerraformingMarsCorporationId?[] selections = command.Players.Select(player => captureCorporations ? player.CorporationId : null).ToArray();
        _catalog.ValidateSelection(captureCorporations, selections);

        // These references must be tracked in this transaction. Add traverses the new session
        // graph and would otherwise schedule existing catalog and user rows for insertion.
        TerraformingMarsPlan? plan = await db.Set<TerraformingMarsPlan>().AsTracking()
            .SingleOrDefaultAsync(item => item.Id == command.PlanId, cancellationToken);
        if (plan == null || !_content.IsSelectable(plan))
            throw new InvalidOperationException("Selection is unavailable.");

        Dictionary<TerraformingMarsCorporationId, TerraformingMarsCorporation> corporationsById = [];
        if (captureCorporations) {
            TerraformingMarsCorporationId[] corporationIds = selections.OfType<TerraformingMarsCorporationId>().Distinct().ToArray();
            corporationsById = await db.Set<TerraformingMarsCorporation>().AsTracking()
                .Where(item => corporationIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
            if (corporationsById.Count != corporationIds.Length || !corporationsById.Values.All(_content.IsSelectable))
                throw new InvalidOperationException("Selection is unavailable.");
        }

        Guid[] orderedPlayerIds = [.. command.Players.OrderBy(player => player.Order).Select(player => player.PlayerId)];
        GameSession gameSession = new(game, group, command.StartedAt, orderedPlayerIds, preparation: command.Preparation);
        TerraformingMarsGameSession details = new(gameSession, plan, captureCorporations, captureGenerations, captureGenerations && _settings.Drafting);
        Dictionary<Guid, TerraformingMarsStartingPlayer> choicesByPlayerId = command.Players.ToDictionary(player => player.PlayerId);
        foreach (GameSessionPlayer participant in gameSession.Players) {
            TerraformingMarsCorporation? corporation = null;
            if (captureCorporations && choicesByPlayerId[participant.PlayerId].CorporationId is TerraformingMarsCorporationId corporationId)
                corporation = corporationsById[corporationId];
            participant.CaptureTerraformingMarsCorporation(corporation);
        }
        db.Add(details);

        // Free the unique order index before applying a permutation, within the same transaction.
        await db.GroupPlayers.Where(player => player.GroupId == group.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(player => player.DefaultOrder, player => player.DefaultOrder + 1000), cancellationToken);
        foreach (GameSessionPlayer player in gameSession.Players)
            await db.GroupPlayers.Where(candidate => candidate.GroupId == group.Id && candidate.PlayerId == player.PlayerId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.DefaultOrder, player.Order!.Value), cancellationToken);

        Dictionary<Guid, PlayerColor> colorsByPlayerId = command.Players.ToDictionary(player => player.PlayerId, player => player.Color!.Value);
        db.GameSessionPlayerColors.AddRange(GameSessionPlayerColor.Create(gameSession, colorsByPlayerId));
        IReadOnlyList<GroupGamePlayerColor> defaults = GroupGamePlayerColor.Create(group, game.Id, colorsByPlayerId);
        await db.GroupGamePlayerColors.Where(color => color.GroupId == group.Id && color.GameId == game.Id)
            .ExecuteDeleteAsync(cancellationToken);
        db.GroupGamePlayerColors.AddRange(defaults);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return gameSession.Id;
    }
}

public sealed record StartTerraformingMarsGameSessionCommand(string GameKey, Guid GroupId, DateTimeOffset StartedAt, IReadOnlyList<TerraformingMarsStartingPlayer> Players, TerraformingMarsPlanId PlanId, PreparationTiming? Preparation = null);
public sealed record TerraformingMarsStartingPlayer(Guid PlayerId, int? Order, PlayerColor? Color, TerraformingMarsCorporationId? CorporationId);
