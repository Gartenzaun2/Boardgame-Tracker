using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Presentation.GameSessions;

public sealed record StartingOrderPlayer(string Name, bool HasPrevious) {
    public string LeadingText => HasPrevious ? string.Empty : string.Format(AppResources.StartingOrderFormat, string.Empty).TrimEnd();
}

/// <summary>Keep arrows paired with names and expose the whole order to screen readers.</summary>
public sealed class StartingOrder {
    public StartingOrder(IEnumerable<(int? Order, string Name)> players) {
        var ordered = players.OrderBy(player => player.Order).ToArray();
        if (ordered.Length == 0 || ordered.Any(player => player.Order is null))
            return;

        StartingOrderPlayers = ordered.Select((player, index) => new StartingOrderPlayer(player.Name, index > 0)).ToArray();
        StartingOrderText = string.Format(AppResources.StartingOrderFormat, string.Join(" → ", ordered.Select(player => player.Name)));
    }

    public IReadOnlyList<StartingOrderPlayer> StartingOrderPlayers { get; } = [];
    public string StartingOrderText { get; } = string.Empty;
    public bool HasPlayers => StartingOrderPlayers.Count > 0;
}
