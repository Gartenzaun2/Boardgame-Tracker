using System.Collections.ObjectModel;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Result;

public sealed class ManualResultPlayerViewModel(Guid id, string name) : ManualParticipantViewModel(id, name) {
    public int? Points { get; init; }
    public int? Placement { get; init; }
    public bool FullPlacements { get; init; }
    public bool HasPoints => Points.HasValue;
    public string PointsText => Points is int value ? string.Format(AppResources.PointsFormat, value) : string.Empty;
    public string PlacementText => FullPlacements && Placement.HasValue ? Placement + "." : string.Empty;
    public bool IsWinner => !FullPlacements && Placement == 1;
    public bool HasPlacement => !string.IsNullOrEmpty(PlacementText);
}
public partial class ManualResultViewModel : ObservableObject {
    private readonly ManualScoringQuery _scoringQuery;
    private readonly ILogger<ManualResultViewModel> _logger;

    public ManualResultViewModel(ManualScoringQuery scoringQuery, ILogger<ManualResultViewModel> logger) {
        _scoringQuery = scoringQuery;
        _logger = logger;
    }

    [ObservableProperty]
    public partial bool CanCorrect { get; private set; }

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
        try {
            ManualScoringData data = await _scoringQuery.GetAsync(id, token) ?? throw new InvalidOperationException("Manual result not found.");
            if (data.Session.Status != GameSessionStatus.Completed)
                throw new InvalidOperationException("The session is not completed.");
            GameName = data.Session.Game.Name;
            BadgeText = data.Session.Game.BadgeText;
            GroupName = data.Session.Group.Name;
            TimeSpan duration = data.Session.Timing.GetNetDuration(DateTimeOffset.UtcNow);
            string elapsed = GameSessionDurationText.Format(duration);
            Metadata = data.Session.Timing.StartedAt.ToLocalTime().ToString("g") + " · " + elapsed;
            Order = new(data.Session.Players.Select(player => (player.Order, player.Player.Name)));
            AdministrationText = GameSessionDurationText.Administration(data.Session.Timing.AdministrationDuration);
            CooperativeResultText = data.CooperativeWon is bool won ? won ? AppResources.ManualTogetherWon : AppResources.ManualTogetherLost : string.Empty;
            SharedPointsText = data.SharedPoints is int points ? AppResources.ManualSharedPointsLabel + ": " + points : string.Empty;
            bool hasFullPlacements = data.Session.ScoringRules.ResultMode == ManualResultMode.Placements;
            try {
                ManualHistoricalResult form = ManualHistoricalResult.FromValues(data.Values, data.Session.ScoringRules, data.CooperativeWon, data.SharedPoints);
                CanCorrect = form.CanCorrect;
                hasFullPlacements = form.Placements == ManualHistoricalPlacements.Full;
            } catch (ArgumentException exception) {
                _logger.LogWarning(exception, "Historical ManualGames result cannot be corrected because its recorded form is incomplete.");
            }
            Players.Clear();
            foreach (var value in data.Values.OrderBy(player => player.Placement ?? int.MaxValue)
                .ThenBy(player => data.Session.Players.Single(participant => participant.PlayerId == player.PlayerId).Order)) {
                GameSessionPlayer player = data.Session.Players.Single(player => player.PlayerId == value.PlayerId);
                Players.Add(new(player.PlayerId, player.Player.Name) { Color = player.ColorSnapshot?.Color, Points = value.Points, Placement = value.Placement, FullPlacements = hasFullPlacements });
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load manual result.");
            ErrorMessage = AppResources.ScoringLoadFailed;
        } finally {
            IsBusy = false;
        }
    }
}
