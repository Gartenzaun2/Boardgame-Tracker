using System.Collections.ObjectModel;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring.PhotoRecognition;
using BoardgameTracker.App.Games.ArkNova.PhotoRecognition;
using BoardgameTracker.App.Resources.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;

public partial class ArkNovaScoringViewModel {
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsScoringContentEnabled))]
    [NotifyPropertyChangedFor(nameof(CanComplete))]
    public partial bool IsPhotoSourceVisible { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsScoringContentEnabled))]
    [NotifyPropertyChangedFor(nameof(CanComplete))]
    public partial bool IsPhotoReviewVisible { get; private set; }
    public ObservableCollection<ArkNovaPhotoReviewPlayer> PhotoPlayers { get; } = [];

    [ObservableProperty]
    public partial string? PhotoReviewErrorMessage { get; private set; }

    public void OpenPhotoSource() {
        if (IsScoringContentEnabled && IsLiveScoring)
            IsPhotoSourceVisible = true;
    }

    public void ClosePhotoSource() {
        if (IsIdle)
            IsPhotoSourceVisible = false;
    }

    public async Task CancelPhotoReviewAsync() {
        if (!IsIdle)
            return;

        IsPhotoSourceVisible = false;
        IsPhotoReviewVisible = false;
        PhotoPlayers.Clear();
        PhotoReviewErrorMessage = null;

        await _photoReviewFlow.SetReviewStatusAsync("cancelled");
    }

    public async Task AnalyzePhotoAsync(ArkNovaPhotoSource source, CancellationToken cancellationToken = default) {
        if (!IsIdle || !IsLiveScoring || !IsPhotoSourceVisible)
            return;

        IsPhotoSourceVisible = false;
        IsBusy = true;
        ErrorMessage = null;
        PhotoReviewErrorMessage = null;

        try {
            ArkNovaPhotoRecognitionResult? result = await _photoReviewFlow.AnalyzeAsync(source, cancellationToken, GameSessionId);
            if (result is null)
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

            IsPhotoReviewVisible = true;
        } catch (OperationCanceledException) {
            // Cancelling camera/library acquisition closes the attempt without proposing score changes.
        } catch (Exception exception) {
            _logger.LogError(exception, "Ark Nova photo acquisition/analysis failed for {GameSessionId}.", GameSessionId);
            ErrorMessage = AppResources.PhotoAnalysisFailed;
        } finally {
            IsBusy = false;
        }
    }

    public async Task ConfirmPhotoReviewAsync(CancellationToken cancellationToken = default) {
        if (!IsIdle || !IsLiveScoring || !IsPhotoReviewVisible)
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
            IsPhotoReviewVisible = false;
            PhotoPlayers.Clear();
            await LoadAsync(GameSessionId, cancellationToken);
        } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
            // Leave the review available when the caller cancels saving so the input can be retried.
        } catch (Exception exception) {
            _logger.LogError(exception, "Ark Nova confirmed photo scores could not be saved.");
            PhotoReviewErrorMessage = AppResources.CorrectionFailed;
        } finally {
            IsSaving = false;
        }
    }
}
