namespace BoardgameTracker.App.Presentation.Controls;

internal readonly record struct HeaderBox(double X, double Y, double Width, double Height);
internal sealed record HeaderFrame(HeaderBox Back, HeaderBox Title, HeaderBox Actions,
    HeaderBox Context, HeaderBox Metadata, HeaderBox Divider, HeaderBox Pause, double Height);

/// <summary>Geometry shared by the native header layout and platform-independent anchor tests.</summary>
internal static class AppPageHeaderGeometry {
    internal const double DividerHorizontalInset = 6;
    internal const double PauseWidth = 56;
    internal const double PauseInset = 24;
    internal const double PauseSpace = PauseWidth + PauseInset;

    internal static double TitleLeft(bool subpage)
        => subpage ? 44 : 16;

    internal static double TitleWidth(double width, double actionsWidth, bool subpage)
        => Math.Max(0, width - TitleLeft(subpage) - (actionsWidth > 0 ? 6 + actionsWidth + 8 : 16));

    internal static HeaderFrame Create(double width, double titleHeight, double actionsWidth,
        double actionsHeight, double contextHeight, double metadataHeight, double dividerHeight, bool subpage,
        bool showPause = false) {
        double pauseSpace = showPause ? PauseSpace : 0;
        // Touch targets may extend four dp beyond the visual title row. They stop
        // before the non-interactive context row, which never becomes a tap target.
        double rowHeight = Math.Max(showPause && contextHeight == 0 && metadataHeight == 0 ? 44 : 36,
            Math.Max(titleHeight, actionsHeight - 8));
        double center = 4 + rowHeight / 2;
        double next = 4 + rowHeight;
        HeaderBox context = new(16, next + 4, Math.Max(0, width - 32 - pauseSpace), contextHeight);
        if (contextHeight > 0)
            next = context.Y + contextHeight;
        HeaderBox metadata = new(16, next + 4, Math.Max(0, width - 32 - pauseSpace), metadataHeight);
        if (metadataHeight > 0)
            next = metadata.Y + metadataHeight;
        HeaderBox divider = new(DividerHorizontalInset, next + 4,
            Math.Max(0, width - 2 * DividerHorizontalInset), dividerHeight);
        double pauseHeight = showPause ? Math.Min(76, next - 4) : 0;
        HeaderBox pause = new(width - 6 - pauseSpace, (next + 4 - pauseHeight) / 2, showPause ? PauseWidth : 0, pauseHeight);
        return new(new(2, center - 22, 44, 44),
            new(TitleLeft(subpage), 4, TitleWidth(width, actionsWidth + pauseSpace, subpage), rowHeight),
            new(width - 6 - actionsWidth - pauseSpace, center - actionsHeight / 2, actionsWidth, actionsHeight),
            context, metadata, divider, pause, divider.Y + dividerHeight);
    }
}
