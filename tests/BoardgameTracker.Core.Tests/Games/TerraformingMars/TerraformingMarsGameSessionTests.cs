using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Core.Games.TerraformingMars;

namespace BoardgameTracker.Core.Tests.Games.TerraformingMars;

public sealed class TerraformingMarsGameSessionTests {
    [Fact(DisplayName = "Only changed drafts invalidate earlier scoring timestamps")]
    public void ScoringVersion() {
        Player first = new("One");
        Player second = new("Two");
        Game game = new(TerraformingMarsGame.Key, "Terraforming Mars", "TFM", 2, 5);
        Group group = new("Group", [first, second]);
        DateTimeOffset start = new(2026, 12, 21, 14, 0, 0, TimeSpan.Zero);
        GameSession gameSession = new(game, group, start, [first.Id, second.Id]);
        TerraformingMarsGameSession tfmSession = new(gameSession, TerraformingMarsPlan.CreateBuiltIn(new("hellas")), false, false, false);
        DateTimeOffset end = start.AddHours(1);
        tfmSession.BeginScoring(0, end);
        Dictionary<Guid, int?> points = new() { [first.Id] = 0, [second.Id] = null };
        DateTimeOffset saved = end.AddMinutes(1);

        tfmSession.ApplyScoring(end, GameSessionStatus.Scoring, points, null, saved);
        tfmSession.ApplyScoring(saved, GameSessionStatus.Scoring, points, null, saved.AddMinutes(1));

        Assert.Equal(saved, gameSession.ModifiedAt);
        points[second.Id] = 1;
        Assert.Throws<InvalidOperationException>(() => tfmSession.ApplyScoring(end, GameSessionStatus.Scoring, points, null, saved));
        Assert.Throws<InvalidOperationException>(() => tfmSession.ApplyScoring(saved, GameSessionStatus.Scoring, points, null, end));
        Assert.Null(gameSession.Players.Last().Points);

        Dictionary<Guid, int> placements = new() { [first.Id] = 2, [second.Id] = 1 };
        tfmSession.ApplyScoring(saved, GameSessionStatus.Scoring, points, placements, saved);
        tfmSession.ApplyScoring(saved, GameSessionStatus.Completed, points, placements, saved.AddHours(1));
        Assert.Equal(GameSessionStatus.Completed, gameSession.Status);
        Assert.Equal(saved, gameSession.ModifiedAt);
        Assert.Equal(end, gameSession.EndedAt);
    }

    [Theory(DisplayName = "The draft lists each seat once from the rotating starter")]
    [InlineData(0, true, "A")]
    [InlineData(1, true, "BCA")]
    [InlineData(2, true, "CBA")]
    [InlineData(3, true, "ABC")]
    [InlineData(4, false, "B")]
    public void RotatesDraft(int count, bool drafting, string expected) {
        TerraformingMarsGameSession tfmSession = TerraformingMarsGameSession.CreateHistorical(Guid.NewGuid(), new TerraformingMarsPlanId("hellas"), false, true, drafting, new long[count]);
        Assert.Equal(expected, string.Concat(tfmSession.GetRoute(["A", "B", "C"])));
    }

    [Fact(DisplayName = "A counterclockwise draft preserves all five full names")]
    public void KeepsFiveFullNames() {
        TerraformingMarsGameSession tfmSession = TerraformingMarsGameSession.CreateHistorical(Guid.NewGuid(), null, false, true, true, [0, 0]);
        string[] names = ["Anna Maria Bergmann", "Benjamin Alexander Wolf", "Clara Katharina Engel",
            "Daniel Franz Hofmann", "Elisabeth Johanna Roth"];

        Assert.Equal(new[] { "Clara Katharina Engel", "Benjamin Alexander Wolf", "Anna Maria Bergmann",
            "Elisabeth Johanna Roth", "Daniel Franz Hofmann" }, tfmSession.GetRoute(names));
    }

    [Fact(DisplayName = "New details use the same session, participant and selected references before tracking")]
    public void CaptureRelationships() {
        Player first = new("A");
        Player second = new("B");
        Game game = new(TerraformingMarsGame.Key, "Terraforming Mars", "TFM", 2, 5);
        Group group = new("Group", [first, second]);
        GameSession gameSession = new(game, group, DateTimeOffset.UtcNow, [first.Id, second.Id]);
        TerraformingMarsPlan plan = TerraformingMarsPlan.CreateBuiltIn(new("hellas"));
        TerraformingMarsCorporation corporation = TerraformingMarsCorporation.CreateUserDefined("User");

        TerraformingMarsGameSession tfmSession = new(gameSession, plan, true, true, false);
        GameSessionPlayer sessionPlayer = gameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == first.Id);
        tfmSession.CaptureCorporation(sessionPlayer, corporation);

        Assert.Same(gameSession, tfmSession.GameSession);
        Assert.Equal(gameSession.Id, tfmSession.GameSessionId);
        Assert.Same(plan, tfmSession.Plan);
        Assert.Equal(plan.Id, tfmSession.PlanId);
        TerraformingMarsGameSessionPlayer tfmSessionPlayer = Assert.Single(tfmSession.Players);
        Assert.Same(sessionPlayer, tfmSessionPlayer.SessionPlayer);
        Assert.Equal(first.Id, tfmSessionPlayer.PlayerId);
        Assert.Equal(gameSession.Id, tfmSessionPlayer.GameSessionId);
        Assert.Same(corporation, tfmSessionPlayer.Corporation);
        Assert.Equal(corporation.Id, tfmSessionPlayer.CorporationId);
        Assert.Throws<InvalidOperationException>(() => tfmSession.CaptureCorporation(sessionPlayer, null));
        Assert.Same(corporation, tfmSessionPlayer.Corporation);
    }
}
