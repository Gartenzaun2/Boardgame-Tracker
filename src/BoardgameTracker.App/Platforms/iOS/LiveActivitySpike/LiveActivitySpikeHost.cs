#if LIVE_ACTIVITY_SPIKE
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;

namespace BoardgameTracker.App;

internal static partial class LiveActivitySpikeHost
{
    private static readonly Guid SessionId = new("db29686c-e0d6-45f0-81d9-b5779e9ea6be");
    private const string GameName = "AP 1b – Testpartie";
    private const string GroupName = "AP 1b – Testgruppe";
    private const string NativeIntentProcessKey = "AP1b.NativeIntentProcess";
    private const string LastIntentProcessKey = "AP1b.LastIntentProcess";
    private static IServiceProvider? _services;

    public static void Register(IServiceProvider services)
    {
        if (!OperatingSystem.IsIOSVersionAtLeast(27))
            return;

        Volatile.Write(ref _services, services);
        RegisterNativeCallback();
    }

    private static unsafe void RegisterNativeCallback()
        => RegisterNative(&SetPaused);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void SetPaused(nint sessionId, int paused, nint context, nint completion)
    {
        // Swift owns the continuation until the managed operation completes, even after this call returns.
        bool valid = Guid.TryParse(Marshal.PtrToStringUTF8(sessionId), out Guid id) && id == SessionId;
        _ = SetPausedAsync(valid, paused != 0, context, completion);
    }

    private static async Task SetPausedAsync(bool valid, bool paused, nint context, nint completion)
    {
        IServiceProvider? services = Volatile.Read(ref _services);
        GameSessionTiming? confirmed = null;

        try
        {
            if (valid && services is not null)
            {
                await services.GetRequiredService<DatabaseInitializer>().InitializeAsync();
                await services.GetRequiredService<RunningGameSessionUseCase>()
                    .SetPausedAsync(SessionId, paused, DateTimeOffset.UtcNow);
                confirmed = await ReadTimingAsync(services);
                // Keep the action's process visible when the test app is opened again after a cold launch.
                if (confirmed is not null)
                    Preferences.Default.Set(LastIntentProcessKey, Environment.ProcessId);
            }
        }
        catch (Exception exception)
        {
            if (services is not null)
                Logger(services).LogError(exception, "AP 1b could not process the Live Activity action.");
        }
        finally
        {
            Complete(context, completion, confirmed);
        }
    }

    private static unsafe void Complete(nint context, nint completion, GameSessionTiming? timing)
    {
        var callback = (delegate* unmanaged[Cdecl]<nint, int, double, byte*, void>)completion;
        if (timing is not { } state)
        {
            callback(context, 0, 0, null);
            return;
        }

        string? pausedText = PausedText(state);
        byte[]? utf8 = pausedText is null ? null : Encoding.UTF8.GetBytes(pausedText + '\0');
        fixed (byte* text = utf8)
            callback(context, 1, NetStart(state), text);
    }

    public static void AddControls(VerticalStackLayout layout)
    {
        if (Volatile.Read(ref _services) is not { } services)
            return;

        Label status = new() { Text = "AP 1b · Live-Spielanzeige · isolierte Testdaten" };
        Button start = new() { Text = "Testpartie anzeigen (Start bei 59:30)" };
        Button refresh = new() { Text = "SQLite-Zustand lesen" };
        Button end = new() { Text = "Live-Spielanzeige beenden" };

        async Task RunAsync(Func<Task> action)
        {
            start.IsEnabled = refresh.IsEnabled = end.IsEnabled = false;
            try
            {
                await action();
            }
            catch (Exception exception)
            {
                Logger(services).LogError(exception, "AP 1b test control failed.");
                status.Text = "AP 1b · Aktion fehlgeschlagen";
            }
            finally
            {
                start.IsEnabled = refresh.IsEnabled = end.IsEnabled = true;
            }
        }

        start.Clicked += async (_, _) => await RunAsync(async () =>
        {
            await CreateTestSessionAsync(services);
            GameSessionTiming timing = await ReadTimingAsync(services)
                ?? throw new InvalidOperationException("The spike session is not running.");
            status.Text = StartNative(SessionId.ToString("D"), GameName, GroupName, NetStart(timing), PausedText(timing)) != 0
                ? "AP 1b · Anzeige angefordert"
                : "AP 1b · Anzeige nicht verfügbar oder bereits aktiv";
        });

        refresh.Clicked += async (_, _) => await RunAsync(async () =>
        {
            GameSessionTiming? timing = await ReadTimingAsync(services);
            int intentProcess = Preferences.Default.Get(NativeIntentProcessKey, 0);
            int commitProcess = Preferences.Default.Get(LastIntentProcessKey, 0);
            status.Text = timing is { } current
                ? $"{(current.IsPaused ? "Pausiert" : "Läuft")} · {GameSessionDurationText.Format(current.GetNetDuration(DateTimeOffset.UtcNow))}\nApp-PID {Environment.ProcessId} · Intent-PID {intentProcess} · Commit-PID {commitProcess}"
                : "AP 1b · Keine laufende Testpartie";
        });

        end.Clicked += (_, _) =>
        {
            EndNative(SessionId.ToString("D"));
            status.Text = "AP 1b · Ende der Anzeige angefordert";
        };

        layout.Add(status);
        layout.Add(start);
        layout.Add(refresh);
        layout.Add(end);
    }

    private static async Task CreateTestSessionAsync(IServiceProvider services)
    {
        await using BoardgameTrackerDbContext db =
            await services.GetRequiredService<IDbContextFactory<BoardgameTrackerDbContext>>().CreateDbContextAsync();
        if (await db.GameSessions.AnyAsync(session => session.Id == SessionId))
            return;

        Player player = new("AP 1b – Testspieler");
        Group group = new(GroupName, [player.Id]);
        Game game = new(ManualGame.CreateKey(), GameName, "AP1b", 1, 1);
        ManualGame manualGame = new(game, new());
        GameSession session = new(game.Id, group.Id, DateTimeOffset.UtcNow.AddSeconds(-3570),
            [player.Id], SessionId, recordStartingOrder: false);

        db.AddRange(player, group, game, manualGame, GroupGame.Create(group, game), session,
            new ManualGameSession(session.Id, manualGame));
        await db.SaveChangesAsync();
    }

    private static async Task<GameSessionTiming?> ReadTimingAsync(IServiceProvider services)
    {
        await using BoardgameTrackerDbContext db =
            await services.GetRequiredService<IDbContextFactory<BoardgameTrackerDbContext>>().CreateDbContextAsync();
        GameSession? session = await db.GameSessions.AsNoTracking().SingleOrDefaultAsync(
            entry => entry.Id == SessionId && entry.Status == GameSessionStatus.Running);
        return session?.GetTiming();
    }

    private static double NetStart(GameSessionTiming timing)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return (now - timing.GetNetDuration(now) - DateTimeOffset.UnixEpoch).TotalSeconds;
    }

    private static string? PausedText(GameSessionTiming timing)
        => timing.IsPaused ? GameSessionDurationText.Format(timing.GetNetDuration(DateTimeOffset.UtcNow)) : null;

    private static ILogger Logger(IServiceProvider services)
        => services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(LiveActivitySpikeHost));

    [LibraryImport("__Internal", EntryPoint = "bgt_live_activity_register")]
    private static unsafe partial void RegisterNative(delegate* unmanaged[Cdecl]<nint, int, nint, nint, void> callback);

    [LibraryImport("__Internal", EntryPoint = "bgt_live_activity_start", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int StartNative(string sessionId, string game, string group, double netStart, string? pausedText);

    [LibraryImport("__Internal", EntryPoint = "bgt_live_activity_end", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void EndNative(string sessionId);
}
#endif
