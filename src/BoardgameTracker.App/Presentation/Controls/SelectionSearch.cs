namespace BoardgameTracker.App.Presentation.Controls;

/// <summary>Returns original option indices so filtering and prefix ranking cannot change a choice's identity.</summary>
public static class SelectionSearch {
    public static IEnumerable<int> FindMatches(IReadOnlyList<string> options, string input) {
        string query = input.Trim();
        if (query.Length == 0)
            return [];

        return Enumerable.Range(0, options.Count)
            .Where(index => Matches(options[index], query))
            .OrderByDescending(index => options[index].StartsWith(query, StringComparison.OrdinalIgnoreCase));
    }

    private static bool Matches(string name, string query) {
        for (int index = 0; index <= name.Length - query.Length; index++) {
            if (index > 0 && !char.IsUpper(name[index]) && !char.IsWhiteSpace(name[index - 1]) && !char.IsPunctuation(name[index - 1]))
                continue;

            if (name.AsSpan(index).StartsWith(query, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
