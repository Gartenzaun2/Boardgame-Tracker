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
        GroupName = gameSession.Session.Group.Name;
        GameSessionTiming timing = gameSession.Session.GetTiming();
        TimeSpan duration = timing.GetNetDuration(DateTimeOffset.UtcNow);
        DurationText = timing.StartedAt.ToLocalTime().ToString("g") + " · " + GameSessionDurationText.Format(duration);
        Order = new(gameSession.Players.Select(player => (player.SessionPlayer.Order, player.SessionPlayer.Player.Name)));
        TimeBreakdown = CreateTimeBreakdown(duration, timing.AdministrationDuration);
        Players.Clear();

        foreach (ArkNovaGameSessionPlayer player in gameSession.Players
                     .OrderBy(participant => participant.SessionPlayer.Placement ?? int.MaxValue)
                     .ThenBy(participant => participant.SessionPlayer.Order).ThenBy(participant => participant.SessionPlayer.Player.Name, StringComparer.CurrentCulture)) {
            ArkNovaSpecialCardData[] cards = gameSession.GetSpecialCardsForPlayer(player.PlayerId);
            string zooPlanName = gameSession.ZooPlanNamesByNumber[player.SelectedZooPlanNumber];
            Players.Add(new ArkNovaResultPlayerViewModel(player, cards, mode, zooPlanName));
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
    public ArkNovaResultPlayerViewModel(ArkNovaGameSessionPlayer player, IReadOnlyList<ArkNovaSpecialCardData> cards, ArkNovaScoringDisplayMode mode, string zooPlanName) {
        Placement = player.SessionPlayer.Placement ?? 0;
        Name = player.SessionPlayer.Player.Name;
        ColorText = PlayerColorPresentation.GetName(player.SessionPlayer.Color!.Value);
        Tint = PlayerColorPresentation.GetBackground(player.SessionPlayer.Color!.Value);
        PlayerTextColor = PlayerColorPresentation.GetText(player.SessionPlayer.Color!.Value);
        ZooPlanText = string.Format(AppResources.ZooPlanNameFormat, ArkNovaZooPlanPresentation.GetLabel(player.SelectedZooPlanNumber), zooPlanName);
        RawValuesText = string.Format(AppResources.RawScoreFormat, player.Attractiveness, player.Conservation);
        if (player.Reputation is int reputation)
            RawValuesText += " · " + string.Format(AppResources.ResultReputationFormat, reputation);
        if (player.Attractiveness is int attractiveness && player.Conservation is int conservation) {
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
