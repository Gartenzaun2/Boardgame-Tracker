using BoardgameTracker.Application.Games.TerraformingMars.Content;
using System.Collections.ObjectModel;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Result;

/// <summary>Presents the recorded result form independently of later configuration changes.</summary>
public partial class TerraformingMarsResultViewModel : ObservableObject {
    private readonly TerraformingMarsContent _content;
    private readonly TerraformingMarsSessionQuery _sessionQuery;
    private readonly ILogger<TerraformingMarsResultViewModel> _logger;

    public TerraformingMarsResultViewModel(TerraformingMarsContent content, TerraformingMarsSessionQuery sessionQuery, ILogger<TerraformingMarsResultViewModel> logger) {
        _content = content;
        _sessionQuery = sessionQuery;
        _logger = logger;
    }

    [ObservableProperty]
    public partial bool CanCorrect { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPlan))]
    public partial string? Plan { get; private set; }
    public bool HasPlan => Plan != null;
    public ObservableCollection<TerraformingMarsTimeRow> Times { get; } = [];

    public ObservableCollection<TerraformingMarsResultPlayerViewModel> Players { get; } = [];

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

    public async Task LoadAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        if (IsBusy)
            return;
        IsBusy = true;
        ErrorMessage = null;
        CanCorrect = false;
        try {
            TerraformingMarsGameSession data = await _sessionQuery.GetAsync(gameSessionId, cancellationToken) ?? throw new InvalidOperationException("Terraforming Mars result not found.");
            if (data.Session.Status != GameSessionStatus.Completed)
                throw new InvalidOperationException("The session is not completed.");
            GameName = data.Session.Game.Name;
            BadgeText = data.Session.Game.BadgeText;
            GroupName = data.Session.Group.Name;
            GameSessionTiming timing = data.Session.GetTiming();
            TimeSpan duration = timing.GetNetDuration(DateTimeOffset.UtcNow);
            string elapsed = GameSessionDurationText.Format(duration);
            Metadata = timing.StartedAt.ToLocalTime().ToString("g") + " · " + elapsed;
            Order = new(data.Session.Players.OrderBy(player => player.Order).Select(player => (player.Order, player.Player.Name)));
            Plan = data.Plan == null ? null : _content.Name(data.Plan);
            LoadTimes(data);
            Players.Clear();
            foreach (GameSessionPlayer player in data.Session.Players.OrderBy(player => player.Placement).ThenBy(player => player.Order))
                Players.Add(new(player.PlayerId, player.Player.Name) {
                    Color = player.ColorSnapshot?.Color,
                    Points = player.TerraformingMars?.Points,
                    Placement = player.Placement,
                    Corporation = player.TerraformingMars?.Corporation is { } item ? new(item.Id, _content.Name(item)) : null
                });

            CanCorrect = true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load Terraforming Mars result.");
            ErrorMessage = AppResources.ScoringLoadFailed;
        } finally {
            IsBusy = false;
        }
    }

    private void LoadTimes(TerraformingMarsGameSession data) {
        Times.Clear();
        TimeSpan? administration = data.Session.AdministrationDuration;
        AdministrationText = data.Generations.Count == 0 ? GameSessionDurationText.Administration(administration) : string.Empty;
        if (data.Generations.Count == 0)
            return;

        List<(string Title, TimeSpan Duration)> intervals = [];
        if (administration is TimeSpan known && known > TimeSpan.Zero)
            intervals.Add((AppResources.MarsAdministration, known));
        foreach (TerraformingMarsGeneration segment in data.Generations.OrderBy(segment => segment.Number))
            intervals.Add(($"G{segment.Number}", segment.Duration));

        double longest = intervals.Max(interval => interval.Duration.Ticks);
        foreach ((string title, TimeSpan duration) in intervals)
            Times.Add(new(title, GameSessionDurationText.Format(duration), longest == 0 ? 0 : duration.Ticks / longest));
    }
}

public sealed record TerraformingMarsTimeRow(string Title, string Duration, double Fraction);
