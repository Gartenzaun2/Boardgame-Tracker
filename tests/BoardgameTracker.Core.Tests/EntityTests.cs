using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Core.Tests;

public sealed class EntityTests {
    private sealed class Sample(int? key) : Entity<int> {
        protected override int? Identity => key;
    }

    [Fact(DisplayName = "Identity distinguishes types and unset keys but accepts zero")]
    public void IdentityDistinguishesTypesUnsetKeysButAcceptsZero() {
        Player first = new("A");
        Player copy = new("B", id: first.Id);
        Group group = new("Group", [first.Id], first.Id);
        HashSet<Player> players = [first];
        first.Name = "Updated";
        Assert.Contains(copy, players);
        Assert.True(first == copy);
        Assert.False(first.Equals(group));
        Assert.False(first == null);
        Assert.True(null != copy);
        Assert.NotEqual(new Sample(null), new Sample(null));
        Assert.Equal(new Sample(0), new Sample(0));
    }

    [Fact(DisplayName = "Composite key uses every component and ignores color")]
    public void CompositeKeyUsesEveryComponentAndIgnoresColor() {
        Guid session = Guid.NewGuid();
        Guid player = Guid.NewGuid();
        static GameSessionPlayer Participant(Guid id, Guid playerId, PlayerColor color) {
            GameSessionPlayer sessionPlayer = new(id, playerId, null);
            sessionPlayer.CaptureColor(color);
            return sessionPlayer;
        }
        Dictionary<GameSessionPlayer, int> values = new() {
            [Participant(session, player, PlayerColor.Blue)] = 1
        };
        Assert.Equal(1, values[Participant(session, player, PlayerColor.Red)]);
        Assert.False(values.ContainsKey(Participant(Guid.NewGuid(), player, PlayerColor.Blue)));
        Assert.False(values.ContainsKey(Participant(session, Guid.NewGuid(), PlayerColor.Blue)));
    }
}
