namespace BoardgameTracker.App.LiveGames;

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
