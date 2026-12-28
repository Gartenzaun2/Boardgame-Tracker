namespace BoardgameTracker.App.Presentation.Controls;

/// <summary>Returns original option indices so filtering and prefix ranking cannot change a choice's identity.</summary>
public static class SelectionSearch {
    public static IEnumerable<int> FindMatches(IReadOnlyList<string> options, string input) {
        string query = input.Trim();
        if (query.Length == 0)
            return [];

        return Enumerable.Range(0, options.Count)
            .Where(index => options[index].Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(index => options[index].StartsWith(query, StringComparison.OrdinalIgnoreCase));
    }
}
