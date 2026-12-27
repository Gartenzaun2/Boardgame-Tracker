using System.Collections.ObjectModel;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.App.Resources.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ArkNova.Features.SpecialCards;

/// <summary>Refreshes the card catalog until the loaded archive filter matches the latest selection.</summary>
public partial class ArkNovaSpecialCardsViewModel : ObservableObject {
    private readonly ArkNovaSpecialCardQuery _specialCardQuery;
    private readonly ILogger<ArkNovaSpecialCardsViewModel> _logger;

    public ArkNovaSpecialCardsViewModel(ArkNovaSpecialCardQuery specialCardQuery, ILogger<ArkNovaSpecialCardsViewModel> logger) {
        _specialCardQuery = specialCardQuery;
        _logger = logger;
    }

    public ObservableCollection<ArkNovaSpecialCardListItem> Cards { get; } = [];
    [ObservableProperty]
    public partial bool ShowArchived { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    partial void OnShowArchivedChanged(bool value)
        => _ = LoadAsync();

    public async Task LoadAsync() {
        if (IsBusy)
            return;
        try {
            IsBusy = true;
            ErrorMessage = null;
            bool showArchived;
            do {
                showArchived = ShowArchived;
                IReadOnlyList<ArkNovaSpecialCardData> cards;
                try {
                    cards = await _specialCardQuery.ListAsync(showArchived);
                } catch (Exception) when (showArchived != ShowArchived) {
                    // A read for an obsolete filter cannot supply the currently requested list.
                    continue;
                }

                if (showArchived != ShowArchived)
                    continue;

                Cards.Clear();
                foreach (ArkNovaSpecialCardData card in cards)
                    Cards.Add(new(card));
            } while (showArchived != ShowArchived);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load special cards.");
            ErrorMessage = AppResources.SpecialCardOperationFailed;
        } finally {
            IsBusy = false;
        }
    }
}

public sealed record ArkNovaSpecialCardListItem(ArkNovaSpecialCardData Card) {
    public bool IsArchived => Card.Card.IsArchived;
}
