using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

/// <summary>Combines the current roster and color defaults with the last completed result for this game and group.</summary>
public sealed class ManualPreparationQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public ManualPreparationQuery(IDbContextFactory<BoardgameTrackerDbContext> factory) {
        _contextFactory = factory;
    }

    public async Task<ManualPreparationData> GetAsync(string gameKey, Guid groupId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        ManualPreparationContext context = await LoadContextAsync(db, gameKey, groupId, cancellationToken);
        Dictionary<Guid, PlayerColor> colors = await db.GroupGamePlayerColors
            .Where(color => color.GroupId == groupId && color.GameId == context.Configuration.GameId)
            .ToDictionaryAsync(color => color.PlayerId, color => color.DefaultColor, cancellationToken);
        var completed = await db.GameSessions
            .Where(session => session.GameId == context.Configuration.Game.Id && session.GroupId == groupId && session.Status == GameSessionStatus.Completed)
            .Select(session => new { session.Id, session.StartedAt }).ToArrayAsync(cancellationToken);
        var last = completed.OrderByDescending(session => session.StartedAt).ThenBy(session => session.Id).FirstOrDefault();
        ManualGameSession? lastSession = null;
        if (last != null)
            lastSession = await db.ManualGameSessions.IgnoreAutoIncludes()
                .Include(detail => detail.Session).ThenInclude(session => session.Players).ThenInclude(player => player.Player)
                .Include(detail => detail.Session).ThenInclude(session => session.Players).ThenInclude(player => player.Manual)
                .SingleAsync(detail => detail.GameSessionId == last.Id, cancellationToken);

        return new(context.Configuration, context.Group, colors, lastSession);
    }

    // Both preparation and start validate against the complete, current persisted membership.
    internal static async Task<ManualPreparationContext> LoadContextAsync(BoardgameTrackerDbContext db, string gameKey,
        Guid groupId, CancellationToken token, bool forStart = false) {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameKey);
        ArgumentOutOfRangeException.ThrowIfEqual(groupId, Guid.Empty);
        if (!ManualGame.MatchesKey(gameKey))
            throw new InvalidOperationException("The selected game does not belong to ManualGames.");
        IQueryable<ManualGame> games = forStart ? db.ManualGames.AsTracking() : db.ManualGames;
        IQueryable<Group> groups = forStart ? db.Groups.AsTracking() : db.Groups;
        ManualGame config = await games.SingleOrDefaultAsync(manual => manual.Game.Key == gameKey, token)
            ?? throw new InvalidOperationException("Manual game configuration is missing.");
        Game game = config.Game;
        Group group = await groups.Include(group => group.Players.OrderBy(member => member.DefaultOrder)).SingleOrDefaultAsync(group => group.Id == groupId, token)
            ?? throw new InvalidOperationException("The selected group does not exist.");
        if (group.IsArchived)
            throw new InvalidOperationException("An archived group cannot start a session.");
        if (!await db.GroupGames.AnyAsync(assignment => assignment.GameId == game.Id && assignment.GroupId == groupId, token))
            throw new InvalidOperationException("The group is not assigned to the selected game.");
        if (!game.SupportsPlayerCount(group.Players.Count))
            throw new InvalidOperationException("The complete group membership is outside the game's player limits.");
        if (await db.GameSessions.AnyAsync(session => session.GameId == game.Id && session.GroupId == groupId
            && GameSessionStatusSets.Open.Contains(session.Status), token))
            throw new InvalidOperationException("This game and group already have an open session.");
        return new(config, group);
    }
}

internal sealed record ManualPreparationContext(ManualGame Configuration, Group Group);
public sealed record ManualPreparationData(ManualGame Configuration, Group Group,
    IReadOnlyDictionary<Guid, PlayerColor> DefaultColors, ManualGameSession? LastSession);
