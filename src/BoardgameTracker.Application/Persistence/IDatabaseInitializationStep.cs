namespace BoardgameTracker.Application.Persistence;

/// <summary>
/// Contributes a schema check or reference data update after database creation. The initializer
/// runs registered steps in order on one context and can run them again on a later activation.
/// Each step must recognize work already applied, including after a later step failed.
/// </summary>
public interface IDatabaseInitializationStep {
    Task ExecuteAsync(
        BoardgameTrackerDbContext dbContext,
        CancellationToken cancellationToken = default);
}
