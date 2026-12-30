using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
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
    private readonly ArkNovaSessionQuery _sessionQuery;
    private readonly IArkNovaSettingsStore _settingsStore;

    public ArkNovaResultViewModel(ArkNovaSessionQuery sessionQuery, IArkNovaSettingsStore settingsStore) {
        _sessionQuery = sessionQuery;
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
    public partial SessionTimeBreakdown? TimeBreakdown { get; private set; }

    public async Task LoadAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        ArkNovaGameSessionResultData gameSession = await _sessionQuery.GetResultAsync(gameSessionId, cancellationToken)
            ?? throw new InvalidOperationException("The completed Ark Nova GameSession does not exist.");
        ArkNovaScoringDisplayMode mode = _settingsStore.Get().ScoringDisplayMode;
        GroupName = gameSession.GameSession.Group.Name;
        GameSessionTiming timing = gameSession.GameSession.GetTiming();
        TimeSpan duration = timing.GetNetDuration(DateTimeOffset.UtcNow);
        DurationText = timing.StartedAt.ToLocalTime().ToString("g") + " · " + GameSessionDurationText.Format(duration);
        Order = new(gameSession.Players.Select(anSessionPlayer => (anSessionPlayer.SessionPlayer.Order, anSessionPlayer.SessionPlayer.Player.Name)));
        TimeBreakdown = CreateTimeBreakdown(duration, timing.AdministrationDuration);
        Players.Clear();

        foreach (ArkNovaGameSessionPlayer anSessionPlayer in gameSession.Players
                     .OrderBy(anSessionPlayer => anSessionPlayer.SessionPlayer.Placement ?? int.MaxValue)
                     .ThenBy(anSessionPlayer => anSessionPlayer.SessionPlayer.Order).ThenBy(anSessionPlayer => anSessionPlayer.SessionPlayer.Player.Name, StringComparer.CurrentCulture)) {
            ArkNovaSpecialCardData[] cards = gameSession.GetSpecialCardsForPlayer(anSessionPlayer.PlayerId);
            string zooPlanName = gameSession.ZooPlanNamesByNumber[anSessionPlayer.SelectedZooPlanNumber];
            Players.Add(new ArkNovaResultPlayerViewModel(anSessionPlayer, cards, mode, zooPlanName));
        }
    }

    internal static SessionTimeBreakdown? CreateTimeBreakdown(TimeSpan duration, TimeSpan? administrationDuration) {
        if (administrationDuration is not TimeSpan administration)
            return null;

        List<SessionTimeSection> sections = [];
        if (administration > TimeSpan.Zero)
            sections.Add(new(AppResources.AdministrationTime, administration, "TextSecondary"));
        sections.Add(new(AppResources.PlayTime, duration - administration));
        string heading = string.Format(AppResources.HeaderDurationFormat, GameSessionDurationText.FormatExpanded(duration));
        return new(heading, sections);
    }
}

public sealed class ArkNovaResultPlayerViewModel {
    public ArkNovaResultPlayerViewModel(ArkNovaGameSessionPlayer arkNovaSessionPlayer, IReadOnlyList<ArkNovaSpecialCardData> cards, ArkNovaScoringDisplayMode mode, string zooPlanName) {
        Placement = arkNovaSessionPlayer.SessionPlayer.Placement ?? 0;
        Name = arkNovaSessionPlayer.SessionPlayer.Player.Name;
        ColorText = PlayerColorPresentation.GetName(arkNovaSessionPlayer.SessionPlayer.Color!.Value);
        Tint = PlayerColorPresentation.GetBackground(arkNovaSessionPlayer.SessionPlayer.Color!.Value);
        PlayerTextColor = PlayerColorPresentation.GetText(arkNovaSessionPlayer.SessionPlayer.Color!.Value);
        ZooPlanText = string.Format(AppResources.ZooPlanNameFormat, ArkNovaZooPlanPresentation.GetLabel(arkNovaSessionPlayer.SelectedZooPlanNumber), zooPlanName);
        RawValuesText = string.Format(AppResources.RawScoreFormat, arkNovaSessionPlayer.Attractiveness, arkNovaSessionPlayer.Conservation);
        if (arkNovaSessionPlayer.Reputation is int reputation)
            RawValuesText += " · " + string.Format(AppResources.ResultReputationFormat, reputation);
        if (arkNovaSessionPlayer.Attractiveness is int attractiveness && arkNovaSessionPlayer.Conservation is int conservation) {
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
    public string RawValuesText { get; }
    public int Score { get; }
    public string ScoreText => string.Format(AppResources.PointsFormat, Score);
    public IReadOnlyList<ArkNovaSpecialCardData> Cards { get; }
}
