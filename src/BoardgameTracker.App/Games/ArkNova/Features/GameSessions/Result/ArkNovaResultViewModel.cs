using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.App.Presentation.PlayerColors;
using System.Collections.ObjectModel;
using BoardgameTracker.App.Games.ArkNova;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Application.Games.ArkNova.Settings;
using BoardgameTracker.Core.Games.ArkNova;
using CommunityToolkit.Mvvm.ComponentModel;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Result;

/// <summary>Presents saved placements alongside the historical start order and current player names.</summary>
public partial class ArkNovaResultViewModel : ObservableObject {
    private readonly ArkNovaGameSessionResultQuery _resultQuery;
    private readonly IArkNovaSettingsStore _settingsStore;

    public ArkNovaResultViewModel(ArkNovaGameSessionResultQuery resultQuery, IArkNovaSettingsStore settingsStore) {
        _resultQuery = resultQuery;
        _settingsStore = settingsStore;
    }

    public ObservableCollection<ArkNovaResultPlayerViewModel> Players { get; } = [];
    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string DurationText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial StartingOrder Order { get; private set; } = new([]);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAdministration))]
    public partial string AdministrationText { get; private set; } = string.Empty;
    public bool HasAdministration => AdministrationText.Length > 0;

    public async Task LoadAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        ArkNovaGameSessionResultData gameSession = await _resultQuery.LoadGameSessionResultAsync(gameSessionId, cancellationToken)
            ?? throw new InvalidOperationException("The completed Ark Nova GameSession does not exist.");
        ArkNovaScoringDisplayMode mode = _settingsStore.Get().ScoringDisplayMode;
        GroupName = gameSession.Session.Group.Name;
        DurationText = gameSession.Session.GetTiming().StartedAt.ToLocalTime().ToString("g") + " · "
            + GameSessionDurationText.Format(gameSession.Session.GetTiming().GetNetDuration(DateTimeOffset.UtcNow));
        Order = new(gameSession.Session.Players.Select(player => (player.Order, player.Player.Name)));
        AdministrationText = GameSessionDurationText.Administration(gameSession.Session.GetTiming().AdministrationDuration);
        Players.Clear();

        foreach (GameSessionPlayer player in gameSession.Session.Players
                     .OrderBy(x => x.Placement ?? int.MaxValue)
                     .ThenBy(x => x.Order).ThenBy(x => x.Player.Name, StringComparer.CurrentCulture)) {
            ArkNovaSpecialCardData[] cards = gameSession.SpecialCards
                .Where(x => x.PlayerId == player.PlayerId)
                .Select(x => gameSession.CardCatalog.Single(c => c.Card.Id == x.SpecialCardId))
                .ToArray();
            Players.Add(new ArkNovaResultPlayerViewModel(player, cards, mode));
        }
    }
}

public sealed class ArkNovaResultPlayerViewModel {
    public ArkNovaResultPlayerViewModel(GameSessionPlayer player, IReadOnlyList<ArkNovaSpecialCardData> cards, ArkNovaScoringDisplayMode mode) {
        Placement = player.Placement ?? 0;
        Name = player.Player.Name;
        ColorText = PlayerColorPresentation.GetName(player.ColorSnapshot!.Color);
        Tint = PlayerColorPresentation.GetBackground(player.ColorSnapshot!.Color);
        PlayerTextColor = PlayerColorPresentation.GetText(player.ColorSnapshot!.Color);
        ZooPlanText = string.Format(AppResources.ZooPlanFormat, ArkNovaZooPlanPresentation.GetLabel(player.ArkNova!.SelectedZooPlanNumber));
        RawValuesText = string.Format(AppResources.RawScoreFormat, player.ArkNova!.Attractiveness, player.ArkNova!.Conservation)
            + " · " + (player.ArkNova!.Reputation is int reputation
                ? string.Format(AppResources.ResultReputationFormat, reputation)
                : AppResources.ResultReputationNotCaptured);
        if (player.ArkNova!.Attractiveness is int attractiveness && player.ArkNova!.Conservation is int conservation) {
            if (mode == ArkNovaScoringDisplayMode.Old)
                Score = ArkNovaScoringRules.CalculateOldScore(attractiveness, conservation);
            else
                Score = ArkNovaScoringRules.CalculateNewScore(attractiveness, conservation);
        } else
            Score = 0;
        Cards = cards;
    }

    public int Placement { get; }
    public string PlacementText => $"{Placement}.";
    public string Name { get; }
    public string ColorText { get; }
    public Microsoft.Maui.Graphics.Color Tint { get; }
    public Microsoft.Maui.Graphics.Color PlayerTextColor { get; }
    public string ZooPlanText { get; }
    public string DetailsText => $"{ZooPlanText} · {RawValuesText}";
    public string RawValuesText { get; }
    public int Score { get; }
    public string ScoreText => string.Format(AppResources.PointsFormat, Score);
    public IReadOnlyList<ArkNovaSpecialCardData> Cards { get; }
}
