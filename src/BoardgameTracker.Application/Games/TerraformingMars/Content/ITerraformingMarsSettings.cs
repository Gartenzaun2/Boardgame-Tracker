namespace BoardgameTracker.Application.Games.TerraformingMars.Content;

public interface ITerraformingMarsSettings {
    bool CaptureCorporations { get; set; }
    bool CaptureGenerations { get; set; }
    bool Drafting { get; set; }
    bool IsActive(string planId);
    void SetActive(string planId, bool active);
}
