using System.Collections.ObjectModel;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring.PhotoRecognition;
using BoardgameTracker.App.Games.ArkNova.PhotoRecognition;
using BoardgameTracker.App.Resources.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;

public partial class ArkNovaScoringViewModel {
    public ObservableCollection<ArkNovaPhotoReviewPlayer> PhotoPlayers { get; } = [];

    [ObservableProperty]
    public partial string? PhotoReviewErrorMessage { get; private set; }

    [RelayCommand]
    private void OpenPhotoSource() {
        if (CanEditScoring && IsLiveScoring)
            ActiveSubdialog = ArkNovaScoringSubdialog.SelectPhotoSource;
    }

    [RelayCommand]
    public void ClosePhotoSource() {
        if (IsIdle && ActiveSubdialog == ArkNovaScoringSubdialog.SelectPhotoSource)
            ActiveSubdialog = ArkNovaScoringSubdialog.None;
    }

    [RelayCommand]
    public async Task CancelPhotoReviewAsync() {
        if (!IsIdle || ActiveSubdialog != ArkNovaScoringSubdialog.ReviewPhoto)
            return;

        IsSaving = true;
        try {
            ActiveSubdialog = ArkNovaScoringSubdialog.None;
            PhotoPlayers.Clear();
            PhotoReviewErrorMessage = null;

            await _photoReviewFlow.SetReviewStatusAsync("cancelled");
        } finally {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task AnalyzePhotoAsync(ArkNovaPhotoSource source, CancellationToken cancellationToken = default) {
        if (!IsIdle || !IsLiveScoring || ActiveSubdialog != ArkNovaScoringSubdialog.SelectPhotoSource)
            return;

        IsBusy = true;
        ActiveSubdialog = ArkNovaScoringSubdialog.None;
        ErrorMessage = null;
        PhotoReviewErrorMessage = null;

        try {
            ArkNovaPhotoRecognitionResult? result = await _photoReviewFlow.AnalyzeAsync(source, cancellationToken, GameSessionId);
            if (result == null)
                return;

            if (!result.Registration.Success) {
                ErrorMessage = AppResources.PhotoBoardNotRecognized;
                return;
            }

            PhotoPlayers.Clear();
            foreach (ArkNovaScoringPlayerViewModel player in Players) {
                ColorScores? scores = result.Colors.GetValueOrDefault(player.Color.ToString().ToLowerInvariant());
                PhotoPlayers.Add(new(player.PlayerId, player.Name, player.Attractiveness, player.Conservation, player.Reputation,
                    player.ShowReputation, scores));
            }

            ActiveSubdialog = ArkNovaScoringSubdialog.ReviewPhoto;
        } catch (OperationCanceledException) {
            // Cancelling camera/library acquisition closes the attempt without proposing score changes.
        } catch (Exception exception) {
            _logger.LogError(exception, "Ark Nova photo acquisition/analysis failed for {GameSessionId}.", GameSessionId);
            ErrorMessage = AppResources.PhotoAnalysisFailed;
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ConfirmPhotoReviewAsync(CancellationToken cancellationToken = default) {
        if (!IsIdle || !IsLiveScoring || ActiveSubdialog != ArkNovaScoringSubdialog.ReviewPhoto)
            return;

        List<ArkNovaConfirmedPhotoScore> confirmedScores = [];
        foreach (ArkNovaPhotoReviewPlayer player in PhotoPlayers) {
            if (!player.TryRead(out ArkNovaConfirmedPhotoScore? score)) {
                PhotoReviewErrorMessage = AppResources.PhotoValuesInvalid;
                return;
            }

            confirmedScores.Add(score!);
        }

        IsSaving = true;
        PhotoReviewErrorMessage = null;
        try {
            await _scoringUseCase.SaveConfirmedPhotoScoresAsync(GameSessionId, confirmedScores, cancellationToken);
            await _photoReviewFlow.SetReviewStatusAsync("confirmed");
            ActiveSubdialog = ArkNovaScoringSubdialog.None;
            PhotoPlayers.Clear();
            await ReloadScoringAsync(GameSessionId, cancellationToken);
        } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
            // Cancellation during the write leaves the review open. By the time the reload starts,
            // the scores are committed and the review has already been cleared.
        } catch (Exception exception) {
            _logger.LogError(exception, "Ark Nova confirmed photo scores could not be saved.");
            PhotoReviewErrorMessage = AppResources.CorrectionFailed;
        } finally {
            IsSaving = false;
        }
    }
}
