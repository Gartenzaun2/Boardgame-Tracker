using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Presentation.GameSessions;

public sealed record StartingOrderPlayer(string Name, bool HasPrevious, string? Format = null) {
    public string LeadingText => HasPrevious ? string.Empty : string.Format(Format ?? AppResources.StartingOrderFormat, string.Empty).TrimEnd();
}

/// <summary>Keep arrows paired with names and expose the whole order to screen readers.</summary>
public sealed class StartingOrder {
    public StartingOrder(IEnumerable<(int? Order, string Name)> players) {
        (int? Order, string Name)[] ordered = players.OrderBy(player => player.Order).ToArray();
        if (ordered.Length == 0 || ordered.Any(player => player.Order == null))
            return;

        string[] names = [.. ordered.Select(player => player.Name)];
        StartingOrderPlayers = CreatePlayers(names, AppResources.StartingOrderFormat);
        StartingOrderText = string.Format(AppResources.StartingOrderFormat, string.Join(" → ", names));
    }

    /// <summary>Displays an already ordered route, including the repeated endpoint of a closed route.</summary>
    public StartingOrder(IReadOnlyList<string> names, string format) {
        StartingOrderPlayers = CreatePlayers(names, format);
        StartingOrderText = string.Format(format, string.Join(" → ", names));
    }

    private static StartingOrderPlayer[] CreatePlayers(IEnumerable<string> names, string format)
        => names.Select((name, index) => new StartingOrderPlayer(name, index > 0, format)).ToArray();

    public IReadOnlyList<StartingOrderPlayer> StartingOrderPlayers { get; } = [];
    public string StartingOrderText { get; } = string.Empty;
    public bool HasPlayers => StartingOrderPlayers.Count > 0;
}
