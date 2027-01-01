using BoardgameTracker.App.Resources.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Presentation.Controls;

/// <summary>App-styled modal messages, confirmations, single-choice lists and draft editors.</summary>
public sealed class AppDialogPage : ContentPage {
    /// <summary>Tracks pages presenting a dialog, including the interval when the owner reappears during dismissal.</summary>
    private static readonly HashSet<Page> Owners = [];
    /// <summary>Delivers the accepted index or confirmation code zero, or minus one for cancellation, after a successful pop.</summary>
    private readonly TaskCompletionSource<int> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Entry? _search;
    private readonly Label _navigationError = new() { IsVisible = false };

    /// <summary>Prevents concurrent modal pops; a failed pop releases this guard so dismissal can be retried.</summary>
    private bool _closing;

    private AppDialogPage(string title, string? message, string closeText, string? acceptText, bool destructive, IReadOnlyList<string>? options, int selectedIndex, string? searchPlaceholder = null,
        View? editor = null, Button? confirmation = null) {
        Shell.SetNavBarIsVisible(this, false);
        SetDynamicResource(BackgroundColorProperty, "ModalOverlay");
        Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific.Page.SetModalPresentationStyle(
            this.On<Microsoft.Maui.Controls.PlatformConfiguration.iOS>(),
            Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific.UIModalPresentationStyle.OverFullScreen);

        Label heading = new() { Text = title, FontSize = 20, FontAttributes = FontAttributes.Bold };
        SemanticProperties.SetHeadingLevel(heading, SemanticHeadingLevel.Level1);
        VerticalStackLayout body = new() { Spacing = 8 };
        if (message is not null)
            body.Children.Add(new Label { Text = message });
        _navigationError.SetDynamicResource(Label.TextColorProperty, "Danger");
        body.Children.Add(_navigationError);

        if (editor != null)
            body.Children.Add(editor);
        if (options != null) {
            VerticalStackLayout choices = new() { Spacing = 8 };
            if (searchPlaceholder != null) {
                _search = new() { Placeholder = searchPlaceholder, ClearButtonVisibility = ClearButtonVisibility.WhileEditing };
                _search.TextChanged += (_, change) => {
                    choices.Children.Clear();
                    foreach (int index in SelectionSearch.FindMatches(options, change.NewTextValue ?? string.Empty))
                        choices.Children.Add(CreateOption(options, index, selectedIndex));
                };
                body.Children.Add(_search);
            } else {
                for (int index = 0; index < options.Count; index++)
                    choices.Children.Add(CreateOption(options, index, selectedIndex));
            }
            body.Children.Add(choices);
        }

        VerticalStackLayout actions = new() { Spacing = 8 };
        if (acceptText is not null) {
            Button accept = confirmation ?? new() {
                Text = acceptText,
                Style = Resource<Style>(destructive ? "DangerButton" : "PrimaryCompactButton"),
                AutomationId = "DialogConfirm"
            };
            accept.Clicked += async (_, _) => await CloseAsync(0);
            actions.Children.Add(accept);
        }

        View header = heading;
        if (options is not null) {
            ImageButton exit = new() {
                Source = "icon_back.png",
                Style = Resource<Style>("IconButton"),
                AutomationId = "DialogCancel"
            };
            SemanticProperties.SetDescription(exit, AppResources.Back);
            exit.Clicked += async (_, _) => await CloseAsync(-1);
            Grid selectionHeader = new() { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 8 };
            selectionHeader.Add(exit, 0, 0);
            selectionHeader.Add(heading, 1, 0);
            heading.VerticalOptions = LayoutOptions.Center;
            header = selectionHeader;
        } else {
            Button close = new() {
                Text = closeText,
                Style = Resource<Style>("TextActionButton"),
                AutomationId = "DialogCancel"
            };
            close.Clicked += async (_, _) => await CloseAsync(-1);
            actions.Children.Add(close);
        }

        Grid layout = new() {
            RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto)],
            RowSpacing = 12
        };
        layout.Add(header, 0, 0);
        ScrollView scroll = new() { Content = body };
        layout.Add(scroll, 0, 1);
        if (options is null)
            layout.Add(actions, 0, 2);
        Border dialog = new() { Style = Resource<Style>("SelectionDialog"), Content = layout };
        Grid backdrop = new() { Padding = 18, Children = { dialog } };
        void ResizeDialog() {
            double available = Math.Max(0, backdrop.Height - 36);
            dialog.MaximumHeightRequest = available;
            scroll.MaximumHeightRequest = Math.Max(0, available - header.Height - (options is null ? actions.Height : 0) - 56);
        }
        backdrop.SizeChanged += (_, _) => ResizeDialog();
        header.SizeChanged += (_, _) => ResizeDialog();
        actions.SizeChanged += (_, _) => ResizeDialog();
        Content = backdrop;
    }

    private Button CreateOption(IReadOnlyList<string> options, int index, int selectedIndex) {
        bool selected = index == selectedIndex;
        Button option = new() {
            Text = selected ? $"✓  {options[index]}" : options[index],
            Style = Resource<Style>("SecondaryActionButton"),
            HorizontalOptions = LayoutOptions.Fill,
            MinimumHeightRequest = 48,
            AutomationId = $"DialogOption{index}"
        };
        option.SetDynamicResource(Button.BackgroundColorProperty, selected ? "SelectedSurface" : "Surface");
        option.SetDynamicResource(Button.BorderColorProperty, selected ? "SelectedBorder" : "Outline");
        SemanticProperties.SetDescription(option, selected
            ? $"{options[index]} · {AppResources.SelectedSymbol}"
            : options[index]);
        option.Clicked += async (_, _) => await CloseAsync(index);
        return option;
    }

    /// <summary>Lets owners skip reloads during modal dismissal so unsaved form and correction drafts survive.</summary>
    public static bool IsOpen(Page owner)
        => Owners.Contains(owner);

    /// <returns>True only for the explicit accept action in a confirmation; false for dismissal, cancellation, a message-only dialog, or an already open dialog.</returns>
    public static async Task<bool> ShowAsync(Page owner, string title, string message, string accept, string? cancel = null, bool destructive = false) {
        AppDialogPage dialog = new(title, message, cancel ?? accept,
            cancel is null ? null : accept, destructive, null, -1);
        return await PresentAsync(owner, dialog) == 0;
    }

    /// <summary>Hosts a draft editor whose confirmation button follows its local validation.</summary>
    public static async Task<bool> EditAsync(Page owner, string title, View editor, Button confirmation)
        => await PresentAsync(owner, new AppDialogPage(title, null, AppResources.Cancel, confirmation.Text,
            false, null, -1, editor: editor, confirmation: confirmation)) == 0;

    /// <returns>The original option index even after filtering, or -1 on cancellation or when the owner already has a dialog.</returns>
    public static Task<int> ChooseAsync(Page owner, string title, IReadOnlyList<string> options, int selectedIndex, string? cancelText = null, string? searchPlaceholder = null)
        => PresentAsync(owner, new AppDialogPage(title, null, cancelText ?? AppResources.Close, null, false, options, selectedIndex, searchPlaceholder));

    /// <summary>Keeps the owner registered until the modal page has actually closed.</summary>
    /// <remarks>
    /// Pushing the page only shows it. The caller then waits for <c>CloseAsync</c> to report a result.
    /// If the pop fails, the same dialog stays open for another attempt and the caller keeps waiting.
    /// On success the owner's appearance handler can still see <c>IsOpen</c> during the pop,
    /// before the finally block removes the owner.
    /// </remarks>
    private static async Task<int> PresentAsync(Page owner, AppDialogPage dialog) {
        if (!Owners.Add(owner))
            return -1;

        try {
            await owner.Navigation.PushModalAsync(dialog, animated: false);
            if (dialog._search is { } search) {
                if (search.IsLoaded)
                    dialog.FocusSearch(search);
                else
                    search.Loaded += dialog.OnSearchLoaded;
            }
            return await dialog._completion.Task;
        } finally {
            Owners.Remove(owner);
        }
    }

    private void OnSearchLoaded(object? sender, EventArgs e) {
        if (sender is Entry search) {
            search.Loaded -= OnSearchLoaded;
            FocusSearch(search);
        }
    }

    // Let the modal window finish attaching before requesting native keyboard input.
    private void FocusSearch(Entry search) {
        Dispatcher.Dispatch(async () => {
            if (_closing || !search.IsLoaded || search.Window == null)
                return;

            try {
                if (search.Focus())
                    await search.ShowSoftInputAsync(CancellationToken.None);
            } catch (Exception exception) {
                Handler?.MauiContext?.Services.GetService<ILogger<AppDialogPage>>()?.LogWarning(exception, "Could not focus the dialog search field.");
            }
        });
    }

    private async Task CloseAsync(int result) {
        if (_closing)
            return;

        _closing = true;
        try {
            await Navigation.PopModalAsync(animated: false);
            _completion.TrySetResult(result);
        } catch (Exception exception) {
            Handler?.MauiContext?.Services.GetService<ILogger<AppDialogPage>>()?.LogError(exception, "Could not dismiss app dialog.");
            _navigationError.Text = AppResources.NavigationFailed;
            _navigationError.IsVisible = true;
            _closing = false;
        }
    }

    /// <summary>Treats system back as cancellation and completes the waiting dialog task after modal dismissal.</summary>
    protected override bool OnBackButtonPressed() {
        // The synchronous back callback dispatches the asynchronous close/navigation flow.
        Dispatcher.Dispatch(async () => await CloseAsync(-1));
        return true;
    }

    private static T Resource<T>(string key)
        => (T)Microsoft.Maui.Controls.Application.Current!.Resources[key];
}
