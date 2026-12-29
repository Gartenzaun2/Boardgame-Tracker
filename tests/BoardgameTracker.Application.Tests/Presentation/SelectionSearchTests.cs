using BoardgameTracker.App.Presentation.Controls;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class SelectionSearchTests {
    [Fact(DisplayName = "Search prefers name prefixes and preserves original indices and order within each match group")]
    public void RanksNameAndWordPrefixes() {
        string[] names = ["PhobLog", "Phob Log", "Phoblog", "Logistics Company", "Lakefront Resorts", "Arklight", "loft", "Phob-log"];

        Assert.Equal([3, 6, 0, 1, 7], SelectionSearch.FindMatches(names, "  lO  "));
        Assert.Equal([1, 2, 0], SelectionSearch.FindMatches(["NeoEco", "Ecoline", "EcoTec"], "  eCo  "));
    }

    [Fact(DisplayName = "Search recognizes punctuation and uppercase boundaries but ignores arbitrary substrings and empty input")]
    public void RecognizesStoredBoundaries() {
        string[] names = ["alpha:log", "alpha.log", "alpha/log", "alpha(log)", "alphalog", "alphaLog", "alpha log"];

        Assert.Equal([0, 1, 2, 3, 5, 6], SelectionSearch.FindMatches(names, "LOG"));
        Assert.Empty(SelectionSearch.FindMatches(names, "og"));
        Assert.Empty(SelectionSearch.FindMatches(names, "  "));
    }
}
