using Microsoft.Maui.Storage;

namespace BoardgameTracker.App.LiveGames;

public readonly record struct LiveGameSettings(bool Global, bool Game, bool Session) {
    public bool CanEditGame => Global;
    public bool CanEditSession => Global && Game;
    public bool Enabled => CanEditSession && Session;
}

internal readonly record struct LiveSelection(Guid SessionId, Guid DisplayId, bool Started);

/// <summary>Keep selection separate from navigation. Only opt-outs need session storage.</summary>
public sealed class LiveGamePreferences(IPreferences preferences) {
    private const string GlobalKey = "LiveGames.Enabled";
    private const string SelectionKey = "LiveGames.Selection";
    private const string DisabledKey = "LiveGames.DisabledSessions";

    public bool Global => preferences.Get(GlobalKey, true);
    public bool Game(string key) => preferences.Get("LiveGames.Game." + key, true);
    public LiveGameSettings Get(string gameKey, Guid id) => new(Global, Game(gameKey), !Disabled.Contains(id));

    internal void SetGlobal(bool enabled) => preferences.Set(GlobalKey, enabled);
    internal void SetGame(string key, bool enabled) => preferences.Set("LiveGames.Game." + key, enabled);

    internal IEnumerable<Guid> Disabled => preferences.Get(DisabledKey, string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse);

    internal void SetSession(Guid id, bool enabled) {
        HashSet<Guid> disabled = Disabled.ToHashSet();
        if (enabled ? disabled.Remove(id) : disabled.Add(id))
            preferences.Set(DisabledKey, string.Join(",", disabled));
    }

    // One preference prevents a process restart from pairing a new session with an old display.
    internal LiveSelection? Selection {
        get {
            string[] parts = preferences.Get(SelectionKey, string.Empty).Split('/');
            if (parts.Length != 3 || !Guid.TryParse(parts[0], out Guid id)
                || !Guid.TryParse(parts[1], out Guid display) || !bool.TryParse(parts[2], out bool started))
                return null;
            return new(id, display, started);
        }
        set {
            if (value is { } current)
                preferences.Set(SelectionKey, $"{current.SessionId:D}/{current.DisplayId:D}/{current.Started}");
            else
                preferences.Remove(SelectionKey);
        }
    }
}
