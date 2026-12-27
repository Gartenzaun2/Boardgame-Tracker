using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Application.Settings;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.Settings;

public partial class TerraformingMarsSettingsViewModel(ITerraformingMarsSettings settings, GameContentLanguagePreference language, TerraformingMarsCatalog catalog) : ObservableObject {
    [ObservableProperty]
    public partial bool CaptureCorporations { get; set; }
    partial void OnCaptureCorporationsChanged(bool value) => settings.CaptureCorporations = value;

    [ObservableProperty]
    public partial bool CaptureGenerations { get; set; }
    partial void OnCaptureGenerationsChanged(bool value) => settings.CaptureGenerations = value;

    [ObservableProperty]
    public partial bool Drafting { get; set; }
    partial void OnDraftingChanged(bool value) => settings.Drafting = value;

    public void Load() {
        CaptureCorporations = settings.CaptureCorporations;
        CaptureGenerations = settings.CaptureGenerations;
        Drafting = settings.Drafting;
        language.Get(catalog.Languages);
    }
}
