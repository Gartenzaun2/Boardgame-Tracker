using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Core.Games.TerraformingMars;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.Settings;

/// <summary>Maintains one catalog at a time. Only user-owned entries have an editor.</summary>
public partial class TerraformingMarsMaterialsViewModel : ObservableObject {
    private readonly TerraformingMarsContent _content;
    private readonly ITerraformingMarsSettings _settings;
    private readonly ILogger<TerraformingMarsMaterialsViewModel> _logger;

    public TerraformingMarsMaterialsViewModel(TerraformingMarsContent content, ITerraformingMarsSettings settings, ILogger<TerraformingMarsMaterialsViewModel> logger) {
        _content = content;
        _settings = settings;
        _logger = logger;
    }

    /// <summary>Null opens a new material draft. Only existing user entries can be archived.</summary>
    private TerraformingMarsMaterialRow? _editedMaterial;
    private TerraformingMarsMaterialRow[] _materials = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    public partial TerraformingMarsMaterialKind Kind { get; set; }
    public string Title => Kind == TerraformingMarsMaterialKind.Plan ? AppResources.MarsPlans : AppResources.MarsCorporations;
    public IEnumerable<TerraformingMarsMaterialRow> Items => _materials.Where(row => ShowArchived || !row.Archived);
    public bool CanArchive => _editedMaterial != null;
    public bool CanInteract => !IsBusy && ActiveSubdialog == TerraformingMarsMaterialSubdialog.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Items))]
    public partial bool ShowArchived { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanArchive), nameof(HasListError))]
    public partial TerraformingMarsMaterialSubdialog ActiveSubdialog { get; private set; }

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool Archived { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(HasListError))]
    public partial string? ErrorMessage { get; private set; }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool HasListError => HasError && ActiveSubdialog == TerraformingMarsMaterialSubdialog.None;

    public async Task LoadAsync() {
        if (!CanInteract)
            return;

        IsBusy = true;
        ErrorMessage = null;
        try {
            await ReloadAsync();
        } catch (Exception exception) {
            Report(exception);
        } finally {
            IsBusy = false;
        }
    }

    private async Task ReloadAsync() {
        IEnumerable<TerraformingMarsMaterialRow> rows;
        if (Kind == TerraformingMarsMaterialKind.Plan) {
            TerraformingMarsPlan[] plans = await _content.LoadPlansAsync();
            rows = plans.Select(plan => new TerraformingMarsMaterialRow(plan, _content.Name(plan), _settings));
        } else {
            TerraformingMarsCorporation[] corporations = await _content.LoadCorporationsAsync();
            rows = corporations.Select(corporation => new TerraformingMarsMaterialRow(corporation, _content.Name(corporation)));
        }

        _materials = rows.OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        OnPropertyChanged(nameof(Items));
    }

    [RelayCommand]
    private void Edit(TerraformingMarsMaterialRow? row) {
        if (!CanInteract || (row != null && (!row.Editable || !_materials.Contains(row))))
            return;

        _editedMaterial = row;
        Name = row?.Name ?? string.Empty;
        Archived = row?.Archived == true;
        ErrorMessage = null;
        ActiveSubdialog = TerraformingMarsMaterialSubdialog.Edit;
    }

    [RelayCommand]
    public void Cancel() {
        if (IsBusy || ActiveSubdialog != TerraformingMarsMaterialSubdialog.Edit)
            return;
        ErrorMessage = null;
        ActiveSubdialog = TerraformingMarsMaterialSubdialog.None;
    }

    [RelayCommand]
    private async Task SaveAsync() {
        if (IsBusy || ActiveSubdialog != TerraformingMarsMaterialSubdialog.Edit)
            return;
        IsBusy = true;
        try {
            if (Kind == TerraformingMarsMaterialKind.Plan)
                await _content.SavePlanAsync(_editedMaterial?.Plan?.Id, Name, Archived);
            else
                await _content.SaveCorporationAsync(_editedMaterial?.Corporation?.Id, Name, Archived);

            ActiveSubdialog = TerraformingMarsMaterialSubdialog.None;
            ErrorMessage = null;
            await ReloadAsync();
        } catch (Exception exception) {
            Report(exception);
        } finally {
            IsBusy = false;
        }
    }

    private void Report(Exception exception) {
        _logger.LogError(exception, "Material operation failed.");
        ErrorMessage = AppResources.MarsMaterialFailed;
    }
}

public enum TerraformingMarsMaterialSubdialog { None, Edit }

public enum TerraformingMarsMaterialKind { Plan, Corporation }

/// <summary>Displays either material type in the shared editor. Only plans have a local activation preference.</summary>
public sealed class TerraformingMarsMaterialRow {
    private readonly ITerraformingMarsSettings? _settings;

    public TerraformingMarsMaterialRow(TerraformingMarsPlan plan, string name, ITerraformingMarsSettings settings) {
        Plan = plan;
        Name = name;
        _settings = settings;
    }

    public TerraformingMarsMaterialRow(TerraformingMarsCorporation corporation, string name) {
        Corporation = corporation;
        Name = name;
    }

    public TerraformingMarsPlan? Plan { get; }
    public TerraformingMarsCorporation? Corporation { get; }
    public string Name { get; }
    public bool Editable => Plan?.UserName != null || Corporation?.UserName != null;
    public bool Archived => Plan?.IsArchived == true || Corporation?.IsArchived == true;
    public bool CanActivate => Plan is { IsArchived: false };

    public bool Active {
        get => Plan is { IsArchived: false } && _settings != null && _settings.IsActive(Plan.Id);
        set {
            if (Plan is { IsArchived: false } && _settings != null)
                _settings.SetActive(Plan.Id, value);
        }
    }
}
