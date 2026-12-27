using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Application.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ArkNova.SpecialCards;

/// <summary>Saves symbols and archive state together with any explicit user name override.</summary>
public sealed class ArkNovaSpecialCardUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly ArkNovaContent _content;

    public ArkNovaSpecialCardUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory, ArkNovaContent content) {
        _contextFactory = factory;
        _content = content;
    }

    public async Task<Guid> CreateAsync(string name, ArkNovaCardSymbol? symbol1, ArkNovaCardSymbol? symbol2,
        ArkNovaCardSymbol? symbol3, CancellationToken cancellationToken = default) {
        ArkNovaSpecialCard card = new(Guid.CreateVersion7(), symbol1, symbol2, symbol3);
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        db.ArkNovaSpecialCards.Add(card);
        db.ArkNovaUserContent.Add(new(ArkNovaUserContent.SpecialCard, card.Id.ToString(), name));
        await db.SaveChangesAsync(cancellationToken);
        return card.Id;
    }

    public async Task UpdateAsync(Guid specialCardId, string name, ArkNovaCardSymbol? symbol1, ArkNovaCardSymbol? symbol2,
        ArkNovaCardSymbol? symbol3, CancellationToken cancellationToken = default)
        => await UpdateCoreAsync(specialCardId, name, symbol1, symbol2, symbol3, null, cancellationToken);

    public async Task UpdateAsync(Guid specialCardId, string name, ArkNovaCardSymbol? symbol1, ArkNovaCardSymbol? symbol2,
        ArkNovaCardSymbol? symbol3, bool isArchived, CancellationToken cancellationToken = default)
        => await UpdateCoreAsync(specialCardId, name, symbol1, symbol2, symbol3, isArchived, cancellationToken);

    private async Task UpdateCoreAsync(Guid specialCardId, string name, ArkNovaCardSymbol? symbol1, ArkNovaCardSymbol? symbol2,
        ArkNovaCardSymbol? symbol3, bool? isArchived, CancellationToken cancellationToken) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        ArkNovaSpecialCard card = await GetAsync(db, specialCardId, cancellationToken);
        card.UpdateSymbols(symbol1, symbol2, symbol3);
        if (isArchived is bool archived)
            card.IsArchived = archived;
        string objectId = specialCardId.ToString();
        ArkNovaUserContent? user = await db.ArkNovaUserContent.AsTracking().SingleOrDefaultAsync(
            value => value.ResourceType == ArkNovaUserContent.SpecialCard && value.ObjectId == objectId, cancellationToken);
        // Saving symbols alone must not freeze a built-in name into user _content.
        if (!string.Equals(name.Trim(), _content.ResolveName(ArkNovaUserContent.SpecialCard, objectId, user?.Name), StringComparison.Ordinal)) {
            if (user is null)
                db.ArkNovaUserContent.Add(new(ArkNovaUserContent.SpecialCard, objectId, name));
            else
                user.Name = name;
        }
        // EF commits card metadata and its user content in one SaveChanges transaction.
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SetArchivedAsync(Guid specialCardId, bool archived, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        ArkNovaSpecialCard card = await GetAsync(db, specialCardId, cancellationToken);
        card.IsArchived = archived;
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task<ArkNovaSpecialCard> GetAsync(BoardgameTrackerDbContext db, Guid specialCardId, CancellationToken cancellationToken) {
        ArgumentOutOfRangeException.ThrowIfEqual(specialCardId, Guid.Empty);
        return await db.ArkNovaSpecialCards.AsTracking().SingleOrDefaultAsync(card => card.Id == specialCardId, cancellationToken)
            ?? throw new InvalidOperationException("The special card does not exist.");
    }
}
