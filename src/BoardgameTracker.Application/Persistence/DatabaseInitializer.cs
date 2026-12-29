using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Persistence;

/// <summary>
/// Creates the local development database when needed and ensures mandatory
/// application reference data exists before database-backed screens are shown.
/// </summary>
public sealed class DatabaseInitializer {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly IEnumerable<IDatabaseInitializationStep> _initializationSteps;

    public DatabaseInitializer(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, IEnumerable<IDatabaseInitializationStep> initializationSteps) {
        _contextFactory = contextFactory;
        _initializationSteps = initializationSteps;
    }

    /// <summary>Serializes initialization by window activation and native actions. Each caller still runs all steps.</summary>
    private readonly SemaphoreSlim _initializationGate = new(1);

    public async Task InitializeAsync(CancellationToken cancellationToken = default) {
        await _initializationGate.WaitAsync(cancellationToken);
        try {
            await using BoardgameTrackerDbContext dbContext =
                await _contextFactory.CreateDbContextAsync(cancellationToken);

            await dbContext.Database.EnsureCreatedAsync(cancellationToken);
            foreach (IDatabaseInitializationStep step in _initializationSteps)
                await step.ExecuteAsync(dbContext, cancellationToken);
        } finally {
            _initializationGate.Release();
        }
    }
}
