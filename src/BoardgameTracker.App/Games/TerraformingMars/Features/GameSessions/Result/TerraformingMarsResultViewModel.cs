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
    public partial SessionTimeBreakdown? TimeBreakdown { get; private set; }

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
            TimeBreakdown = CreateTimeBreakdown(duration, timing.AdministrationDuration, data.Generations);
            Players.Clear();
            foreach (TerraformingMarsGameSessionPlayer player in data.Players.OrderBy(player => player.SessionPlayer.Placement).ThenBy(player => player.SessionPlayer.Order))
                Players.Add(new(player.PlayerId, player.SessionPlayer.Player.Name) {
                    Color = player.SessionPlayer.Color,
                    Points = player.SessionPlayer.Points,
                    Placement = player.SessionPlayer.Placement,
                    Corporation = player.Corporation is { } item ? new(item.Id, _content.Name(item)) : null
                });

            CanCorrect = true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load Terraforming Mars result.");
            ErrorMessage = AppResources.ScoringLoadFailed;
        } finally {
            IsBusy = false;
        }
    }

    internal static SessionTimeBreakdown? CreateTimeBreakdown(TimeSpan duration, TimeSpan? administrationDuration,
        IReadOnlyCollection<TerraformingMarsGeneration> generations) {
        List<SessionTimeSection> sections = [];
        if (administrationDuration is TimeSpan administration && administration > TimeSpan.Zero)
            sections.Add(new(AppResources.AdministrationTime, administration, "TextSecondary",
                Icon: "icon_clipboard.png", Explanation: AppResources.AdministrationTimeExplanation));
        foreach (TerraformingMarsGeneration generation in generations.OrderBy(generation => generation.Number))
            sections.Add(new(string.Format(AppResources.MarsGenerationLabel, generation.Number), generation.Duration,
                ShortLabel: string.Format(AppResources.MarsGenerationShortLabel, generation.Number),
                Explanation: AppResources.MarsGenerationExplanation));

        if (sections.Count == 0)
            return null;

        string heading = string.Format(AppResources.HeaderDurationFormat, GameSessionDurationText.FormatExpanded(duration));
        return new(heading, sections);
    }
}
