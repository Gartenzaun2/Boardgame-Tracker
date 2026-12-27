using System.Collections.ObjectModel;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Scoring;

/// <summary>Keeps corrections in memory and serializes automatic draft saves before completion.</summary>
public partial class TerraformingMarsScoringViewModel(TerraformingMarsSessionQuery query, TerraformingMarsScoringUseCase scoring,
    TerraformingMarsRunningGameSessionUseCase running, ILogger<TerraformingMarsScoringViewModel> logger) : ObservableObject, IPlacementSelection {
    private readonly SemaphoreSlim _writes = new(1);
    private TerraformingMarsGameSession? _data;
    private DateTimeOffset _modifiedAt;
    private TerraformingMarsPlacements? _plan;
    private bool _submitted;
    public ObservableCollection<TerraformingMarsScoringPlayerViewModel> Players { get; } = [];
    public ObservableCollection<PlacementGroupViewModel> PlacementGroups { get; } = [];
    public string GameName => TerraformingMarsGame.Name;
    public string BadgeText => TerraformingMarsGame.BadgeText;
    public string GroupName => _data?.Session.Group.Name ?? string.Empty;
    public bool IsCorrection => _data?.Session.Status == GameSessionStatus.Completed;
    public string Title => IsCorrection ? AppResources.EditResult : AppResources.Scoring;
    public string SecondaryText => IsCorrection ? AppResources.Cancel : AppResources.Discard;
    public string PrimaryText => IsCorrection ? AppResources.SaveCorrection : AppResources.CompleteScoring;
    public bool CanInteract => !IsBusy && !IsConfirming;
    public bool CanEdit => !_submitted;
    public bool CanSubmit => CanInteract && _data != null && Players.All(player => player.Points.HasValue);
    public bool ShowPlayerPoints => !Resolving;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlayerPoints))]
    public partial bool Resolving { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanSubmit))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanSubmit))]
    public partial bool IsConfirming { get; set; }

    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    public async Task LoadAsync(Guid id, bool correction) {
        if (IsBusy || _data != null)
            return;
        IsBusy = true;
        try {
            TerraformingMarsGameSession data = await query.GetAsync(id) ?? throw new InvalidOperationException();
            if (data.Session.Status != (correction ? GameSessionStatus.Completed : GameSessionStatus.Scoring))
                throw new InvalidOperationException("Unexpected scoring state.");
            _modifiedAt = data.Session.ModifiedAt;
            foreach (GameSessionPlayer player in data.Session.Players.OrderBy(player => player.Order))
                Players.Add(new(player.PlayerId, player.Player.Name) {
                    PointsText = player.TerraformingMars!.Points?.ToString() ?? string.Empty,
                    Color = player.ColorSnapshot?.Color
                });
            _data = data;
            OnPropertyChanged(nameof(GroupName));
            OnPropertyChanged(nameof(IsCorrection));
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(PrimaryText));
            OnPropertyChanged(nameof(SecondaryText));
        } catch (Exception exception) {
            Report(exception);
        } finally {
            IsBusy = false;
        }
    }

    private Dictionary<Guid, int?> Points()
        => Players.ToDictionary(player => player.PlayerId, player => player.Points);

    public async Task<bool> SaveDraftAsync() {
        OnPropertyChanged(nameof(CanSubmit));
        if (_data == null || IsCorrection || _submitted)
            return true;
        await _writes.WaitAsync();
        try {
            if (!_submitted)
                _modifiedAt = await scoring.SaveDraftAsync(_data.GameSessionId, _modifiedAt, Points());
            ErrorMessage = null;
            return true;
        } catch (Exception exception) {
            Report(exception);
            return false;
        } finally {
            _writes.Release();
        }
    }

    public async Task<bool> SubmitAsync() {
        if (!CanSubmit || _data == null)
            return false;
        if (_submitted)
            return true;

        IsBusy = true;
        await _writes.WaitAsync();
        try {
            Dictionary<Guid, int?> points = Points();
            _plan ??= TerraformingMarsPlacements.Create(_data.Session, points.ToDictionary(pair => pair.Key, pair => pair.Value!.Value));
            if (!Resolving && _plan.Ties.Count > 0) {
                Resolving = true;
                RefreshPlacements();
                return false;
            }
            if (IsCorrection)
                await scoring.CorrectAsync(_data.GameSessionId, _modifiedAt, points, _plan.Placements);
            else
                await scoring.CompleteAsync(_data.GameSessionId, _modifiedAt, points, _plan.Placements);
            _submitted = true;
            OnPropertyChanged(nameof(CanEdit));
            return true;
        } catch (Exception exception) {
            Report(exception);
            return false;
        } finally {
            _writes.Release();
            IsBusy = false;
        }
    }

    public bool ReturnToPoints() {
        if (!Resolving || _submitted)
            return false;
        Resolving = false;
        _plan = null;
        return true;
    }

    public void SelectPlacement(Guid playerId, int placement) {
        TieBlock? block = _plan?.Ties.SingleOrDefault(item => item.PlayerIds.Contains(playerId));
        if (block == null || !CanInteract || _submitted || !block.AvailablePlacements.Contains(placement))
            return;
        block.SelectPlacement(playerId, placement);
        _plan!.Placements[playerId] = placement;
        RefreshPlacements();
    }

    private void RefreshPlacements() {
        PlacementGroups.Clear();
        for (int rank = 1; rank <= Players.Count; rank++) {
            List<PlacementPlayerViewModel> rows = [];
            foreach (TerraformingMarsScoringPlayerViewModel player in Players.Where(item => _plan!.Placements[item.PlayerId] == rank)) {
                TieBlock? block = _plan!.Ties.SingleOrDefault(item => item.PlayerIds.Contains(player.PlayerId));
                PlacementOptionViewModel[] options = block == null ? [] : block.AvailablePlacements
                    .Select(value => new PlacementOptionViewModel(player.PlayerId, value, value == rank)).ToArray();
                rows.Add(new(player.PlayerId, player.Name, player.Points!.Value, rank, options, player.Color));
            }
            PlacementGroups.Add(new(rank, rows));
        }
    }

    public async Task<bool> DiscardAsync() {
        if (_submitted || _data == null || IsCorrection || !CanInteract)
            return false;
        IsBusy = true;
        await _writes.WaitAsync();
        try {
            await running.DiscardAsync(_data.GameSessionId, _data.Revision, _modifiedAt);
            return true;
        } catch (Exception exception) {
            Report(exception);
            return false;
        } finally {
            _writes.Release();
            IsBusy = false;
        }
    }

    private void Report(Exception exception) {
        logger.LogError(exception, "Could not load or persist Terraforming Mars scoring.");
        ErrorMessage = AppResources.MarsScoreFailed;
    }
}
