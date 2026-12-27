using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Core.GameSessions;
using Theme = BoardgameTracker.Application.Settings.Navigation.AppTheme;

namespace BoardgameTracker.App.LiveGames;

public enum LiveGameAction { Pause = 1, Resume, Advance }

public sealed record LiveGameReference(Guid SessionId, Guid DisplayId, DateTimeOffset ModifiedAt, GameSessionTiming Timing, long? Revision = null);

public sealed record LiveGameItem(string Text, int Priority, bool Visible, bool Available, string? ActionKey = null,
    long? Revision = null, string? Detail = null, string? ActionTitle = null, DateTimeOffset? AvailableAt = null);

/// <summary>Modules supply only public information suitable for the lock screen.</summary>
public interface ILiveGameExtension {
    bool CanHandle(string gameKey);
    Task<bool> AdvanceAsync(LiveGameReference reference) => Task.FromResult(false);
    Task<IReadOnlyList<LiveGameItem>> GetItemsAsync(RunningSession session);
}

public sealed record LiveGameDisplay(LiveGameReference Reference, string GameKey, string GameName,
    string BadgeText, string GroupName, Theme Theme, DateTimeOffset? NetStart, TimeSpan? FrozenDuration,
    string DurationText, LiveGameAction Action, IReadOnlyList<LiveGameItem> Items);

public readonly record struct LiveGameStatus(bool Available, Guid? DisplayId, Guid? SessionId);

/// <summary>
/// Inspect only production displays. Start replaces any previous display. Update must never
/// recreate a dismissed display. Forward callbacks separately, outside these awaited calls.
/// </summary>
public interface ILiveGameAdapter {
    Task<LiveGameStatus> InspectAsync();
    Task StartAsync(LiveGameDisplay display);
    Task UpdateAsync(LiveGameDisplay display);
    Task EndAsync();
}

internal sealed class UnavailableLiveGameAdapter : ILiveGameAdapter {
    public Task<LiveGameStatus> InspectAsync()
        => Task.FromResult(default(LiveGameStatus));

    public Task StartAsync(LiveGameDisplay display)
        => Task.CompletedTask;

    public Task UpdateAsync(LiveGameDisplay display)
        => Task.CompletedTask;

    public Task EndAsync()
        => Task.CompletedTask;
}
