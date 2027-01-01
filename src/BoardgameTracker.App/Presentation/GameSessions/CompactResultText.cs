using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.History;
using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.App.Presentation.GameSessions;

/// <summary>Uses the recorded result form even when all participants share first place.</summary>
internal static class CompactResultText {
    public static string Extra(HistoryDetails details)
        => string.Join(" · ", new[] { details.PrimaryInformation, details.SecondaryInformation }.Where(value => !string.IsNullOrWhiteSpace(value)));

    public static string Preview(GameSession gameSession, HistoryDetails details)
        => Preview(gameSession.Players.Select(sessionPlayer => new HistoryPlayer(sessionPlayer.PlayerId,
            sessionPlayer.Player.Name, sessionPlayer.Placement, sessionPlayer.Points)), details);

    public static string Preview(IEnumerable<HistoryPlayer> players, HistoryDetails details)
        => Format(HistoryPlayer.InResultOrder(players), details, preview: true);

    public static string History(HistoryGameSession session)
        => Format(session.Players, session.Details, preview: false);

    // Both callers supply the final order. Formatting must preserve it even for tied winners.
    private static string Format(IReadOnlyList<HistoryPlayer> players, HistoryDetails details, bool preview) {
        bool hasPoints = players.Any(player => player.Points.HasValue);

        if (details.WinnersOnly && !hasPoints) {
            string winners = string.Join(" · ", players.Where(player => player.Placement == 1).Select(player => player.Name));
            // The preview already supplies a trophy and an accessible winner label.
            return preview ? winners : string.Format(AppResources.PreviousGameWinnerFormat, winners);
        }

        List<string> parts = [];
        if (details.CooperativeWon is bool won) {
            string outcome = won ? AppResources.ManualWon : AppResources.ManualLost;
            if (preview)
                outcome = won ? AppResources.ManualTogetherWon : AppResources.ManualTogetherLost;

            if (details.SharedPoints is int shared)
                return $"{outcome} ({shared})";
            if (!hasPoints)
                return outcome;

            parts.Add(outcome);
        } else if (preview && !hasPoints && players.All(player => !player.Placement.HasValue))
            return string.Empty;

        foreach (HistoryPlayer player in players) {
            string text = player.Points is int score ? $"{player.Name} ({score})" : player.Name;
            if (player.Placement is int placement)
                text = details.WinnersOnly ? string.Format(AppResources.PreviousGameWinnerFormat, text) : $"{placement}. {text}";
            parts.Add(text);
        }
        return string.Join(" · ", parts);
    }
}
