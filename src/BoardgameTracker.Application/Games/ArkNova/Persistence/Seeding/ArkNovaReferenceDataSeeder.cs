using BoardgameTracker.Application.Games.ArkNova.GameSessions.Preparation;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ArkNova;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Application.Persistence;

namespace BoardgameTracker.Application.Games.ArkNova.Persistence.Seeding;

/// <summary>
/// Synchronizes fixed game metadata and supplies missing plans and editable starter cards.
/// </summary>
public sealed class ArkNovaReferenceDataSeeder(string name = ArkNovaGame.Name, string badgeText = ArkNovaGame.BadgeText) : IDatabaseInitializationStep
{
    public async Task ExecuteAsync(
        BoardgameTrackerDbContext dbContext,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        Game? game = await dbContext.Games.AsTracking()
            .SingleOrDefaultAsync(game => game.Key == ArkNovaGame.Key, cancellationToken);

        if (game is null)
            dbContext.Games.Add(new Game(ArkNovaGame.Key, name, badgeText, ArkNovaGame.MinPlayers, ArkNovaGame.MaxPlayers));
        else
            game.SetMetadata(name, badgeText, ArkNovaGame.MinPlayers, ArkNovaGame.MaxPlayers);

        HashSet<int> existingNumbers = await dbContext.ArkNovaZooPlans.Select(plan => plan.Number)
            .ToHashSetAsync(cancellationToken);
        foreach (ArkNovaZooPlanOption option in ArkNovaZooPlanCatalog.All)
        {
            if (!existingNumbers.Contains(option.Number))
                dbContext.ArkNovaZooPlans.Add(new ArkNovaZooPlan(option.Number));
        }

        // Symbols and archive state belong to the user after initial creation.
        HashSet<Guid> existingCards = await dbContext.ArkNovaSpecialCards.Select(c => c.Id).ToHashSetAsync(cancellationToken);
        foreach (ArkNovaSpecialCard card in ArkNovaSpecialCardDefaults.Create())
        {
            if (!existingCards.Contains(card.Id))
                dbContext.ArkNovaSpecialCards.Add(card);
        }
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
