namespace BoardgameTracker.App.Presentation.Controls;

/// <summary>Keeps native switch bindings and events on the supplied control, including one-way preferences.</summary>
[ContentProperty(nameof(Toggle))]
public sealed class SettingsSwitchRow : VerticalStackLayout {
    public static readonly BindableProperty ShowHintProperty = BindableProperty.Create(
        nameof(ShowHint), typeof(bool), typeof(SettingsSwitchRow), true,
        propertyChanged: (owner, _, _) => ((SettingsSwitchRow)owner).UpdateHint());

    private readonly Label _title = new();
    private readonly Label _hint = new() { IsVisible = false };
    private readonly ImageButton _info = new() { Source = "icon_info.png", VerticalOptions = LayoutOptions.Center, IsVisible = false };
    private readonly HorizontalStackLayout _actions = new() { Spacing = 12, VerticalOptions = LayoutOptions.Center };
    private readonly Grid _switchHost = new() { MinimumHeightRequest = 44, MinimumWidthRequest = 44, VerticalOptions = LayoutOptions.Center };
    private Switch? _toggle;

    public SettingsSwitchRow() {
        Spacing = 4;
        Grid row = new() { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        row.SetDynamicResource(StyleProperty, "SettingsRow");
        _title.SetDynamicResource(StyleProperty, "SettingsItemLabel");
        _hint.SetDynamicResource(StyleProperty, "SettingsHintLabel");
        _info.SetDynamicResource(StyleProperty, "IconButton");
        // Only the uncovered edges receive this tap. Dragging and tapping the native switch stay native.
        BoxView hitArea = new() { Color = Colors.Transparent };
        AutomationProperties.SetIsInAccessibleTree(hitArea, false);
        TapGestureRecognizer tap = new();
        tap.Tapped += OnSwitchEdgeTapped;
        hitArea.GestureRecognizers.Add(tap);
        _switchHost.Add(hitArea);
        _actions.Children.Add(_info);
        _actions.Children.Add(_switchHost);
        row.Add(_title);
        row.Add(_actions, 1);
        Children.Add(row);
        Children.Add(_hint);
    }

    public string Title {
        get => _title.Text;
        set {
            _title.Text = value;
            if (_toggle != null)
                SemanticProperties.SetDescription(_toggle, value);
        }
    }

    public Switch Toggle {
        get => _toggle ?? throw new InvalidOperationException("A settings row requires a switch.");
        set {
            if (_toggle != null)
                _switchHost.Children.Remove(_toggle);
            _toggle = value;
            // Keep the intrinsic iOS switch centered even when the label wraps or an info button is taller.
            value.VerticalOptions = LayoutOptions.Center;
            SemanticProperties.SetDescription(value, Title);
            _switchHost.Add(value);
            UpdateHint();
        }
    }

    public string? InfoText {
        get => SemanticProperties.GetDescription(_info);
        set {
            SemanticProperties.SetDescription(_info, value);
            ToolTipProperties.SetText(_info, value ?? string.Empty);
            _info.IsVisible = !string.IsNullOrWhiteSpace(value);
        }
    }

    public event EventHandler InfoClicked {
        add => _info.Clicked += value;
        remove => _info.Clicked -= value;
    }

    public string? Hint {
        get => _hint.Text;
        set {
            _hint.Text = value;
            UpdateHint();
        }
    }

    public bool ShowHint {
        get => (bool)GetValue(ShowHintProperty);
        set => SetValue(ShowHintProperty, value);
    }

    private void OnSwitchEdgeTapped(object? sender, TappedEventArgs args) {
        if (_toggle is { IsEnabled: true } toggle)
            ((ISwitch)toggle).IsOn = !toggle.IsToggled;
    }

    private void UpdateHint() {
        _hint.IsVisible = ShowHint && !string.IsNullOrWhiteSpace(Hint);
        if (_toggle != null)
            SemanticProperties.SetHint(_toggle, _hint.IsVisible ? Hint : null);
    }
}
