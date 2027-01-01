using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.History;
using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.App.Presentation.GameSessions;

/// <summary>Uses the recorded result form even when all participants share first place.</summary>
internal static class CompactResultText {
    public static string Extra(HistoryDetails details)
        => string.Join(" · ", new[] { details.First, details.Second }.Where(value => !string.IsNullOrWhiteSpace(value)));

    public static string Preview(GameSession session, HistoryDetails details)
        => Format(session.Players.Select(player => new HistoryPlayer(player.PlayerId, player.Player.Name,
            player.Placement, player.Points)).ToArray(), details, preview: true);

    public static string Format(IReadOnlyCollection<HistoryPlayer> players, HistoryDetails details, bool preview = false) {
        bool points = players.Any(player => player.Points.HasValue);
        bool ranks = players.Any(player => player.Placement.HasValue);
        IEnumerable<HistoryPlayer> ordered = players.OrderBy(player => player.Placement ?? int.MaxValue)
            .ThenBy(player => player.Name, StringComparer.CurrentCulture);

        if (details.WinnersOnly && !points) {
            string winners = string.Join(" · ", ordered.Where(player => player.Placement == 1).Select(player => player.Name));
            // The preview already supplies a trophy and an accessible winner label.
            return preview ? winners : string.Format(AppResources.PreviousGameWinnerFormat, winners);
        }

        List<string> parts = [];
        if (details.CooperativeWon is bool won) {
            string outcome = preview ? (won ? AppResources.ManualTogetherWon : AppResources.ManualTogetherLost)
                : (won ? AppResources.ManualWon : AppResources.ManualLost);
            if (details.SharedPoints is int shared)
                return $"{outcome} ({shared})";
            if (!points)
                return outcome;

            parts.Add(outcome);
        } else if (preview && !points && !ranks)
            return string.Empty;

        foreach (HistoryPlayer player in ordered) {
            string text = player.Points is int score ? $"{player.Name} ({score})" : player.Name;
            if (player.Placement is int placement)
                text = details.WinnersOnly ? string.Format(AppResources.PreviousGameWinnerFormat, text) : $"{placement}. {text}";
            parts.Add(text);
        }
        return string.Join(" · ", parts);
    }
}
