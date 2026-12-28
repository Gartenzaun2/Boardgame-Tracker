using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.History;
using Microsoft.Extensions.Logging;
using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Result;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;

public partial class ArkNovaTieResolutionPage : ContentPage, IQueryAttributable {
    private readonly ArkNovaTieResolutionViewModel _viewModel;
    private readonly ILogger<ArkNovaTieResolutionPage> _logger;
    private Guid _gameSessionId;
    private bool _isSavingOrNavigating;

    public ArkNovaTieResolutionPage(ArkNovaTieResolutionViewModel viewModel, ILogger<ArkNovaTieResolutionPage> logger) {
        InitializeComponent();
        _viewModel = viewModel;
        _logger = logger;
        BindingContext = viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (!query.TryGetValue(NavigationParameters.GameSessionId, out object? value) && _gameSessionId != Guid.Empty)
            return;

        if (value is not Guid gameSessionId || gameSessionId == Guid.Empty)
            throw new InvalidOperationException("Required gameSession navigation parameter is missing or invalid.");

        _viewModel.Draft = query.TryGetValue(NavigationParameters.CorrectionDraft, out object? draft) ? draft as ArkNovaHistoryCorrectionDraft : null;
        _gameSessionId = gameSessionId;
    }

    /// <summary>MAUI shows or resumes the page; ignore its own modal dismissal so loading cannot replace in-progress form state.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        if (AppDialogPage.IsOpen(this))
            return;
        await _viewModel.LoadAsync(_gameSessionId);
    }

    private async void OnInfoClicked(object? sender, EventArgs e)
        => await AppDialogPage.ShowAsync(this, AppResources.ResolveTies, AppResources.ResolveTiesHint, AppResources.Ok);

    private async void OnFinishClicked(object? sender, EventArgs e) {
        if (_isSavingOrNavigating || !_viewModel.CanFinish)
            return;

        _isSavingOrNavigating = true;
        ResolutionContent.IsEnabled = false;
        bool persisted = false;
        try {
            await _viewModel.CompleteAsync();
            persisted = true;
            if (_viewModel.Draft is not null) {
                await Shell.Current.GoToAsync("../..", false);
                return;
            }
            await Shell.Current.GoToAsync(nameof(ArkNovaResultPage), false, new ShellNavigationQueryParameters { [NavigationParameters.GameSessionId] = _gameSessionId });
        } catch (Exception exception) {
            _logger.LogError(exception, "Ark Nova tie completion failed. Persistence completed: {Persisted}.", persisted);
            await AppDialogPage.ShowAsync(this, AppResources.Scoring,
                persisted ? AppResources.NavigationAfterSaveFailed : AppResources.CorrectionFailed, AppResources.Ok);
        } finally {
            _isSavingOrNavigating = false;
            ResolutionContent.IsEnabled = true;
        }
    }

    private async void OnBackClicked(object? sender, EventArgs e)
        => await ReturnAsync();

    private async Task ReturnAsync() {
        if (_isSavingOrNavigating)
            return;

        _isSavingOrNavigating = true;
        try {
            // Historical corrections span the scoring and tie pages above the retained result.
            await Shell.Current.GoToAsync(_viewModel.Draft == null ? ".." : "../..", false);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not leave tie resolution.");
            await AppDialogPage.ShowAsync(this, AppResources.ResolveTies, AppResources.NavigationFailed, AppResources.Ok);
        } finally {
            _isSavingOrNavigating = false;
        }
    }

    /// <summary>Route system back through the same guarded return as the header.</summary>
    protected override bool OnBackButtonPressed() {
        if (!_isSavingOrNavigating)
            Dispatcher.Dispatch(async () => await ReturnAsync());
        return true;
    }
}
