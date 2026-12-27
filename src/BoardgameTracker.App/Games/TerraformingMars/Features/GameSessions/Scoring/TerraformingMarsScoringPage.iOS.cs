namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Scoring;

public partial class TerraformingMarsScoringPage {
    private static partial void ConfigurePointsKeyboard(Entry entry, bool allowNegativePoints) {
        if (entry.Handler?.PlatformView is UIKit.UITextField input)
            input.KeyboardType = allowNegativePoints ? UIKit.UIKeyboardType.NumbersAndPunctuation : UIKit.UIKeyboardType.NumberPad;
    }
}
