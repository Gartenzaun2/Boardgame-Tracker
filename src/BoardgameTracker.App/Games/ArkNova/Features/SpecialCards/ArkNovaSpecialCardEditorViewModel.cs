using BoardgameTracker.Application.Games.ArkNova.Content;
using System.Collections.ObjectModel;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.Games.ArkNova;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ArkNova.Features.SpecialCards;

public partial class ArkNovaSpecialCardEditorViewModel : ObservableObject {
    private readonly ArkNovaSpecialCardUseCase _specialCardUseCase;
    private readonly ILogger<ArkNovaSpecialCardEditorViewModel> _logger;

    public ArkNovaSpecialCardEditorViewModel(ArkNovaSpecialCardUseCase specialCardUseCase, ILogger<ArkNovaSpecialCardEditorViewModel> logger) {
        _specialCardUseCase = specialCardUseCase;
        _logger = logger;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyPropertyChangedFor(nameof(IsEditorContentEnabled))]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    public partial bool IsBusy { get; private set; }
    public bool IsIdle => !IsBusy;

    /// <summary>Allows the navigation callback to be retried after a successful write without saving the card again.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyPropertyChangedFor(nameof(SaveText))]
    public partial bool IsSaved { get; private set; }
    public string SaveText => IsSaved ? AppResources.Done : AppResources.Save;
    public Func<Task>? SavedAsync { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public bool IsEditorContentEnabled => IsIdle && !IsSymbolPickerVisible;
    public bool CanEdit => IsEditorContentEnabled && !IsSaved;
    public bool CanSave => IsEditorContentEnabled && (IsSaved || !string.IsNullOrWhiteSpace(NameText) && NameText.Trim().Length <= ArkNovaUserContent.MaximumNameLength);

    private Guid? _specialCardId;
    public Guid? CardId => _specialCardId;
    public bool IsEditing => _specialCardId.HasValue;
    public string Title => _specialCardId.HasValue ? AppResources.EditSpecialCard : AppResources.NewSpecialCard;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyPropertyChangedFor(nameof(Preview))]
    public partial string NameText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsArchived { get; set; }

    private readonly List<ArkNovaCardSymbol> _symbols = [];
    public ArkNovaSpecialCardData Preview => new(_specialCardId ?? Guid.Empty, string.IsNullOrWhiteSpace(NameText) ? AppResources.NewSpecialCard : NameText,
        _symbols.Count > 0 ? _symbols[0] : null, _symbols.Count > 1 ? _symbols[1] : null, _symbols.Count > 2 ? _symbols[2] : null, false);
    public string Symbol1Name => SlotName(0);
    public string Symbol2Name => SlotName(1);
    public string Symbol3Name => SlotName(2);
    public string? Symbol1Image => SlotImage(0);
    public string? Symbol2Image => SlotImage(1);
    public string? Symbol3Image => SlotImage(2);
    public bool HasSymbol1 => _symbols.Count > 0;
    public bool HasSymbol2 => _symbols.Count > 1;
    public bool HasSymbol3 => _symbols.Count > 2;
    public bool CanChooseSymbol2 => _symbols.Count >= 1;
    public bool CanChooseSymbol3 => _symbols.Count >= 2;

    private int _selectedSymbolIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditorContentEnabled))]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    public partial bool IsSymbolPickerVisible { get; private set; }
    public ObservableCollection<ArkNovaSymbolOption> SymbolOptions { get; } = [];

    public async Task LoadAsync(Guid? id) {
        try {
            IsBusy = true;
            ErrorMessage = null;

            _specialCardId = id;
            IsSaved = false;
            _symbols.Clear();

            ArkNovaSpecialCardData? card = null;
            if (id.HasValue)
                card = (await _specialCardUseCase.ListAsync(true)).Single(candidate => candidate.Id == id.Value);
            NameText = card?.Name ?? string.Empty;
            IsArchived = card?.IsArchived ?? false;
            if (card is not null)
                _symbols.AddRange(card.Symbols);

            RefreshSymbols();
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(IsEditing));
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load special card {SpecialCardId}.", id);
            ErrorMessage = AppResources.SpecialCardOperationFailed;
        } finally {
            IsBusy = false;
        }
    }

    public void OpenSymbolPicker(int position) {
        if (position < 0 || position > _symbols.Count || position > 2 || !CanEdit)
            return;

        _selectedSymbolIndex = position;
        ArkNovaCardSymbol? selected = position < _symbols.Count ? _symbols[position] : null;
        SymbolOptions.Clear();
        SymbolOptions.Add(new(null, selected is null));
        foreach (ArkNovaCardSymbol symbol in Enum.GetValues<ArkNovaCardSymbol>())
            SymbolOptions.Add(new(symbol, selected == symbol));
        IsSymbolPickerVisible = true;
    }

    public void CloseSymbolPicker()
        => IsSymbolPickerVisible = false;

    public void SelectSymbol(ArkNovaCardSymbol? symbol) {
        if (!IsSymbolPickerVisible || !IsIdle || IsSaved)
            return;

        if (symbol.HasValue) {
            if (_selectedSymbolIndex == _symbols.Count)
                _symbols.Add(symbol.Value);
            else
                _symbols[_selectedSymbolIndex] = symbol.Value;
        } else if (_selectedSymbolIndex < _symbols.Count)
            _symbols.RemoveAt(_selectedSymbolIndex);

        CloseSymbolPicker();
        RefreshSymbols();
    }

    /// <returns>True when persistence and any completion callback succeed; false when input is invalid, interaction is blocked, or saving/navigation fails.</returns>
    public async Task<bool> SaveAsync() {
        if (!IsEditorContentEnabled)
            return false;
        if (!CanSave) {
            ErrorMessage = AppResources.SpecialCardNameValidation;
            return false;
        }

        try {
            IsBusy = true;
            ErrorMessage = null;

            if (!IsSaved) {
                ArkNovaSpecialCardData values = Preview;
                if (_specialCardId is Guid id)
                    await _specialCardUseCase.UpdateAsync(id, NameText, values.Symbol1, values.Symbol2, values.Symbol3, IsArchived);
                else
                    _specialCardId = await _specialCardUseCase.CreateAsync(NameText, values.Symbol1, values.Symbol2, values.Symbol3);
                IsSaved = true;
                OnPropertyChanged(nameof(CardId));
                OnPropertyChanged(nameof(IsEditing));
                OnPropertyChanged(nameof(Title));
            }

            if (SavedAsync is not null)
                await SavedAsync();
            return true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not complete special card editor {SpecialCardId}. Persistence completed: {Persisted}.", _specialCardId, IsSaved);
            ErrorMessage = IsSaved ? AppResources.NavigationAfterSaveFailed : AppResources.SpecialCardOperationFailed;
            return false;
        } finally {
            IsBusy = false;
        }
    }

    private string SlotName(int index)
        => string.Format(AppResources.SymbolPositionFormat, index + 1)
        + ": " + (_symbols.Count > index ? ArkNovaCardSymbolPresentation.Name(_symbols[index]) : AppResources.NoCardSymbol);

    private string? SlotImage(int index)
        => _symbols.Count > index ? ArkNovaCardSymbolPresentation.Image(_symbols[index]) : null;

    private void RefreshSymbols() {
        foreach (string property in new[] { nameof(Preview), nameof(Symbol1Name), nameof(Symbol2Name), nameof(Symbol3Name),
            nameof(Symbol1Image), nameof(Symbol2Image), nameof(Symbol3Image), nameof(HasSymbol1), nameof(HasSymbol2), nameof(HasSymbol3),
            nameof(CanChooseSymbol2), nameof(CanChooseSymbol3) })
            OnPropertyChanged(property);
    }
}

public sealed record ArkNovaSymbolOption(ArkNovaCardSymbol? Symbol, bool IsSelected = false) {
    public string Name => Symbol is ArkNovaCardSymbol value ? ArkNovaCardSymbolPresentation.Name(value) : AppResources.NoCardSymbol;
    public string? Image => Symbol is ArkNovaCardSymbol value ? ArkNovaCardSymbolPresentation.Image(value) : null;
    public bool HasImage => Symbol.HasValue;
}
