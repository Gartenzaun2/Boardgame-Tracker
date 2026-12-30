using System.Collections.ObjectModel;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Result;

public sealed class ManualResultPlayerViewModel(GameSessionPlayer sessionPlayer) : GameSessionPlayerViewModel(sessionPlayer) {
    public int? Points => SessionPlayer.Points;
    public int? Placement => SessionPlayer.Placement;
    public bool FullPlacements { get; init; }
    public bool HasPoints => Points.HasValue;
    public string PointsText => Points is int value ? string.Format(AppResources.PointsFormat, value) : string.Empty;
    public string PlacementText => FullPlacements && Placement.HasValue ? Placement + "." : string.Empty;
    public bool IsWinner => !FullPlacements && Placement == 1;
    public bool HasPlacement => !string.IsNullOrEmpty(PlacementText);
}

/// <summary>Presents the recorded result form independently of later configuration changes.</summary>
public partial class ManualResultViewModel : ObservableObject {
    private readonly ManualSessionQuery _scoringQuery;
    private readonly ILogger<ManualResultViewModel> _logger;

    public ManualResultViewModel(ManualSessionQuery scoringQuery, ILogger<ManualResultViewModel> logger) {
        _scoringQuery = scoringQuery;
        _logger = logger;
    }

    [ObservableProperty]
    public partial bool CanCorrect { get; private set; }

    [ObservableProperty]
    public partial bool CanOpenEditor { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCooperativeResult))]
    public partial string CooperativeResultText { get; private set; } = string.Empty;

    public bool HasCooperativeResult => !string.IsNullOrEmpty(CooperativeResultText);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSharedPoints))]
    public partial string SharedPointsText { get; private set; } = string.Empty;

    public bool HasSharedPoints => !string.IsNullOrEmpty(SharedPointsText);

    public ObservableCollection<ManualResultPlayerViewModel> Players { get; } = [];
    [ObservableProperty]
    public partial string GameName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string BadgeText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Metadata { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial StartingOrder Order { get; private set; } = new([]);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAdministration))]
    public partial string AdministrationText { get; private set; } = string.Empty;
    public bool HasAdministration => AdministrationText.Length > 0;

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    public async Task LoadAsync(Guid id, CancellationToken token = default) {
        if (IsBusy)
            return;
        IsBusy = true;
        ErrorMessage = null;
        CanCorrect = false;
        CanOpenEditor = false;
        try {
            ManualGameSession manualSession = await _scoringQuery.GetAsync(id, token) ?? throw new InvalidOperationException("Manual result not found.");
            if (manualSession.GameSession.Status != GameSessionStatus.Completed)
                throw new InvalidOperationException("The session is not completed.");
            GameName = manualSession.GameSession.Game.Name;
            BadgeText = manualSession.GameSession.Game.BadgeText;
            GroupName = manualSession.GameSession.Group.Name;
            GameSessionTiming timing = manualSession.GameSession.GetTiming();
            TimeSpan duration = timing.GetNetDuration(DateTimeOffset.UtcNow);
            string elapsed = GameSessionDurationText.Format(duration);
            Metadata = timing.StartedAt.ToLocalTime().ToString("g") + " · " + elapsed;
            Order = new(manualSession.OrderedSessionPlayers().Select(sessionPlayer => (sessionPlayer.Order, sessionPlayer.Player.Name)));
            AdministrationText = GameSessionDurationText.Administration(timing.AdministrationDuration);
            CooperativeResultText = manualSession.CooperativeWon switch {
                true => AppResources.ManualTogetherWon,
                false => AppResources.ManualTogetherLost,
                null => string.Empty
            };
            SharedPointsText = manualSession.SharedPoints is int points ? AppResources.ManualSharedPointsLabel + ": " + points : string.Empty;
            bool hasFullPlacements = manualSession.ScoringRulesSnapshot.ResultMode == ManualResultMode.Placements;
            try {
                ManualHistoricalResult form = ManualHistoricalResult.FromValues(manualSession.GetScoreInputs(), manualSession.ScoringRulesSnapshot, manualSession.CooperativeWon, manualSession.SharedPoints);
                CanCorrect = form.CanCorrect;
                CanOpenEditor = true;
                hasFullPlacements = form.Placements == ManualHistoricalPlacements.Full;
            } catch (ArgumentException exception) {
                _logger.LogWarning(exception, "Historical ManualGames result cannot be corrected because its recorded form is incomplete.");
            }
            Players.Clear();
            foreach (GameSessionPlayer sessionPlayer in manualSession.OrderedSessionPlayers().OrderBy(sessionPlayer => sessionPlayer.Placement ?? int.MaxValue))
                Players.Add(new(sessionPlayer) { FullPlacements = hasFullPlacements });
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load manual result.");
            ErrorMessage = AppResources.ScoringLoadFailed;
        } finally {
            IsBusy = false;
        }
    }
}
