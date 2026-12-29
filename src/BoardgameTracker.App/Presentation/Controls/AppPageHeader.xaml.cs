using BoardgameTracker.App.Resources.Localization;
using System.Windows.Input;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Core.GameSessions;
using Microsoft.Maui.Dispatching;

namespace BoardgameTracker.App.Presentation.Controls;

public enum AppPageHeaderVariant { MainSection, Subpage }

/// <summary>Shared header geometry and presentation slots; pages retain navigation ownership.</summary>
public partial class AppPageHeader : ContentView {
    /// <summary>Requests a redraw of the elapsed time. The session timestamps remain the source of elapsed time.</summary>
    private IDispatcherTimer? _timingTimer;
    /// <summary>Identifies the window whose stop and resume events currently control the timer.</summary>
    private Window? _timingWindow;
    /// <summary>Remembers page visibility even when the header has not yet been attached to a window.</summary>
    private bool _timingPageVisible;
    /// <summary>Suspends redraws while the window is stopped without pausing the game itself.</summary>
    private bool _timingWindowStopped;

    public AppPageHeader() {
        InitializeComponent();
        ActionItems.ChildAdded += (_, args) => {
            if (args.Element is ImageButton image) {
                // Old pages may still supply 48-dp local requests. Header spacing
                // is owned here, independent of page padding and action count.
                image.WidthRequest = 44;
                image.HeightRequest = 44;
                image.VerticalOptions = LayoutOptions.Center;
            }
        };
        Loaded += (_, _) => SetTimingWindow(_timingPageVisible ? Window : null);
        Unloaded += (_, _) => SetTimingWindow(null);
    }

    public static readonly BindableProperty VariantProperty = BindableProperty.Create(nameof(Variant), typeof(AppPageHeaderVariant), typeof(AppPageHeader), AppPageHeaderVariant.Subpage, propertyChanged: HeaderChanged);
    public static readonly BindableProperty TitleProperty = BindableProperty.Create(nameof(Title), typeof(string), typeof(AppPageHeader), string.Empty);
    public static readonly BindableProperty BackCommandProperty = BindableProperty.Create(nameof(BackCommand), typeof(ICommand), typeof(AppPageHeader));
    public static readonly BindableProperty ShowBackProperty = BindableProperty.Create(nameof(ShowBack), typeof(bool), typeof(AppPageHeader), true, propertyChanged: HeaderChanged);
    public static readonly BindableProperty BadgeTextProperty = BindableProperty.Create(nameof(BadgeText), typeof(string), typeof(AppPageHeader), string.Empty, propertyChanged: HeaderChanged);
    public static readonly BindableProperty GameNameProperty = BindableProperty.Create(nameof(GameName), typeof(string), typeof(AppPageHeader), string.Empty);
    public static readonly BindableProperty SubtitleProperty = BindableProperty.Create(nameof(Subtitle), typeof(string), typeof(AppPageHeader), string.Empty, propertyChanged: HeaderChanged);
    public static readonly BindableProperty MetadataProperty = BindableProperty.Create(nameof(Metadata), typeof(string), typeof(AppPageHeader), string.Empty, propertyChanged: HeaderChanged);
    public static readonly BindableProperty TimingProperty = BindableProperty.Create(nameof(Timing), typeof(GameSessionTiming?), typeof(AppPageHeader),
        propertyChanged: (view, _, _) => ((AppPageHeader)view).TimingChanged());
    public static readonly BindableProperty TogglePauseCommandProperty = BindableProperty.Create(nameof(TogglePauseCommand), typeof(ICommand), typeof(AppPageHeader),
        propertyChanged: (view, _, _) => ((AppPageHeader)view).OnPropertyChanged(nameof(CanTogglePause)));

    public AppPageHeaderVariant Variant { get => (AppPageHeaderVariant)GetValue(VariantProperty); set => SetValue(VariantProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public ICommand? BackCommand { get => (ICommand?)GetValue(BackCommandProperty); set => SetValue(BackCommandProperty, value); }
    public bool ShowBack { get => (bool)GetValue(ShowBackProperty); set => SetValue(ShowBackProperty, value); }
    public string BadgeText { get => (string)GetValue(BadgeTextProperty); set => SetValue(BadgeTextProperty, value); }
    public string GameName { get => (string)GetValue(GameNameProperty); set => SetValue(GameNameProperty, value); }
    public string Subtitle { get => (string)GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }
    public string Metadata { get => (string)GetValue(MetadataProperty); set => SetValue(MetadataProperty, value); }
    public GameSessionTiming? Timing { get => (GameSessionTiming?)GetValue(TimingProperty); set => SetValue(TimingProperty, value); }
    public ICommand? TogglePauseCommand { get => (ICommand?)GetValue(TogglePauseCommandProperty); set => SetValue(TogglePauseCommandProperty, value); }
    public IList<IView> Actions => ActionItems.Children;
    public bool IsBackVisible => Variant == AppPageHeaderVariant.Subpage && ShowBack;
    public bool HasBadge => !string.IsNullOrWhiteSpace(BadgeText);
    public string DisplayedMetadata => Timing is { } timing
        ? string.Format(AppResources.HeaderDurationFormat, GameSessionDurationText.Format(timing.GetNetDuration(DateTimeOffset.UtcNow)))
        : Metadata;
    public bool HasMetadata => Timing.HasValue || !string.IsNullOrWhiteSpace(Metadata);
    public bool CanTogglePause => Timing is { EndedAt: null } && TogglePauseCommand is not null;
    public bool IsPaused => Timing?.IsPaused == true;

    // Metadata is measured separately; an absent context row consumes no height.
    public bool HasContextRow => HasBadge || !string.IsNullOrWhiteSpace(Subtitle);

    public event EventHandler? BackClicked;

    /// <summary>Running pages forward visibility synchronously, independently of their asynchronous load.</summary>
    public void SetTimingPageVisible(bool visible) {
        _timingPageVisible = visible;
        SetTimingWindow(visible ? Window : null);
    }

    /// <summary>Moves the clock subscriptions when the header attaches, detaches or changes visibility.</summary>
    /// <remarks>
    /// A page on the navigation stack can remain loaded while hidden. Both disappearance and unloading
    /// detach the window handlers. On resume, refresh immediately from the timing snapshot and restart
    /// periodic updates only if the clock is running. Missed timer ticks need no replay.
    /// </remarks>
    private void SetTimingWindow(Window? window) {
        if (_timingWindow != window) {
            if (_timingWindow is not null) {
                _timingWindow.Stopped -= OnTimingWindowStopped;
                _timingWindow.Resumed -= OnTimingWindowResumed;
            }
            _timingWindow = window;
            _timingWindowStopped = false;
            if (window is not null) {
                window.Stopped += OnTimingWindowStopped;
                window.Resumed += OnTimingWindowResumed;
            }
        }
        UpdateTimingDisplay();
    }

    private void OnTimingWindowStopped(object? sender, EventArgs e) {
        _timingWindowStopped = true;
        UpdateTimingDisplay();
    }

    private void OnTimingWindowResumed(object? sender, EventArgs e) {
        _timingWindowStopped = false;
        UpdateTimingDisplay();
    }

    private void TimingChanged() {
        OnPropertyChanged(nameof(HasMetadata));
        OnPropertyChanged(nameof(CanTogglePause));
        OnPropertyChanged(nameof(IsPaused));
        UpdateTimingDisplay();
    }

    private void UpdateTimingDisplay() {
        OnPropertyChanged(nameof(DisplayedMetadata));
        if (_timingWindow is null || _timingWindowStopped || Timing is not { EndedAt: null, IsPaused: false }) {
            _timingTimer?.Stop();
            return;
        }

        if (_timingTimer is null) {
            _timingTimer = Dispatcher.CreateTimer();
            _timingTimer.Interval = TimeSpan.FromSeconds(15);
            _timingTimer.Tick += (_, _) => OnPropertyChanged(nameof(DisplayedMetadata));
        }
        if (!_timingTimer.IsRunning)
            _timingTimer.Start();
    }

    private void OnBackClicked(object? sender, EventArgs e) {
        if (BackCommand is null)
            BackClicked?.Invoke(this, e);
    }

    private static void HeaderChanged(BindableObject bindable, object oldValue, object newValue) {
        AppPageHeader header = (AppPageHeader)bindable;
        // Visibility changes never alter the subpage title anchor.
        header.OnPropertyChanged(nameof(IsBackVisible));
        header.OnPropertyChanged(nameof(HasBadge));
        header.OnPropertyChanged(nameof(HasMetadata));
        header.OnPropertyChanged(nameof(DisplayedMetadata));
        header.OnPropertyChanged(nameof(HasContextRow));
    }
}
