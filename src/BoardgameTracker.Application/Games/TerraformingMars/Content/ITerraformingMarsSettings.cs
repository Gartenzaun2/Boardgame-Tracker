namespace BoardgameTracker.Application.Games.TerraformingMars.Content;

/// <summary>Local tracking and plan preferences for new games. MAUI stores them independently of historical sessions.</summary>
public interface ITerraformingMarsSettings {
    bool CaptureCorporations { get; set; }
    bool CaptureGenerations { get; set; }
    bool Drafting { get; set; }
    bool IsActive(string planId);
    void SetActive(string planId, bool active);
}
