using BoardgameTracker.Application.Games;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames;

public sealed class ManualGameUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory, IGameEnabledStore enabledStore) {
    public async Task<Guid> SaveAsync(ManualGameCommand command, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.BadgeText);
        if (command.BadgeText.Trim().Length > BgtFormat.MaximumStringLength)
            throw new ManualGameValidationException(ManualGameError.BadgeTooLong);
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        string name = command.Name.Trim();
        if (await db.Games.AnyAsync(game => game.Id != command.GameId && game.Name == name
            && db.ManualGames.Any(manual => manual.GameId == game.Id), cancellationToken))
            throw new ManualGameValidationException(ManualGameError.DuplicateName);

        if (command.GameId is Guid id) {
            ManualGame manual = await db.ManualGames.AsTracking().SingleOrDefaultAsync(game => game.GameId == id, cancellationToken)
                ?? throw new ManualGameValidationException(ManualGameError.NotFound);
            Game game = manual.Game;
            if (command.MaxPlayers != game.MaxPlayers)
                throw new ManualGameValidationException(ManualGameError.MaximumLocked);
            if (await db.GroupGames.AnyAsync(assignment => assignment.GameId == id
                && db.GroupPlayers.Count(player => player.GroupId == assignment.GroupId) < command.MinPlayers, cancellationToken))
                throw new ManualGameValidationException(ManualGameError.AssignedGroups);
            manual.UpdateMetadata(name, command.BadgeText, command.MinPlayers, command.MaxPlayers);
            manual.SetConfiguration(command.Options);
        } else {
            Game game = new(ManualGame.CreateKey(), name, command.BadgeText, command.MinPlayers, command.MaxPlayers);
            ManualGame manual = new(game, command.Options);
            db.AddRange(game, manual);
            command = command with { GameId = game.Id };
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return command.GameId!.Value;
    }

    public async Task<ManualGameDetails?> GetAsync(string gameKey, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.ManualGames.Where(manual => manual.Game.Key == gameKey)
            .Select(manual => new {
                Configuration = manual,
                HasSessions = db.GameSessions.Any(session => session.GameId == manual.GameId),
                HasOpenSessions = db.GameSessions.Any(session => session.GameId == manual.GameId
                    && (session.Status == GameSessionStatus.Running || session.Status == GameSessionStatus.Scoring))
            }).SingleOrDefaultAsync(cancellationToken);
        return row is null ? null : new(row.Configuration, row.HasSessions, row.HasOpenSessions,
            row.HasOpenSessions || enabledStore.IsEnabled(gameKey));
    }

    public async Task DeleteAsync(Guid gameId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        string gameKey;
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken)) {
            if (!await db.ManualGames.AnyAsync(game => game.GameId == gameId, cancellationToken))
                throw new ManualGameValidationException(ManualGameError.NotFound);
            Game game = await db.Games.AsTracking().SingleAsync(game => game.Id == gameId, cancellationToken);
            if (await db.GameSessions.AnyAsync(session => session.GameId == gameId, cancellationToken))
                throw new ManualGameValidationException(ManualGameError.HasSessions);
            gameKey = game.Key;
            await db.GroupGamePlayerColors.Where(color => color.GameId == gameId).ExecuteDeleteAsync(cancellationToken);
            await db.GroupGames.Where(assignment => assignment.GameId == gameId).ExecuteDeleteAsync(cancellationToken);
            db.Games.Remove(game);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        // A failed cleanup may leave an unused preference for a key that is never reused.
        // It must not affect the committed deletion or trigger a visibility rollback.
        try {
            enabledStore.SetEnabled(gameKey, true);
        } catch (Exception exception) {
            throw new ManualGamePreferenceCleanupException(gameId, exception);
        }
    }
}

public sealed record ManualGameCommand(Guid? GameId, string Name, string BadgeText, int MinPlayers, int MaxPlayers, ManualGameOptions Options);
public sealed record ManualGameDetails(ManualGame Configuration, bool HasSessions, bool HasOpenSessions, bool IsEnabled);
public enum ManualGameError { DuplicateName, MaximumLocked, AssignedGroups, HasSessions, NotFound, BadgeTooLong }
public sealed class ManualGameValidationException(ManualGameError error) : InvalidOperationException(error.ToString()) {
    public ManualGameError Error { get; } = error;
}

/// <summary>The database deletion succeeded; only the host preference cleanup failed.</summary>
public sealed class ManualGamePreferenceCleanupException(Guid gameId, Exception innerException)
    : Exception("The manual game was deleted, but its visibility preference could not be removed.", innerException) {
    public Guid GameId { get; } = gameId;
}
