using BoardgameTracker.App.LiveGames;
using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Presentation.Controls;

public sealed class LiveGameSwitch : VerticalStackLayout {
    private readonly Switch _toggle = new();
    private readonly Label _hint = new();
    private LiveGameCoordinator? _host;
    private LiveGamePreferences? _preferences;
    private string? _game;
    private Guid? _session;
    private bool _refreshing;

    public bool Global { get; set; }

    public LiveGameSwitch() {
        IsVisible = false;
        Grid row = new() { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        Label title = new() { Text = AppResources.LiveGameTitle };
        title.SetDynamicResource(StyleProperty, "SettingsItemLabel");
        _hint.SetDynamicResource(StyleProperty, "SettingsHintLabel");
        SemanticProperties.SetDescription(_toggle, AppResources.LiveGameTitle);
        row.Add(title);
        row.Add(_toggle, 1);
        Children.Add(row);
        Children.Add(_hint);
        _toggle.Toggled += OnToggled;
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
            _toggle.IsToggled = settings.Global;
        else
            _toggle.IsToggled = _session is null ? settings.Game : settings.Session;
        _refreshing = false;
        _toggle.IsEnabled = !locked;
        if (locked)
            _hint.Text = AppResources.LiveGameGlobalOff;
        else if (!_host.Available)
            _hint.Text = AppResources.LiveGameUnavailable;
        else if (_session is Guid id && _preferences.Selection is { Started: false } pending && pending.SessionId == id && settings.Enabled)
            _hint.Text = AppResources.LiveGamePending;
        else
            _hint.Text = null;
        _hint.IsVisible = _hint.Text is not null;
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
