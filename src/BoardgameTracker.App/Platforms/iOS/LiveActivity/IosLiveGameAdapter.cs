#if LIVE_ACTIVITY
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BoardgameTracker.App.LiveGames;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App;

internal sealed partial class IosLiveGameAdapter : ILiveGameAdapter {
    private static readonly LiveGameCallback Callback = new(TimeSpan.FromSeconds(2));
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

    public Task<LiveGameStatus> InspectAsync()
        => SendAsync(0, "");

    public Task StartAsync(LiveGameDisplay display)
        => SendAsync(1, LiveGamePayload.Encode(display));

    public Task UpdateAsync(LiveGameDisplay display)
        => SendAsync(2, LiveGamePayload.Encode(display));

    public Task EndAsync()
        => SendAsync(3, "");

    private static unsafe Task<LiveGameStatus> SendAsync(int operation, string payload)
        => Callback.SendAsync(id => SendNative(operation, payload, id, &IsPending, &Complete));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int IsPending(long id)
        => Callback.IsPending(id) ? 1 : 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Complete(long id, int result, nint session, nint display) {
        if (Callback.IsPending(id))
            Callback.Complete(id, result, Marshal.PtrToStringUTF8(session), Marshal.PtrToStringUTF8(display));
    }

    [LibraryImport("__Internal", EntryPoint = "bgt_live_activity_register")]
    private static unsafe partial void RegisterNative(delegate* unmanaged[Cdecl]<nint, int, nint, nint, void> callback);

    [LibraryImport("__Internal", EntryPoint = "bgt_live_activity_send", StringMarshalling = StringMarshalling.Utf8)]
    private static unsafe partial void SendNative(int operation, string payload, long id,
        delegate* unmanaged[Cdecl]<long, int> isPending,
        delegate* unmanaged[Cdecl]<long, int, nint, nint, void> completion);
}
#endif
