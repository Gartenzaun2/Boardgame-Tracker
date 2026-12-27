using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Application.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ArkNova.SpecialCards;

/// <summary>Resolves card names in the current language, including user overrides.</summary>
public sealed class ArkNovaSpecialCardQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly ArkNovaContent _content;

    public ArkNovaSpecialCardQuery(IDbContextFactory<BoardgameTrackerDbContext> factory, ArkNovaContent content) {
        _contextFactory = factory;
        _content = content;
    }

    public async Task<IReadOnlyList<ArkNovaSpecialCardData>> ListAsync(bool includeArchived = false, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await _content.ReadCardCatalogAsync(db, includeArchived, cancellationToken);
    }
}
