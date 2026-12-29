using BoardgameTracker.App.LiveGames;
using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Presentation.Controls;

/// <summary>Edits the global, game or session preference for the live display.</summary>
/// <remarks>
/// Subscribe to the shared coordinator only while loaded so it cannot retain discarded views.
/// Display changes can arrive off the UI thread. Dispatch the refresh and check the host again
/// in case the switch was unloaded while the update was queued.
/// </remarks>
public sealed class LiveGameSwitch : ContentView {
    private readonly SettingsSwitchRow _row = new() { Title = AppResources.LiveGameTitle, Toggle = new() };
    private LiveGameCoordinator? _host;
    private LiveGamePreferences? _preferences;
    private string? _game;
    private Guid? _session;
    /// <summary>Prevents a programmatic toggle update from writing the displayed value back as a user choice.</summary>
    private bool _refreshing;

    public bool Global { get; set; }

    public LiveGameSwitch() {
        IsVisible = false;
        Content = _row;
        _row.Toggle.Toggled += OnToggled;
        Loaded += OnLoaded;
        Unloaded += (_, _) => {
            if (_host is not null)
                _host.DisplayChanged -= Refresh;
            _host = null;
        };
    }

    private void OnLoaded(object? sender, EventArgs args) {
        if (Handler?.MauiContext?.Services is not { } services || _host is not null)
            return;
        _host = services.GetRequiredService<LiveGameCoordinator>();
        if (!_host.Supported)
            return;
        _preferences = services.GetRequiredService<LiveGamePreferences>();
        _host.DisplayChanged += Refresh;
        Refresh();
    }

    public void Configure(string? game, Guid? session = null) {
        _game = game;
        _session = session;
        Refresh();
    }

    private void Refresh() {
        if (Dispatcher.IsDispatchRequired) {
            Dispatcher.Dispatch(Refresh);
            return;
        }
        if (_preferences is null || _host is null)
            return;
        LiveGameSettings settings = _preferences.Get(_game ?? string.Empty, _session ?? Guid.Empty);
        IsVisible = Global || (_game is not null && (_session is null || (_session != Guid.Empty && settings.CanEditSession)));
        bool locked = !Global && !settings.Global;
        _refreshing = true;
        if (Global)
            _row.Toggle.IsToggled = settings.Global;
        else
            _row.Toggle.IsToggled = _session is null ? settings.Game : settings.Session;
        _refreshing = false;
        _row.Toggle.IsEnabled = !locked;
        if (locked)
            _row.Hint = AppResources.LiveGameGlobalOff;
        else if (!_host.Available)
            _row.Hint = AppResources.LiveGameUnavailable;
        else if (_session is Guid id && _preferences.Selection is { Started: false } pending && pending.SessionId == id && settings.Enabled)
            _row.Hint = AppResources.LiveGamePending;
        else
            _row.Hint = null;
    }

    private async void OnToggled(object? sender, ToggledEventArgs args) {
        if (_refreshing || _host is null)
            return;
        if (Global)
            await _host.SetGlobalAsync(args.Value);
        else if (_session is Guid id)
            await _host.SetSessionAsync(id, args.Value);
        else if (_game is not null)
            await _host.SetGameAsync(_game, args.Value);
    }
}
