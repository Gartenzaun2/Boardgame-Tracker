using BoardgameTracker.Core.Games;

namespace BoardgameTracker.Application.Groups.Colors;

public sealed class GamePlayerColorCatalog(IEnumerable<GamePlayerColorRules> rules) {
    private readonly IReadOnlyDictionary<string, GamePlayerColorRules> _rulesByGameKey = rules.ToDictionary(rule => rule.GameKey);

    public GamePlayerColorRules Get(string? gameKey) {
        if (gameKey != null && _rulesByGameKey.TryGetValue(gameKey, out GamePlayerColorRules? rules))
            return rules;

        return new(gameKey ?? string.Empty, []);
    }
}
