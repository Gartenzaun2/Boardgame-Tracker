using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.TerraformingMars;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Application.Persistence;

namespace BoardgameTracker.Application.Games.TerraformingMars.Persistence;

/// <summary>
/// Synchronizes fixed game metadata and supplies missing material keys.
/// </summary>
public sealed class TerraformingMarsReferenceDataSeeder : IDatabaseInitializationStep {
    private readonly TerraformingMarsCatalog _catalog;

    public TerraformingMarsReferenceDataSeeder(TerraformingMarsCatalog catalog) {
        _catalog = catalog;
    }

    public async Task ExecuteAsync(BoardgameTrackerDbContext dbContext, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(dbContext);

        Game? game = await dbContext.Games.AsTracking()
            .SingleOrDefaultAsync(game => game.Key == TerraformingMarsGame.Key, cancellationToken);

        if (game == null)
            dbContext.Games.Add(new Game(TerraformingMarsGame.Key, TerraformingMarsGame.Name, TerraformingMarsGame.BadgeText, TerraformingMarsGame.MinPlayers, TerraformingMarsGame.MaxPlayers));
        else
            game.SetMetadata(TerraformingMarsGame.Name, TerraformingMarsGame.BadgeText, TerraformingMarsGame.MinPlayers, TerraformingMarsGame.MaxPlayers);

        TerraformingMarsPlanId[] storedPlans = await dbContext.Set<TerraformingMarsPlan>()
            .Select(plan => plan.Id).ToArrayAsync(cancellationToken);
        TerraformingMarsCorporationId[] storedCorporations = await dbContext.Set<TerraformingMarsCorporation>()
            .Select(corporation => corporation.Id).ToArrayAsync(cancellationToken);

        dbContext.AddRange(_catalog.PlanIds.Except(storedPlans).Select(TerraformingMarsPlan.CreateBuiltIn));
        dbContext.AddRange(_catalog.CorporationIds.Except(storedCorporations).Select(TerraformingMarsCorporation.CreateBuiltIn));
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
