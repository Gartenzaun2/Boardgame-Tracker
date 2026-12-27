using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.TerraformingMars;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Application.Persistence;

namespace BoardgameTracker.Application.Games.TerraformingMars.Persistence;

/// <summary>
/// Synchronizes fixed game metadata and supplies missing material keys.
/// </summary>
public sealed class TerraformingMarsReferenceDataSeeder(TerraformingMarsCatalog catalog) : IDatabaseInitializationStep {
    public async Task ExecuteAsync(
        BoardgameTrackerDbContext dbContext,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(dbContext);

        Game? game = await dbContext.Games.AsTracking()
            .SingleOrDefaultAsync(game => game.Key == TerraformingMarsGame.Key, cancellationToken);

        if (game is null)
            dbContext.Games.Add(new Game(TerraformingMarsGame.Key, TerraformingMarsGame.Name, TerraformingMarsGame.BadgeText, TerraformingMarsGame.MinPlayers, TerraformingMarsGame.MaxPlayers));
        else
            game.SetMetadata(TerraformingMarsGame.Name, TerraformingMarsGame.BadgeText, TerraformingMarsGame.MinPlayers, TerraformingMarsGame.MaxPlayers);

        TerraformingMarsMaterial[] stored = await dbContext.Set<TerraformingMarsMaterial>().Where(material => material.UserName == null).ToArrayAsync(cancellationToken);
        foreach (var key in catalog.Keys.Except(stored.Select(material => (material.Kind, material.Id))))
            dbContext.Add(new TerraformingMarsMaterial(key.Kind, key.Id));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
