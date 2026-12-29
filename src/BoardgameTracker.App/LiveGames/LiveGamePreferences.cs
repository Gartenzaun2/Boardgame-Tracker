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
    public bool Game(string key)
        => preferences.Get("LiveGames.Game." + key, true);

    public LiveGameSettings Get(string gameKey, Guid id)
        => new(Global, Game(gameKey), !Disabled.Contains(id));

    internal void SetGlobal(bool enabled)
        => preferences.Set(GlobalKey, enabled);

    internal void SetGame(string key, bool enabled)
        => preferences.Set("LiveGames.Game." + key, enabled);

    internal IEnumerable<Guid> Disabled {
        get {
            foreach (string entry in preferences.Get(DisabledKey, string.Empty).Split(',')) {
                if (Guid.TryParse(entry, out Guid id) && id != Guid.Empty)
                    yield return id;
            }
        }
    }

    internal void SetSession(Guid id, bool enabled) {
        HashSet<Guid> disabled = Disabled.ToHashSet();
        bool changed;
        if (enabled)
            changed = disabled.Remove(id);
        else
            changed = disabled.Add(id);

        if (changed)
            preferences.Set(DisabledKey, string.Join(",", disabled));
    }

    // One preference prevents a process restart from pairing a new session with an old display.
    internal LiveSelection? Selection {
        get {
            string[] parts = preferences.Get(SelectionKey, string.Empty).Split('/');
            if (parts.Length != 3 || !Guid.TryParse(parts[0], out Guid id) || id == Guid.Empty
                || !Guid.TryParse(parts[1], out Guid display) || display == Guid.Empty
                || !bool.TryParse(parts[2], out bool started))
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
