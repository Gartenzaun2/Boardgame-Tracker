using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Application.Settings;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.Settings;

/// <summary>Synchronizes tracking defaults with local preferences without changing started games.</summary>
public partial class TerraformingMarsSettingsViewModel : ObservableObject {
    private readonly ITerraformingMarsSettings _settings;
    private readonly GameContentLanguagePreference _languagePreference;
    private readonly TerraformingMarsCatalog _catalog;

    public TerraformingMarsSettingsViewModel(ITerraformingMarsSettings settings, GameContentLanguagePreference languagePreference, TerraformingMarsCatalog catalog) {
        _settings = settings;
        _languagePreference = languagePreference;
        _catalog = catalog;
    }

    [ObservableProperty]
    public partial bool CaptureCorporations { get; set; }

    partial void OnCaptureCorporationsChanged(bool value)
        => _settings.CaptureCorporations = value;

    [ObservableProperty]
    public partial bool CaptureGenerations { get; set; }

    partial void OnCaptureGenerationsChanged(bool value)
        => _settings.CaptureGenerations = value;

    [ObservableProperty]
    public partial bool Drafting { get; set; }

    partial void OnDraftingChanged(bool value)
        => _settings.Drafting = value;

    public void Load() {
        CaptureCorporations = _settings.CaptureCorporations;
        CaptureGenerations = _settings.CaptureGenerations;
        Drafting = _settings.Drafting;
        _languagePreference.Get(_catalog.Languages);
    }
}
