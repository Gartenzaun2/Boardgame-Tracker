using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Core.Games.TerraformingMars;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.Settings;

/// <summary>Maintains one catalog at a time. Only user-owned entries have an editor.</summary>
public partial class TerraformingMarsMaterialsViewModel(TerraformingMarsContent content, ITerraformingMarsSettings settings,
    ILogger<TerraformingMarsMaterialsViewModel> logger) : ObservableObject {
    private string? _editingId;
    private TerraformingMarsMaterialRow[] _all = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    public partial TerraformingMarsMaterialKind Kind { get; set; }
    public string Title => Kind == TerraformingMarsMaterialKind.Plan ? AppResources.MarsPlans : AppResources.MarsCorporations;
    public IEnumerable<TerraformingMarsMaterialRow> Items => _all.Where(row => ShowArchived || !row.Archived);
    public bool CanArchive => _editingId != null;
    public bool CanInteract => !IsBusy && ActiveSubdialog == TerraformingMarsMaterialSubdialog.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Items))]
    public partial bool ShowArchived { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanArchive))]
    public partial TerraformingMarsMaterialSubdialog ActiveSubdialog { get; private set; }

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool Archived { get; set; }

    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    public async Task LoadAsync() {
        if (!CanInteract)
            return;
        IsBusy = true;
        try {
            await ReloadAsync();
        } catch (Exception exception) {
            Report(exception);
        } finally {
            IsBusy = false;
        }
    }

    private async Task ReloadAsync() {
        TerraformingMarsMaterial[] all = await content.LoadAsync();
        _all = all.Where(item => item.Kind == Kind)
            .Select(item => new TerraformingMarsMaterialRow(item.Id, content.Name(item), item.UserName != null, item.IsArchived,
                Kind == TerraformingMarsMaterialKind.Plan && !item.IsArchived, settings))
            .OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        OnPropertyChanged(nameof(Items));
    }

    [RelayCommand]
    private void Edit(TerraformingMarsMaterialRow? row) {
        if (!CanInteract || row != null && (!row.Editable || !_all.Contains(row)))
            return;
        _editingId = row?.Id;
        Name = row?.Name ?? string.Empty;
        Archived = row?.Archived == true;
        ErrorMessage = null;
        ActiveSubdialog = TerraformingMarsMaterialSubdialog.Edit;
    }

    [RelayCommand]
    public void Cancel() {
        if (!IsBusy)
            ActiveSubdialog = TerraformingMarsMaterialSubdialog.None;
    }

    [RelayCommand]
    private async Task SaveAsync() {
        if (IsBusy || ActiveSubdialog != TerraformingMarsMaterialSubdialog.Edit)
            return;
        IsBusy = true;
        try {
            await content.SaveAsync(Kind, _editingId, Name, Archived);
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
        logger.LogError(exception, "Material operation failed.");
        ErrorMessage = AppResources.MarsMaterialFailed;
    }
}

public enum TerraformingMarsMaterialSubdialog { None, Edit }

public sealed record TerraformingMarsMaterialRow(string Id, string Name, bool Editable, bool Archived, bool CanActivate, ITerraformingMarsSettings Settings) {
    public bool Active {
        get => CanActivate && Settings.IsActive(Id);
        set {
            if (CanActivate)
                Settings.SetActive(Id, value);
        }
    }
}
