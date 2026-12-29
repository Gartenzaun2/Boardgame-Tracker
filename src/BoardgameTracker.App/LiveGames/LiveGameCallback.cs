namespace BoardgameTracker.App.LiveGames;

/// <summary>One outstanding ActivityKit reply. Only an opaque number crosses the native boundary.</summary>
internal sealed class LiveGameCallback(TimeSpan timeout) {
    private sealed class Request(long id) {
        internal long Id { get; } = id;
        internal TaskCompletionSource<(int Result, string? Session, string? Display)> Reply { get; }
            = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private long _nextId;
    /// <summary>Owns the reply for the currently attached native request. Null allows another send.</summary>
    private Request? _pending;

    internal bool IsPending(long id)
        => Volatile.Read(ref _pending)?.Id == id;

    internal void Complete(long id, int result, string? session, string? display) {
        // A timeout may detach this request even while the callback is copying its reply.
        Request? request = Volatile.Read(ref _pending);
        if (request?.Id == id)
            request.Reply.TrySetResult((result, session, display));
    }

    /// <summary>Sends one ActivityKit request and waits for its matching reply within the timeout.</summary>
    /// <remarks>
    /// The atomic exchange reserves the empty slot before native code can call back, even synchronously.
    /// A timeout ends the wait and detaches the request in the finally block. If A times out and B starts,
    /// a late callback for A either fails the ID check or already holds A's private completion source.
    /// Neither path can complete B.
    /// </remarks>
    internal async Task<LiveGameStatus> SendAsync(Action<long> send) {
        Request request = new(Interlocked.Increment(ref _nextId));
        if (Interlocked.CompareExchange(ref _pending, request, null) is not null)
            throw new InvalidOperationException("Another ActivityKit request is pending.");
        try {
            send(request.Id);
            var (result, session, display) = await request.Reply.Task.WaitAsync(timeout).ConfigureAwait(false);
            if (result < 0)
                throw new InvalidOperationException("ActivityKit did not confirm the requested operation.");
            if (session is null && display is null)
                return new(result == 1, null, null);
            if (Guid.TryParse(session, out Guid id) && Guid.TryParse(display, out Guid displayId))
                return new(result == 1, displayId, id);
            throw new FormatException("Invalid ActivityKit identity.");
        } finally {
            Volatile.Write(ref _pending, null);
        }
    }
}
