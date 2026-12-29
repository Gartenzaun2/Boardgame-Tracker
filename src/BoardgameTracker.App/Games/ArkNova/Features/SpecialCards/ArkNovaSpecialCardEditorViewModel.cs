using System.Collections.ObjectModel;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.Core.Games.ArkNova;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ArkNova.Features.SpecialCards;

/// <summary>Edits a local symbol sequence and archive choice. After saving, a failed departure can be retried without creating another card.</summary>
public partial class ArkNovaSpecialCardEditorViewModel : ObservableObject {
    private readonly ArkNovaSpecialCardQuery _specialCardQuery;
    private readonly ArkNovaSpecialCardUseCase _specialCardUseCase;
    private readonly INavigationService _navigationService;
    private readonly ILogger<ArkNovaSpecialCardEditorViewModel> _logger;

    public ArkNovaSpecialCardEditorViewModel(ArkNovaSpecialCardQuery specialCardQuery, ArkNovaSpecialCardUseCase specialCardUseCase, INavigationService navigationService, ILogger<ArkNovaSpecialCardEditorViewModel> logger) {
        _specialCardQuery = specialCardQuery;
        _specialCardUseCase = specialCardUseCase;
        _navigationService = navigationService;
        _logger = logger;
    }

    /// <summary>Retains the retry target until loading succeeds and the editor can publish the card identity.</summary>
    private Guid? _requestedCardId;
    private bool _isInitialLoadCompleted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave), nameof(CanInteract), nameof(CanEdit), nameof(CanRetryLoad))]
    [NotifyCanExecuteChangedFor(nameof(OpenSymbolPickerCommand), nameof(SaveCommand), nameof(GoBackCommand), nameof(RetryLoadCommand))]
    public partial bool IsBusy { get; private set; }
    private bool IsNotBusy => !IsBusy;

    /// <summary>Keeps the saved card frozen if navigation fails so the user can retry leaving without another write.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit), nameof(CanSave), nameof(SaveText))]
    [NotifyCanExecuteChangedFor(nameof(OpenSymbolPickerCommand), nameof(SaveCommand))]
    public partial bool IsSaveCompleted { get; private set; }
    public string SaveText => IsSaveCompleted ? AppResources.Done : AppResources.Save;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public bool CanInteract => IsNotBusy && ActiveSubdialog == ArkNovaSpecialCardEditorSubdialog.None;
    public bool CanRetryLoad => IsNotBusy && !_isInitialLoadCompleted && _requestedCardId != null;
    public bool CanEdit => _isInitialLoadCompleted && CanInteract && !IsSaveCompleted;
    public bool CanSave => _isInitialLoadCompleted && CanInteract && (IsSaveCompleted || HasValidName);
    private bool HasValidName => !string.IsNullOrWhiteSpace(CardName) && CardName.Trim().Length <= ArkNovaUserContent.MaximumNameLength;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing), nameof(Title))]
    public partial Guid? CardId { get; private set; }
    public bool IsEditing => CardId.HasValue;
    public string Title => IsEditing || _requestedCardId != null ? AppResources.EditSpecialCard : AppResources.NewSpecialCard;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave), nameof(PreviewName))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string CardName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsCardArchived { get; set; }

    private readonly List<ArkNovaCardSymbol> _symbols = [];
    private int _selectedSymbolIndex;

    public string PreviewName => string.IsNullOrWhiteSpace(CardName) ? AppResources.NewSpecialCard : CardName;
    public IReadOnlyList<ArkNovaCardSymbol> PreviewSymbols => _symbols.ToArray();

    private ArkNovaCardSymbol? SymbolAt(int index)
        => _symbols.Count > index ? _symbols[index] : null;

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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanSave), nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(OpenSymbolPickerCommand), nameof(SaveCommand))]
    public partial ArkNovaSpecialCardEditorSubdialog ActiveSubdialog { get; private set; }
    public ObservableCollection<ArkNovaSymbolOption> SymbolOptions { get; } = [];

    public async Task LoadAsync(Guid? cardId) {
        if (!CanInteract)
            return;
        if (IsSaveCompleted || (_isInitialLoadCompleted && CardId == cardId))
            return;

        try {
            IsBusy = true;
            _isInitialLoadCompleted = false;
            _requestedCardId = cardId;
            OnPropertyChanged(nameof(Title));
            ErrorMessage = null;

            ArkNovaSpecialCardData? card = null;
            if (cardId != null) {
                IReadOnlyList<ArkNovaSpecialCardData> cards = await _specialCardQuery.ListAsync(includeArchived: true);
                card = cards.Single(candidate => candidate.Card.Id == cardId);
            }

            CardId = cardId;
            CardName = card?.Name ?? string.Empty;
            IsCardArchived = card?.Card.IsArchived ?? false;
            _symbols.Clear();
            if (card != null)
                _symbols.AddRange(card.Symbols);

            RefreshSymbols();
            _isInitialLoadCompleted = true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load special card {SpecialCardId}.", cardId);
            ErrorMessage = AppResources.SpecialCardOperationFailed;
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRetryLoad))]
    private async Task RetryLoadAsync() {
        if (!CanRetryLoad)
            return;

        await LoadAsync(_requestedCardId);
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    public void OpenSymbolPicker(int position) {
        if (position < 0 || position > _symbols.Count || position > 2)
            return;
        if (!CanEdit)
            return;

        _selectedSymbolIndex = position;
        ArkNovaCardSymbol? selected = position < _symbols.Count ? _symbols[position] : null;
        SymbolOptions.Clear();
        SymbolOptions.Add(new(null, selected == null));
        foreach (ArkNovaCardSymbol symbol in Enum.GetValues<ArkNovaCardSymbol>())
            SymbolOptions.Add(new(symbol, selected == symbol));
        ActiveSubdialog = ArkNovaSpecialCardEditorSubdialog.SelectSymbol;
    }

    [RelayCommand]
    public void CloseSymbolPicker()
        => ActiveSubdialog = ArkNovaSpecialCardEditorSubdialog.None;

    [RelayCommand]
    public void SelectSymbol(ArkNovaSymbolOption option) {
        if (ActiveSubdialog != ArkNovaSpecialCardEditorSubdialog.SelectSymbol
            || option == null || !SymbolOptions.Any(candidate => ReferenceEquals(candidate, option)))
            return;

        ArkNovaCardSymbol? symbol = option.Symbol;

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

    /// <returns>True after saving and leaving, or after a successful retry of departure.</returns>
    [RelayCommand(CanExecute = nameof(CanSave))]
    public async Task<bool> SaveAsync() {
        if (!CanSave) {
            if (CanEdit)
                ErrorMessage = AppResources.SpecialCardNameValidation;
            return false;
        }

        try {
            IsBusy = true;
            ErrorMessage = null;

            if (!IsSaveCompleted) {
                if (CardId is Guid id)
                    await _specialCardUseCase.UpdateAsync(id, CardName, SymbolAt(0), SymbolAt(1), SymbolAt(2), IsCardArchived);
                else
                    CardId = await _specialCardUseCase.CreateAsync(CardName, SymbolAt(0), SymbolAt(1), SymbolAt(2));
                IsSaveCompleted = true;
            }

            return await NavigateFromEditorAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not save special card {SpecialCardId}.", CardId);
            ErrorMessage = AppResources.SpecialCardOperationFailed;
            return false;
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private async Task GoBackAsync() {
        if (!IsNotBusy)
            return;
        if (ActiveSubdialog != ArkNovaSpecialCardEditorSubdialog.None) {
            CloseSymbolPicker();
            return;
        }

        try {
            IsBusy = true;
            ErrorMessage = null;

            await NavigateFromEditorAsync();
        } finally {
            IsBusy = false;
        }
    }

    private async Task<bool> NavigateFromEditorAsync() {
        try {
            await _navigationService.GoBackAsync();
            return true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not leave special card editor {SpecialCardId}.", CardId);
            ErrorMessage = IsSaveCompleted ? AppResources.NavigationAfterSaveFailed : AppResources.NavigationFailed;
            return false;
        }
    }

    private string SlotName(int index)
        => string.Format(AppResources.SymbolPositionFormat, index + 1)
        + ": " + (_symbols.Count > index ? ArkNovaCardSymbolPresentation.Name(_symbols[index]) : AppResources.NoCardSymbol);

    private string? SlotImage(int index)
        => _symbols.Count > index ? ArkNovaCardSymbolPresentation.Image(_symbols[index]) : null;

    private void RefreshSymbols() {
        foreach (string property in new[] { nameof(PreviewSymbols), nameof(Symbol1Name), nameof(Symbol2Name), nameof(Symbol3Name),
            nameof(Symbol1Image), nameof(Symbol2Image), nameof(Symbol3Image), nameof(HasSymbol1), nameof(HasSymbol2), nameof(HasSymbol3),
            nameof(CanChooseSymbol2), nameof(CanChooseSymbol3) })
            OnPropertyChanged(property);
    }
}

public enum ArkNovaSpecialCardEditorSubdialog {
    None,
    SelectSymbol
}

public sealed record ArkNovaSymbolOption(ArkNovaCardSymbol? Symbol, bool IsSelected = false) {
    public string Name => Symbol is ArkNovaCardSymbol value ? ArkNovaCardSymbolPresentation.Name(value) : AppResources.NoCardSymbol;
    public string? Image => Symbol is ArkNovaCardSymbol value ? ArkNovaCardSymbolPresentation.Image(value) : null;
    public bool HasImage => Symbol.HasValue;
}
