namespace BoardgameTracker.App.Presentation.Controls;

/// <summary>Records the production deletion prompt on its owner without opening a native modal.</summary>
internal sealed class HistoryDialogOwner : Page {
    public bool Confirm { get; set; }
    public string? Message { get; set; }
    public int Confirmations { get; set; }
}

internal static class AppDialogPage {
    public static Task<bool> ShowAsync(Page owner, string title, string message, string accept, string? cancel = null, bool destructive = false) {
        HistoryDialogOwner dialog = (HistoryDialogOwner)owner;
        dialog.Message = message;
        if (destructive)
            dialog.Confirmations++;

        return Task.FromResult(destructive && dialog.Confirm);
    }
}
