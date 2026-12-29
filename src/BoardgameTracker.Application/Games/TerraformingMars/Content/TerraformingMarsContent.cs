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

    public string Name(TerraformingMarsPlan plan)
        => ResolveName("Plan", plan.Id.Value, plan.UserName);

    public string Name(TerraformingMarsCorporation corporation)
        => ResolveName("Corporation", corporation.Id.Value, corporation.UserName);

    private string ResolveName(string type, string id, string? userName)
        => _catalog.ResolveName(type, id, userName, _languagePreference.Get(_catalog.Languages),
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    public bool IsSelectable(TerraformingMarsPlan plan)
        => !plan.IsArchived && (plan.Id.IsUserDefined || _catalog.PlanIds.Contains(plan.Id)) && _settings.IsActive(plan.Id);

    public bool IsSelectable(TerraformingMarsCorporation corporation)
        => !corporation.IsArchived && (corporation.Id.IsUserDefined || _catalog.CorporationIds.Contains(corporation.Id));

    public async Task<TerraformingMarsPlan[]> LoadPlansAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Set<TerraformingMarsPlan>().ToArrayAsync(cancellationToken);
    }

    public async Task<TerraformingMarsCorporation[]> LoadCorporationsAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Set<TerraformingMarsCorporation>().ToArrayAsync(cancellationToken);
    }

    public async Task SavePlanAsync(TerraformingMarsPlanId? planId, string name, bool archived, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        if (planId == null) {
            db.Add(TerraformingMarsPlan.CreateUserDefined(name));
        } else {
            TerraformingMarsPlan plan = await db.Set<TerraformingMarsPlan>().AsTracking()
                .SingleAsync(item => item.Id == planId.Value, cancellationToken);
            plan.Edit(name, archived);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveCorporationAsync(TerraformingMarsCorporationId? corporationId, string name, bool archived, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        if (corporationId == null) {
            db.Add(TerraformingMarsCorporation.CreateUserDefined(name));
        } else {
            TerraformingMarsCorporation corporation = await db.Set<TerraformingMarsCorporation>().AsTracking()
                .SingleAsync(item => item.Id == corporationId.Value, cancellationToken);
            corporation.Edit(name, archived);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
