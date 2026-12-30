using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Core.Games.TerraformingMars;

namespace BoardgameTracker.Core.Tests.Games.TerraformingMars;

public sealed class TerraformingMarsGameSessionTests {
    [Theory(DisplayName = "The draft lists each seat once from the rotating starter")]
    [InlineData(0, true, "A")]
    [InlineData(1, true, "BCA")]
    [InlineData(2, true, "CBA")]
    [InlineData(3, true, "ABC")]
    [InlineData(4, false, "B")]
    public void RotatesDraft(int count, bool drafting, string expected) {
        TerraformingMarsGameSession session = TerraformingMarsGameSession.CreateHistorical(Guid.NewGuid(), new TerraformingMarsPlanId("hellas"), false, true, drafting, new long[count]);
        Assert.Equal(expected, string.Concat(session.GetRoute(["A", "B", "C"])));
    }

    [Fact(DisplayName = "A counterclockwise draft preserves all five full names")]
    public void KeepsFiveFullNames() {
        TerraformingMarsGameSession session = TerraformingMarsGameSession.CreateHistorical(Guid.NewGuid(), null, false, true, true, [0, 0]);
        string[] names = ["Anna Maria Bergmann", "Benjamin Alexander Wolf", "Clara Katharina Engel",
            "Daniel Franz Hofmann", "Elisabeth Johanna Roth"];

        Assert.Equal(new[] { "Clara Katharina Engel", "Benjamin Alexander Wolf", "Anna Maria Bergmann",
            "Elisabeth Johanna Roth", "Daniel Franz Hofmann" }, session.GetRoute(names));
    }

    [Fact(DisplayName = "New details use the same session, participant and selected references before tracking")]
    public void CaptureRelationships() {
        Player first = new("A");
        Player second = new("B");
        Game game = new(TerraformingMarsGame.Key, "Terraforming Mars", "TFM", 2, 5);
        Group group = new("Group", [first, second]);
        GameSession session = new(game, group, DateTimeOffset.UtcNow, [first.Id, second.Id]);
        TerraformingMarsPlan plan = TerraformingMarsPlan.CreateBuiltIn(new("hellas"));
        TerraformingMarsCorporation corporation = TerraformingMarsCorporation.CreateUserDefined("User");

        TerraformingMarsGameSession details = new(session, plan, true, true, false);
        GameSessionPlayer participant = session.Players.Single(player => player.PlayerId == first.Id);
        details.CaptureCorporation(participant, corporation);

        Assert.Same(session, details.Session);
        Assert.Equal(session.Id, details.GameSessionId);
        Assert.Same(plan, details.Plan);
        Assert.Equal(plan.Id, details.PlanId);
        TerraformingMarsGameSessionPlayer row = Assert.Single(details.Players);
        Assert.Same(participant, row.SessionPlayer);
        Assert.Equal(first.Id, row.PlayerId);
        Assert.Equal(session.Id, row.GameSessionId);
        Assert.Same(corporation, row.Corporation);
        Assert.Equal(corporation.Id, row.CorporationId);
        Assert.Throws<InvalidOperationException>(() => details.CaptureCorporation(participant, null));
        Assert.Same(corporation, row.Corporation);
    }
}
