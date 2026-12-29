using System.Globalization;
using System.Text.Json;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Settings;
using BoardgameTracker.Core.Games.ArkNova;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ArkNova.Content;

/// <summary>Resolves physical game names from user content and the shipped catalog.</summary>
public sealed class ArkNovaContent(GameContentLanguagePreference preference, ArkNovaContentCatalog catalog) {
    public GameContentLanguages Languages => catalog.Languages;

    public string ResolveName(string resourceType, string objectId, string? userName = null)
        => catalog.ResolveName(resourceType, objectId, userName, preference.Get(Languages),
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    public async Task<IReadOnlyList<ArkNovaSpecialCardData>> ReadCardCatalogAsync(BoardgameTrackerDbContext db, bool includeArchived, CancellationToken cancellationToken) {
        ArkNovaSpecialCard[] cards = await db.ArkNovaSpecialCards.Where(card => includeArchived || !card.IsArchived)
            .ToArrayAsync(cancellationToken);
        Dictionary<string, string> namesByObjectId = await ReadUserNamesAsync(db, ArkNovaUserContent.SpecialCard, cancellationToken);
        return cards.Select(card => new ArkNovaSpecialCardData(card,
                ResolveName(ArkNovaUserContent.SpecialCard, card.Id.ToString(), namesByObjectId.GetValueOrDefault(card.Id.ToString()))))
            .OrderBy(card => card.Name, StringComparer.CurrentCulture).ThenBy(card => card.Card.Id).ToArray();
    }

    public async Task<IReadOnlyDictionary<int, string>> ReadZooPlanNamesAsync(BoardgameTrackerDbContext db, CancellationToken cancellationToken) {
        Dictionary<string, string> namesByObjectId = await ReadUserNamesAsync(db, ArkNovaUserContent.ZooPlan, cancellationToken);
        return Enumerable.Range(1, 17).ToDictionary(number => number, number =>
            ResolveName(ArkNovaUserContent.ZooPlan, number.ToString(CultureInfo.InvariantCulture),
                namesByObjectId.GetValueOrDefault(number.ToString(CultureInfo.InvariantCulture))));
    }

    private static Task<Dictionary<string, string>> ReadUserNamesAsync(BoardgameTrackerDbContext db, string resourceType, CancellationToken cancellationToken)
        => db.ArkNovaUserContent.Where(content => content.ResourceType == resourceType)
            .ToDictionaryAsync(content => content.ObjectId, content => content.Name, cancellationToken);
}

public sealed class ArkNovaContentCatalog : GameContentCatalog {
    public static ArkNovaContentCatalog LoadBuiltIn() {
        using Stream stream = typeof(ArkNovaContentCatalog).Assembly.GetManifestResourceStream(
            "BoardgameTracker.Application.Games.ArkNova.Content.content.json")
            ?? throw new InvalidDataException("The Ark Nova content file is missing.");
        return new(stream);
    }

    public ArkNovaContentCatalog(Stream stream) : this(JsonDocument.Parse(stream)) { }

    private ArkNovaContentCatalog(JsonDocument document) : base(ArkNovaGame.Key, document) {
        using (document) {
            ReadNames(document.RootElement.GetProperty("specialCards"), ArkNovaUserContent.SpecialCard);
            ReadNames(document.RootElement.GetProperty("zooPlans"), ArkNovaUserContent.ZooPlan);
        }
    }
}
