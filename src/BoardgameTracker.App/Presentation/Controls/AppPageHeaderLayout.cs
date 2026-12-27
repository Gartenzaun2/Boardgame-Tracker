using Microsoft.Maui.Layouts;

namespace BoardgameTracker.App.Presentation.Controls;

/// <summary>Measures the existing header's visual row independently of its touch targets.</summary>
public sealed class AppPageHeaderLayout : Layout {
    public static readonly BindableProperty VariantProperty = BindableProperty.Create(nameof(Variant),
        typeof(AppPageHeaderVariant), typeof(AppPageHeaderLayout), AppPageHeaderVariant.Subpage,
        propertyChanged: (view, _, _) => ((AppPageHeaderLayout)view).InvalidateMeasure());
    public AppPageHeaderVariant Variant {
        get => (AppPageHeaderVariant)GetValue(VariantProperty);
        set => SetValue(VariantProperty, value);
    }

    /// <summary>MAUI requests the layout manager; use the shared header geometry so title anchors do not depend on touch-target bounds.</summary>
    protected override ILayoutManager CreateLayoutManager()
        => new HeaderLayoutManager(this);

    // XAML slots: back, title, actions, context, metadata, divider, pause. All touch
    // controls are direct children so their complete bounds participate in hit testing.
    private sealed class HeaderLayoutManager(AppPageHeaderLayout owner) : LayoutManager(owner) {
        private HeaderFrame? _frame;
        private double _measuredWidth;
        /// <summary>MAUI measures the header; cache geometry using visual rows while retaining full touch-target bounds.</summary>
        public override Size Measure(double widthConstraint, double heightConstraint) {
            if (owner.Children.Count != 7)
                return Size.Zero;
            bool subpage = owner.Variant == AppPageHeaderVariant.Subpage;
            bool showPause = owner.Children[6].Visibility != Visibility.Collapsed;
            double pauseSpace = showPause ? AppPageHeaderGeometry.PauseSpace : 0;
            Size actions = owner.Children[2].Measure(widthConstraint, double.PositiveInfinity);
            Size title = owner.Children[1].Measure(
                AppPageHeaderGeometry.TitleWidth(widthConstraint, actions.Width + pauseSpace, subpage), double.PositiveInfinity);
            Size context = MeasureVisible(owner.Children[3], Math.Max(0, widthConstraint - 32 - pauseSpace));
            Size metadata = MeasureVisible(owner.Children[4], Math.Max(0, widthConstraint - 32 - pauseSpace));
            Size divider = owner.Children[5].Measure(
                Math.Max(0, widthConstraint - 2 * AppPageHeaderGeometry.DividerHorizontalInset), double.PositiveInfinity);
            owner.Children[0].Measure(44, 44);
            _measuredWidth = double.IsFinite(widthConstraint) ? widthConstraint : pauseSpace + Math.Max(
                AppPageHeaderGeometry.TitleLeft(subpage) + title.Width + actions.Width + 24,
                Math.Max(context.Width, metadata.Width) + 32);
            _frame = AppPageHeaderGeometry.Create(_measuredWidth, title.Height, actions.Width,
                actions.Height, context.Height, metadata.Height, divider.Height, subpage, showPause);
            if (showPause)
                owner.Children[6].Measure(_frame.Pause.Width, _frame.Pause.Height);
            return new(_measuredWidth, _frame.Height);
        }

        /// <summary>MAUI assigns final bounds; refresh cached geometry if the measured width no longer matches.</summary>
        public override Size ArrangeChildren(Rect bounds) {
            if (owner.Children.Count != 7)
                return bounds.Size;
            if (_frame is null || Math.Abs(_measuredWidth - bounds.Width) > 0.1)
                Measure(bounds.Width, double.PositiveInfinity);
            HeaderFrame frame = _frame!;
            HeaderBox[] boxes = [frame.Back, frame.Title, frame.Actions, frame.Context, frame.Metadata, frame.Divider, frame.Pause];
            for (int index = 0; index < boxes.Length; index++) {
                HeaderBox box = boxes[index];
                owner.Children[index].Arrange(new Rect(bounds.X + box.X, bounds.Y + box.Y, box.Width, box.Height));
            }
            return new(bounds.Width, frame.Height);
        }

        private static Size MeasureVisible(IView view, double width)
            => view.Visibility == Visibility.Collapsed
            ? Size.Zero : view.Measure(width, double.PositiveInfinity);
    }
}
