using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Application.Games.TerraformingMars.Content;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.Settings;

/// <summary>Local preferences never replace the effective options of a started session.</summary>
public sealed class MauiTerraformingMarsSettings : ITerraformingMarsSettings {
    private const string Prefix = "terraforming-mars.";

    public bool CaptureCorporations {
        get => Preferences.Default.Get(Prefix + nameof(CaptureCorporations), true);
        set => Preferences.Default.Set(Prefix + nameof(CaptureCorporations), value);
    }

    public bool CaptureGenerations {
        get => Preferences.Default.Get(Prefix + nameof(CaptureGenerations), true);
        set => Preferences.Default.Set(Prefix + nameof(CaptureGenerations), value);
    }

    public bool Drafting {
        get => Preferences.Default.Get(Prefix + nameof(Drafting), true);
        set => Preferences.Default.Set(Prefix + nameof(Drafting), value);
    }

    public bool IsActive(TerraformingMarsPlanId planId)
        => Preferences.Default.Get(Prefix + "plan." + planId.Value, planId.Value != "amazonis-planitia");

    public void SetActive(TerraformingMarsPlanId planId, bool active)
        => Preferences.Default.Set(Prefix + "plan." + planId.Value, active);
}
