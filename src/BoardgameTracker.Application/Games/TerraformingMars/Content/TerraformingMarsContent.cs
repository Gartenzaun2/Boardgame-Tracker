using System.Globalization;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Settings;
using BoardgameTracker.Core.Games.TerraformingMars;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.TerraformingMars.Content;

/// <summary>Reads selectable material separately from historical name resolution.</summary>
public sealed class TerraformingMarsContent {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly TerraformingMarsCatalog _catalog;
    private readonly GameContentLanguagePreference _languagePreference;
    private readonly ITerraformingMarsSettings _settings;

    public TerraformingMarsContent(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, TerraformingMarsCatalog catalog, GameContentLanguagePreference languagePreference, ITerraformingMarsSettings settings) {
        _contextFactory = contextFactory;
        _catalog = catalog;
        _languagePreference = languagePreference;
        _settings = settings;
    }

    public string Name(TerraformingMarsMaterial material)
        => _catalog.ResolveName(material.Kind.ToString(), material.Id, material.UserName, _languagePreference.Get(_catalog.Languages),
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    public async Task<TerraformingMarsMaterial[]> LoadAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Set<TerraformingMarsMaterial>().ToArrayAsync(cancellationToken);
    }

    public bool IsSelectable(TerraformingMarsMaterial material)
        => !material.IsArchived && (material.UserName != null || _catalog.Keys.Contains((material.Kind, material.Id)))
            && (material.Kind != TerraformingMarsMaterialKind.Plan || _settings.IsActive(material.Id));

    public async Task SaveAsync(TerraformingMarsMaterialKind kind, string? materialId, string name, bool archived, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        if (materialId == null)
            db.Add(new TerraformingMarsMaterial(kind, Guid.NewGuid(), name));
        else {
            TerraformingMarsMaterial material = await db.Set<TerraformingMarsMaterial>().AsTracking()
                .SingleAsync(item => item.Kind == kind && item.Id == materialId, cancellationToken);
            material.Edit(name, archived);
        }
        await db.SaveChangesAsync(cancellationToken);
    }
}
