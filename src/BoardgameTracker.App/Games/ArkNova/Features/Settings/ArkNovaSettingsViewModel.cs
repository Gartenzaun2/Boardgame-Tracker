using BoardgameTracker.Application.Settings;
using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ArkNova.Settings;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BoardgameTracker.App.Games.ArkNova.Features.Settings;

/// <summary>Maps scoring preferences and the independent content language to the Ark Nova settings form.</summary>
public partial class ArkNovaSettingsViewModel : ObservableObject {
    private readonly IArkNovaSettingsStore _settingsStore;
    private readonly GameContentLanguagePreference _contentPreference;
    private readonly ArkNovaContent _content;

    public ArkNovaSettingsViewModel(IArkNovaSettingsStore settingsStore, GameContentLanguagePreference contentPreference, ArkNovaContent content) {
        _settingsStore = settingsStore;
        _contentPreference = contentPreference;
        _content = content;
        ContentLanguages = content.Languages.SupportedLanguages.Select(code => new ContentLanguageOption(code, code switch {
            "de" => AppResources.ContentLanguageGerman,
            _ => throw new InvalidOperationException("Add a UI label for the supported content language.")
        })).ToArray();
    }

    [ObservableProperty]
    public partial bool CaptureReputation { get; set; }

    [ObservableProperty]
    public partial bool UseOldScoring { get; set; }

    public IReadOnlyList<ContentLanguageOption> ContentLanguages { get; }

    [ObservableProperty]
    public partial ContentLanguageOption? SelectedContentLanguage { get; set; }

    partial void OnSelectedContentLanguageChanged(ContentLanguageOption? value) {
        if (value is not null)
            _contentPreference.Save(_content.Languages, value.Code);
    }

    public void Load() {
        SelectedContentLanguage = ContentLanguages.Single(option => option.Code == _contentPreference.Get(_content.Languages));
        ArkNovaSettings settings = _settingsStore.Get();
        CaptureReputation = settings.CaptureReputation;
        UseOldScoring = settings.ScoringDisplayMode == ArkNovaScoringDisplayMode.Old;
    }

    public void Save()
        => _settingsStore.Save(new ArkNovaSettings(
        UseOldScoring ? ArkNovaScoringDisplayMode.Old : ArkNovaScoringDisplayMode.New,
        CaptureReputation));
}

public sealed record ContentLanguageOption(string Code, string Name);
