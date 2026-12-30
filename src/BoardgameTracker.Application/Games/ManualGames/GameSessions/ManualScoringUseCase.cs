using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

/// <summary>Saves partial input without completing the game. Missing points remain distinct from zero.</summary>
public sealed class ManualScoringUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public ManualScoringUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory) {
        _contextFactory = factory;
    }

    public async Task SaveDraftAsync(Guid gameSessionId, IReadOnlyList<ManualScoreInput> values, CancellationToken cancellationToken = default, bool? cooperativeWon = null, int? sharedPoints = null) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        ManualGameSession context = await LoadAsync(db, gameSessionId, cancellationToken);
        if (context.Session.Status != GameSessionStatus.Scoring)
            throw new InvalidOperationException("Only scoring sessions accept draft changes.");
        ApplyDraft(context, values, cooperativeWon, sharedPoints);
        context.Session.RecordScoringUpdate(DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    internal static async Task<ManualGameSession> LoadAsync(BoardgameTrackerDbContext db, Guid gameSessionId, CancellationToken token, bool includeGame = false) {
        IQueryable<ManualGameSession> query = db.ManualGameSessions.AsTracking().IgnoreAutoIncludes();
        if (includeGame)
            query = query.Include(detail => detail.Session).ThenInclude(session => session.Game);
        return await query
            .Include(detail => detail.Session).ThenInclude(session => session.Players)
            .SingleOrDefaultAsync(detail => detail.GameSessionId == gameSessionId, token)
            ?? throw new InvalidOperationException("Manual session not found.");
    }

    internal static void ApplyDraft(ManualGameSession context, IReadOnlyList<ManualScoreInput> input, bool? cooperativeWon = null, int? sharedPoints = null) {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Count != context.Session.Players.Count
            || !input.Select(player => player.PlayerId).ToHashSet().SetEquals(context.Session.Players.Select(player => player.PlayerId)))
            throw new ArgumentException("The draft must contain exactly the persisted participants.", nameof(input));
        bool changedPoints = input.Any(value => value.Points != context.Session.Players.Single(participant => participant.PlayerId == value.PlayerId).Points);
        ManualScoreInput[] values;
        if (context.ScoringRulesSnapshot.PointsResultMode != ManualPointsResultMode.Manual && changedPoints)
            values = input.Select(player => player with { Placement = null }).ToArray();
        else
            values = input.ToArray();

        ManualScoringRules.ValidateDraft(context.ScoringRulesSnapshot, values, cooperativeWon, sharedPoints);
        context.SetResult(cooperativeWon, sharedPoints);
        foreach (ManualScoreInput value in values) {
            GameSessionPlayer participant = context.Session.Players.Single(player => player.PlayerId == value.PlayerId);
            participant.Placement = value.Placement;
            participant.Points = value.Points;
        }
    }

    internal static ManualScoreInput[] ReadValues(ManualGameSession context)
        => context.Session.Players.Select(player =>
        new ManualScoreInput(player.PlayerId, player.Points, player.Placement)).ToArray();
}
