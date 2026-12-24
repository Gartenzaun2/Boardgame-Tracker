namespace BoardgameTracker.App.Presentation.Controls;

internal static class StartingPlayerDice {
    public static async Task RollAsync(ImageButton button, Action rotate) {
        if (button.InputTransparent)
            return;

        button.InputTransparent = true;

        try {
            await Task.WhenAll(
                button.RotateToAsync(180, 180, Easing.CubicOut),
                button.ScaleToAsync(0.82, 180, Easing.CubicOut));

            rotate();

            await Task.WhenAll(
                button.RotateToAsync(360, 180, Easing.CubicIn),
                button.ScaleToAsync(1.0, 180, Easing.CubicIn));
        } finally {
            button.Rotation = 0;
            button.Scale = 1;
            button.InputTransparent = false;
        }
    }
}
