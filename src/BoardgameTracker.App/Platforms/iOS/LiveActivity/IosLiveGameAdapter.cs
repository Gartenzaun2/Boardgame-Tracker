#if LIVE_ACTIVITY
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BoardgameTracker.App.LiveGames;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App;

internal sealed partial class IosLiveGameAdapter : ILiveGameAdapter {
    private static IServiceProvider? _services;

    internal static unsafe void Register(IServiceProvider services) {
        _services = services;
        try {
            RegisterNative(&Handle);
        } catch (Exception exception) {
            services.GetRequiredService<ILogger<IosLiveGameAdapter>>()
                .LogWarning(exception, "Could not register live game actions.");
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Handle(nint reference, int action, nint context, nint completion) {
        // Copy before returning to Swift. Intent completion never runs inside an adapter operation.
        _ = HandleAsync(Marshal.PtrToStringUTF8(reference)!, (LiveGameAction)action, context, completion);
    }

    private static async Task HandleAsync(string reference, LiveGameAction action, nint context, nint completion) {
        bool changed = false;
        try {
            changed = await _services!.GetRequiredService<LiveGameCoordinator>()
                .HandleAsync(LiveGamePayload.Decode(reference), action);
        } catch (Exception exception) {
            _services?.GetService<ILogger<IosLiveGameAdapter>>()?.LogWarning(exception, "Live game action failed.");
        } finally {
            unsafe { ((delegate* unmanaged[Cdecl]<nint, int, void>)completion)(context, changed ? 1 : 0); }
        }
    }

    public Task<LiveGameStatus> InspectAsync() => Send(0, "");
    public Task StartAsync(LiveGameDisplay display) => Send(1, LiveGamePayload.Encode(display));
    public Task UpdateAsync(LiveGameDisplay display) => Send(2, LiveGamePayload.Encode(display));
    public Task EndAsync() => Send(3, "");

    private static unsafe Task<LiveGameStatus> Send(int operation, string payload) {
        TaskCompletionSource<LiveGameStatus> source = new(TaskCreationOptions.RunContinuationsAsynchronously);
        GCHandle handle = GCHandle.Alloc(source);
        try {
            SendNative(operation, payload, GCHandle.ToIntPtr(handle), &Complete);
        } catch {
            handle.Free();
            throw;
        }
        return source.Task;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Complete(nint context, int result, nint session, nint display) {
        GCHandle handle = GCHandle.FromIntPtr(context);
        var source = (TaskCompletionSource<LiveGameStatus>)handle.Target!;
        handle.Free();
        if (result < 0)
            source.SetException(new InvalidOperationException("ActivityKit did not confirm the requested operation."));
        else if (session == 0 && display == 0)
            source.SetResult(new(result == 1, null, null));
        else if (Guid.TryParse(Marshal.PtrToStringUTF8(session), out Guid id)
            && Guid.TryParse(Marshal.PtrToStringUTF8(display), out Guid displayId))
            source.SetResult(new(result == 1, displayId, id));
        else
            source.SetException(new FormatException("Invalid ActivityKit identity."));
    }

    [LibraryImport("__Internal", EntryPoint = "bgt_live_activity_register")]
    private static unsafe partial void RegisterNative(delegate* unmanaged[Cdecl]<nint, int, nint, nint, void> callback);

    [LibraryImport("__Internal", EntryPoint = "bgt_live_activity_send", StringMarshalling = StringMarshalling.Utf8)]
    private static unsafe partial void SendNative(int operation, string payload, nint context,
        delegate* unmanaged[Cdecl]<nint, int, nint, nint, void> completion);
}
#endif
