using System.Globalization;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Settings;
using BoardgameTracker.Core.Games.TerraformingMars;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.TerraformingMars.Content;

/// <summary>Reads selectable material separately from historical name resolution.</summary>
public sealed class TerraformingMarsContent(IDbContextFactory<BoardgameTrackerDbContext> factory,
    TerraformingMarsCatalog catalog, GameContentLanguagePreference language, ITerraformingMarsSettings settings) {
    public string Name(TerraformingMarsMaterial material)
        => catalog.ResolveName(material.Kind.ToString(), material.Id, material.UserName, language.Get(catalog.Languages),
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    public async Task<TerraformingMarsMaterial[]> LoadAsync(CancellationToken token = default) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(token);
        return await db.Set<TerraformingMarsMaterial>().ToArrayAsync(token);
    }

    public bool IsSelectable(TerraformingMarsMaterial material)
        => !material.IsArchived && (material.UserName != null || catalog.Keys.Contains((material.Kind, material.Id)))
            && (material.Kind != TerraformingMarsMaterialKind.Plan || settings.IsActive(material.Id));

    public async Task SaveAsync(TerraformingMarsMaterialKind kind, string? id, string name, bool archived, CancellationToken token = default) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(token);
        if (id is null)
            db.Add(new TerraformingMarsMaterial(kind, Guid.NewGuid(), name));
        else {
            TerraformingMarsMaterial material = await db.Set<TerraformingMarsMaterial>().AsTracking()
                .SingleAsync(item => item.Kind == kind && item.Id == id, token);
            material.Edit(name, archived);
        }
        await db.SaveChangesAsync(token);
    }
}
