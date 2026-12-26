using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

public sealed class ManualPreparationQuery(IDbContextFactory<BoardgameTrackerDbContext> factory) {
    public async Task<ManualPreparationData> GetAsync(string gameKey, Guid groupId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        ManualPreparationContext context = await LoadContextAsync(db, gameKey, groupId, cancellationToken);
        var players = await (from membership in db.GroupPlayers
                             let player = membership.Player
                             join color in db.GroupGamePlayerColors.Where(color => color.GameId == context.Configuration.Game.Id)
                                 on new { membership.GroupId, membership.PlayerId } equals new { color.GroupId, color.PlayerId } into colors
                             from color in colors.DefaultIfEmpty()
                             where membership.GroupId == groupId
                             orderby membership.DefaultOrder
                             select new ManualPreparationPlayer(player.Id, player.Name, membership.DefaultOrder,
                                 color == null ? (PlayerColor?)null : color.DefaultColor)).ToArrayAsync(cancellationToken);
        var completed = await db.GameSessions
            .Where(session => session.GameId == context.Configuration.Game.Id && session.GroupId == groupId && session.Status == GameSessionStatus.Completed)
            .Select(session => new { session.Id, session.StartedAt }).ToArrayAsync(cancellationToken);
        var last = completed.OrderByDescending(session => session.StartedAt).ThenBy(session => session.Id).FirstOrDefault();
        ManualLastSession? lastSession = null;
        if (last is not null) {
            ManualLastPlayer[] results = await (from participant in db.GameSessionPlayers
                let player = participant.Player
                let detail = participant.Manual
                where participant.GameSessionId == last.Id
                select new ManualLastPlayer(participant.PlayerId, player.Name, participant.Placement,
                    detail == null ? (int?)null : detail.Points)).ToArrayAsync(cancellationToken);
            ManualGameSession sessionDetail = await db.ManualGameSessions.SingleAsync(session => session.GameSessionId == last.Id, cancellationToken);
            lastSession = new(last.StartedAt, results, sessionDetail.ScoringRulesSnapshot.ResultMode, sessionDetail.CooperativeWon, sessionDetail.SharedPoints);
        }
        return new(context.Configuration.Game.Id, context.Configuration.Game.Key, context.Configuration.Game.Name, context.Configuration.Game.BadgeText, context.Group.Id,
            context.Group.Name, context.Configuration.CapturePlayerOrder, context.Configuration.CapturePlayerColors, players, lastSession);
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
        Group group = await groups.Include(group => group.Players).SingleOrDefaultAsync(group => group.Id == groupId, token)
            ?? throw new InvalidOperationException("The selected group does not exist.");
        if (group.IsArchived)
            throw new InvalidOperationException("An archived group cannot start a session.");
        if (!await db.GroupGames.AnyAsync(assignment => assignment.GameId == game.Id && assignment.GroupId == groupId, token))
            throw new InvalidOperationException("The group is not assigned to the selected game.");
        if (!game.SupportsPlayerCount(group.Players.Count))
            throw new InvalidOperationException("The complete group membership is outside the game's player limits.");
        if (await db.GameSessions.AnyAsync(session => session.GameId == game.Id && session.GroupId == groupId
            && (session.Status == GameSessionStatus.Running || session.Status == GameSessionStatus.Scoring), token))
            throw new InvalidOperationException("This game and group already have an open session.");
        return new(config, group);
    }
}

internal sealed record ManualPreparationContext(ManualGame Configuration, Group Group);
public sealed record ManualPreparationData(Guid GameId, string GameKey, string GameName, string BadgeText, Guid GroupId,
    string GroupName, bool CapturePlayerOrder, bool CapturePlayerColors, IReadOnlyList<ManualPreparationPlayer> Players, ManualLastSession? LastSession);
public sealed record ManualPreparationPlayer(Guid PlayerId, string Name, int DefaultOrder, PlayerColor? DefaultColor);
public sealed record ManualLastSession(DateTimeOffset StartedAt, IReadOnlyList<ManualLastPlayer> Players, ManualResultMode ResultMode, bool? CooperativeWon = null, int? SharedPoints = null);
public sealed record ManualLastPlayer(Guid PlayerId, string Name, int? Placement, int? Points);
