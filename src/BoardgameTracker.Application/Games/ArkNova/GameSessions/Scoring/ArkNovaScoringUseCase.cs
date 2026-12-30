using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Games.ArkNova.PhotoDataset;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;

/// <summary>Coordinates incremental scoring and completion; domain types protect scoring rules.</summary>
public sealed class ArkNovaScoringUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ArkNovaPhotoDataset? _photoDataset;

    public ArkNovaScoringUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, ArkNovaPhotoDataset? photoDataset = null, TimeProvider? timeProvider = null) {
        _contextFactory = contextFactory;
        _photoDataset = photoDataset;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task SavePlayerScoreAsync(Guid gameSessionId, Guid playerId, int? attractiveness, int? conservation, int? reputation, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(playerId, Guid.Empty);
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        GameSession gameSession = await LoadScoringSessionAsync(dbContext, gameSessionId, cancellationToken);
        ArkNovaGameSessionPlayer? anSessionPlayer = await dbContext.ArkNovaGameSessionPlayers.AsTracking()
            .SingleOrDefaultAsync(anSessionPlayer => anSessionPlayer.GameSessionId == gameSessionId && anSessionPlayer.PlayerId == playerId, cancellationToken);

        if (anSessionPlayer == null)
            throw new InvalidOperationException("The Ark Nova GameSession player does not exist.");

        anSessionPlayer.SetScoreValues(attractiveness, conservation, reputation);
        await SaveScoringChangesAsync(dbContext, gameSession, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Applies confirmed photo scores as a single transaction after checking the session and every supplied player.</summary>
    /// <remarks>Saving changes writes the tracked scores inside the transaction. Only the subsequent
    /// commit makes them permanent. A missing participant rejects the entire selection.</remarks>
    public async Task SaveConfirmedPhotoScoresAsync(Guid gameSessionId, IReadOnlyList<ArkNovaConfirmedPhotoScore> scores,
        CancellationToken cancellationToken = default) {
        if (scores.Count == 0 || scores.Select(score => score.PlayerId).Distinct().Count() != scores.Count)
            throw new ArgumentException("Confirmed photo scores must identify distinct players.", nameof(scores));
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        GameSession gameSession = await LoadScoringSessionAsync(dbContext, gameSessionId, cancellationToken);
        Guid[] playerIds = scores.Select(score => score.PlayerId).ToArray();
        List<ArkNovaGameSessionPlayer> anSessionPlayers = await dbContext.ArkNovaGameSessionPlayers.AsTracking()
            .Where(anSessionPlayer => anSessionPlayer.GameSessionId == gameSessionId && playerIds.Contains(anSessionPlayer.PlayerId)).ToListAsync(cancellationToken);
        if (anSessionPlayers.Count != scores.Count)
            throw new InvalidOperationException("A confirmed photo player no longer belongs to this GameSession.");
        foreach (ArkNovaConfirmedPhotoScore score in scores)
            anSessionPlayers.Single(anSessionPlayer => anSessionPlayer.PlayerId == score.PlayerId).SetScoreValues(score.Attractiveness, score.Conservation, score.Reputation);
        await SaveScoringChangesAsync(dbContext, gameSession, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task AssignSpecialCardAsync(Guid gameSessionId, Guid playerId, Guid specialCardId, CancellationToken cancellationToken = default) {
        ValidateSpecialCardArguments(gameSessionId, playerId, specialCardId);
        await PersistSpecialCardAssignmentAsync(
            new ArkNovaGameSessionSpecialCardAssignment(gameSessionId, playerId, specialCardId),
            cancellationToken);
    }

    public async Task RemoveSpecialCardAsync(Guid gameSessionId, Guid playerId, Guid specialCardId, CancellationToken cancellationToken = default) {
        ValidateSpecialCardArguments(gameSessionId, playerId, specialCardId);
        await DeleteSpecialCardAssignmentAsync(gameSessionId, playerId, specialCardId, cancellationToken);
    }

    public async Task CompleteAsync(Guid gameSessionId, IReadOnlyDictionary<Guid, int> placements, DateTimeOffset completedAt, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(placements);
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        // Scores, status and placements must describe the same protected database
        // state; a previously prepared UI plan is validated again here.
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var (gameSession, anSessionPlayers) = await ArkNovaSessionQuery.LoadAsync(dbContext, gameSessionId, GameSessionStatus.Scoring, trackChanges: true, cancellationToken)
            ?? throw new InvalidOperationException("Missing scoring session.");
        ArkNovaScoringRules.CompleteScoring(gameSession, anSessionPlayers, placements, completedAt);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        // Only the real completion commit freezes labels, never review confirmation or historical corrections.
        if (_photoDataset == null)
            return;

        ArkNovaDatasetScore[] recordedScores = anSessionPlayers.Select(anSessionPlayer =>
            new ArkNovaDatasetScore(anSessionPlayer.SessionPlayer.Color!.Value.ToString().ToLowerInvariant(),
                anSessionPlayer.Attractiveness, anSessionPlayer.Conservation, anSessionPlayer.Reputation)).ToArray();
        await _photoDataset.FreezeGroundTruthAsync(gameSessionId, recordedScores);
    }

    public async Task DiscardAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        GameSession gameSession = await LoadScoringSessionAsync(dbContext, gameSessionId, cancellationToken);
        dbContext.GameSessions.Remove(gameSession);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    // Each context tracks only this scoring operation. Detect changes after applying all
    // confirmed scores so the entire photo and its game session share one timestamp.
    private async Task SaveScoringChangesAsync(BoardgameTrackerDbContext dbContext, GameSession gameSession, CancellationToken cancellationToken) {
        if (!dbContext.ChangeTracker.HasChanges())
            return;

        gameSession.RecordScoringUpdate(_timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task<GameSession> LoadScoringSessionAsync(BoardgameTrackerDbContext dbContext, Guid gameSessionId,
        CancellationToken cancellationToken) {
        IQueryable<GameSession> gameSessions = dbContext.GameSessions.AsTracking().IgnoreAutoIncludes();
        GameSession? gameSession = await gameSessions.SingleOrDefaultAsync(gameSession => gameSession.Id == gameSessionId
            && gameSession.Game.Key == ArkNovaGame.Key, cancellationToken);
        if (gameSession == null || gameSession.Status != GameSessionStatus.Scoring)
            throw new InvalidOperationException("Only a GameSession in scoring can be changed here.");
        return gameSession;
    }

    private static void ValidateSpecialCardArguments(Guid gameSessionId, Guid playerId, Guid specialCardId) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(playerId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(specialCardId, Guid.Empty);
    }

    private async Task PersistSpecialCardAssignmentAsync(ArkNovaGameSessionSpecialCardAssignment assignment, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(assignment);
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);

        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        GameSession gameSession = await LoadScoringSessionAsync(dbContext, assignment.GameSessionId, cancellationToken);
        bool playerExists = await dbContext.ArkNovaGameSessionPlayers.AnyAsync(anSessionPlayer => anSessionPlayer.GameSessionId == assignment.GameSessionId
            && anSessionPlayer.PlayerId == assignment.PlayerId && anSessionPlayer.SessionPlayer.Color != null, cancellationToken);
        if (!playerExists)
            throw new InvalidOperationException("Only active cards may be assigned to an existing player.");
        if (!await dbContext.ArkNovaSpecialCards.AnyAsync(card => card.Id == assignment.SpecialCardId && !card.IsArchived, cancellationToken))
            throw new InvalidOperationException("Only active special cards may be assigned.");
        bool exists = await dbContext.ArkNovaGameSessionSpecialCardAssignments.AnyAsync(
            candidate => candidate.GameSessionId == assignment.GameSessionId
                 && candidate.PlayerId == assignment.PlayerId
                 && candidate.SpecialCardId == assignment.SpecialCardId,
            cancellationToken);

        if (!exists) {
            dbContext.ArkNovaGameSessionSpecialCardAssignments.Add(assignment);
            await SaveScoringChangesAsync(dbContext, gameSession, cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task DeleteSpecialCardAssignmentAsync(Guid gameSessionId, Guid playerId, Guid specialCardId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        GameSession gameSession = await LoadScoringSessionAsync(dbContext, gameSessionId, cancellationToken);

        ArkNovaGameSessionSpecialCardAssignment? assignment = await dbContext.ArkNovaGameSessionSpecialCardAssignments.AsTracking()
            .SingleOrDefaultAsync(
                candidate => candidate.GameSessionId == gameSessionId && candidate.PlayerId == playerId && candidate.SpecialCardId == specialCardId,
                cancellationToken);

        if (assignment != null) {
            dbContext.ArkNovaGameSessionSpecialCardAssignments.Remove(assignment);
            await SaveScoringChangesAsync(dbContext, gameSession, cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

}

public sealed record ArkNovaConfirmedPhotoScore(Guid PlayerId, int? Attractiveness, int? Conservation, int? Reputation);
