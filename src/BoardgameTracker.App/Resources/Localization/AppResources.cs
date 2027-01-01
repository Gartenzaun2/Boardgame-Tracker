using System.Globalization;
using System.Resources;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.App.Resources.Localization;

/// <summary>
/// Provides strongly named access to localized UI strings used by the MAUI app.
/// </summary>
public static class AppResources {
    public static string MarsTracking => GetString(nameof(MarsTracking));
    public static string TransferReferenceCountFormat => GetString(nameof(TransferReferenceCountFormat));
    public static string MarsPlanCategory => GetString(nameof(MarsPlanCategory));
    public static string MarsCorporationCategory => GetString(nameof(MarsCorporationCategory));
    public static string MarsPoints => GetString(nameof(MarsPoints));
    public static string MarsDraw => GetString(nameof(MarsDraw));
    public static string MarsChoosePlan => GetString(nameof(MarsChoosePlan));
    public static string MarsNoPlans => GetString(nameof(MarsNoPlans));
    public static string MarsChooseCorporation => GetString(nameof(MarsChooseCorporation));
    public static string CompactDurationFormat => GetString(nameof(CompactDurationFormat));
    public static string ExpandedDurationFormat => GetString(nameof(ExpandedDurationFormat));
    public static string DurationHourFormat => GetString(nameof(DurationHourFormat));
    public static string DurationMinuteFormat => GetString(nameof(DurationMinuteFormat));
    public static string PlayTime => GetString(nameof(PlayTime));
    public static string ZooPlanNameFormat => GetString(nameof(ZooPlanNameFormat));
    public static string HeaderDurationFormat => GetString(nameof(HeaderDurationFormat));
    public static string MarsAdvanceCountdown => GetString(nameof(MarsAdvanceCountdown));
    public static string MarsSearch => GetString(nameof(MarsSearch));
    public static string MarsAdvance => GetString(nameof(MarsAdvance));
    public static string MarsCorrect => GetString(nameof(MarsCorrect));
    public static string MarsChangeFailed => GetString(nameof(MarsChangeFailed));
    public static string MarsStart => GetString(nameof(MarsStart));
    public static string MarsDraft => GetString(nameof(MarsDraft));
    public static string AdministrationTime => GetString(nameof(AdministrationTime));
    public static string AdministrationTimeExplanation => GetString(nameof(AdministrationTimeExplanation));
    public static string SessionTimeBreakdownInfo => GetString(nameof(SessionTimeBreakdownInfo));
    public static string MarsGenerationLabel => GetString(nameof(MarsGenerationLabel));
    public static string MarsGenerationShortLabel => GetString(nameof(MarsGenerationShortLabel));
    public static string MarsGenerationExplanation => GetString(nameof(MarsGenerationExplanation));
    public static string MarsTie => GetString(nameof(MarsTie));
    public static string MarsScoreFailed => GetString(nameof(MarsScoreFailed));
    public static string MarsCaptureCorporations => GetString(nameof(MarsCaptureCorporations));
    public static string MarsCaptureGenerations => GetString(nameof(MarsCaptureGenerations));
    public static string MarsDrafting => GetString(nameof(MarsDrafting));
    public static string MarsEnglish => GetString(nameof(MarsEnglish));
    public static string MarsPlans => GetString(nameof(MarsPlans));
    public static string MarsCorporations => GetString(nameof(MarsCorporations));
    public static string MarsMaterialFailed => GetString(nameof(MarsMaterialFailed));
    public static string MarsAdd => GetString(nameof(MarsAdd));
    public static string MarsName => GetString(nameof(MarsName));
    public static string MarsPreparationFailed => GetString(nameof(MarsPreparationFailed));
    public static string MarsLoadFailed => GetString(nameof(MarsLoadFailed));
    public static string ManualResultModeLabel => GetString(nameof(ManualResultModeLabel));
    public static string ManualRecordOnly => GetString(nameof(ManualRecordOnly));
    public static string ManualCooperative => GetString(nameof(ManualCooperative));
    public static string ManualWinner => GetString(nameof(ManualWinner));
    public static string ManualPlacements => GetString(nameof(ManualPlacements));
    public static string ManualPointsModeLabel => GetString(nameof(ManualPointsModeLabel));
    public static string ManualNoPoints => GetString(nameof(ManualNoPoints));
    public static string ManualPerPlayerPoints => GetString(nameof(ManualPerPlayerPoints));
    public static string ManualSharedPoints => GetString(nameof(ManualSharedPoints));
    public static string ManualPreparationSettings => GetString(nameof(ManualPreparationSettings));
    public static string ManualAllowedColors => GetString(nameof(ManualAllowedColors));
    public static string ManualColorCount => GetString(nameof(ManualColorCount));
    public static string ManualColorMinimum => GetString(nameof(ManualColorMinimum));
    public static string SelectAll => GetString(nameof(SelectAll));
    public static string Apply => GetString(nameof(Apply));
    public static string ManualLost => GetString(nameof(ManualLost));
    public static string MarsGenerationCount => GetString(nameof(MarsGenerationCount));
    public static string MarsOneGeneration => GetString(nameof(MarsOneGeneration));
    public static string ManualWon => GetString(nameof(ManualWon));
    public static string ManualTogetherWon => GetString(nameof(ManualTogetherWon));
    public static string ManualTogetherLost => GetString(nameof(ManualTogetherLost));
    public static string ManualSharedPointsLabel => GetString(nameof(ManualSharedPointsLabel));
    public static string ManualResultModeInfo => GetString(nameof(ManualResultModeInfo));
    public static string EditorSavedHint => GetString(nameof(EditorSavedHint));
    public static string GroupEditorNavigationFailed => GetString(nameof(GroupEditorNavigationFailed));
    public static string PlayerEditorNavigationFailed => GetString(nameof(PlayerEditorNavigationFailed));
    public static string PlayerNameTooLong => GetString(nameof(PlayerNameTooLong));
    public static string NavigationErrorTitle => GetString(nameof(NavigationErrorTitle));
    public static string NavigationFailed => GetString(nameof(NavigationFailed));
    public static string NavigationAfterStartFailed => GetString(nameof(NavigationAfterStartFailed));
    public static string NavigationAfterScoringStartedFailed => GetString(nameof(NavigationAfterScoringStartedFailed));
    public static string NavigationAfterDiscardFailed => GetString(nameof(NavigationAfterDiscardFailed));
    public static string ManualContinue => GetString(nameof(ManualContinue));
    public static string ResumeScoring => GetString(nameof(ResumeScoring));
    public static string ManualBadgeTooLong => GetString(nameof(ManualBadgeTooLong));
    public static string ManualSelectWinners => GetString(nameof(ManualSelectWinners));
    public static string ManualAssignPlacements => GetString(nameof(ManualAssignPlacements));
    public static string ManualResolveTies => GetString(nameof(ManualResolveTies));
    public static string ManualPointsLabel => GetString(nameof(ManualPointsLabel));
    public static string ManualScoringInvalid => GetString(nameof(ManualScoringInvalid));
    public static string ManualDraftSaveFailed => GetString(nameof(ManualDraftSaveFailed));
    public static string ManualCompleteFailed => GetString(nameof(ManualCompleteFailed));
    public static string ManualIntegerRequired => GetString(nameof(ManualIntegerRequired));
    public static string ManualPreparationInvalid => GetString(nameof(ManualPreparationInvalid));
    public static string ManualSessionLoadFailed => GetString(nameof(ManualSessionLoadFailed));
    public static string ManualPreferenceCleanupFailed => GetString(nameof(ManualPreferenceCleanupFailed));
    public static string CreateManualGame => GetString(nameof(CreateManualGame));
    public static string ManualGameLabel => GetString(nameof(ManualGameLabel));
    public static string ManualGameName => GetString(nameof(ManualGameName));
    public static string ManualGameBadge => GetString(nameof(ManualGameBadge));
    public static string ManualMinPlayers => GetString(nameof(ManualMinPlayers));
    public static string ManualMaxPlayers => GetString(nameof(ManualMaxPlayers));
    public static string ManualMaximumLocked => GetString(nameof(ManualMaximumLocked));
    public static string CapturePoints => GetString(nameof(CapturePoints));
    public static string AllowNegativePoints => GetString(nameof(AllowNegativePoints));
    public static string CaptureWinner => GetString(nameof(CaptureWinner));
    public static string CapturePlacements => GetString(nameof(CapturePlacements));
    public static string AllowTies => GetString(nameof(AllowTies));
    public static string ResultFromPoints => GetString(nameof(ResultFromPoints));
    public static string NegativePointsRequirement => GetString(nameof(NegativePointsRequirement));
    public static string WinnerCaptureRequirement => GetString(nameof(WinnerCaptureRequirement));
    public static string ResultFromPointsRequirement => GetString(nameof(ResultFromPointsRequirement));
    public static string ManualResult => GetString(nameof(ManualResult));
    public static string HighestPointsWin => GetString(nameof(HighestPointsWin));
    public static string LowestPointsWin => GetString(nameof(LowestPointsWin));
    public static string CapturePlayerOrder => GetString(nameof(CapturePlayerOrder));
    public static string CapturePlayerColors => GetString(nameof(CapturePlayerColors));
    public static string DeleteManualGame => GetString(nameof(DeleteManualGame));
    public static string DeleteManualGameQuestion => GetString(nameof(DeleteManualGameQuestion));
    public static string ManualDeleteBlocked => GetString(nameof(ManualDeleteBlocked));
    public static string ManualDuplicateName => GetString(nameof(ManualDuplicateName));
    public static string ManualAssignedGroups => GetString(nameof(ManualAssignedGroups));
    public static string ManualFieldsInvalid => GetString(nameof(ManualFieldsInvalid));
    public static string ManualSaveFailed => GetString(nameof(ManualSaveFailed));
    public static string ManualLoadFailed => GetString(nameof(ManualLoadFailed));
    public static string ManualDeleteFailed => GetString(nameof(ManualDeleteFailed));
    public static string ChooseZooPlan => GetString(nameof(ChooseZooPlan));
    public static string TournamentZooPlanLabel => GetString(nameof(TournamentZooPlanLabel));
    public static string ZooPlanAssignedToOtherPlayer => GetString(nameof(ZooPlanAssignedToOtherPlayer));
    public static string GroupPlayerLimitExceeded => GetString(nameof(GroupPlayerLimitExceeded));
    public static string SettingsGeneral => GetString(nameof(SettingsGeneral));
    public static string AppLanguage => GetString(nameof(AppLanguage));
    public static string LiveGameTitle => GetString(nameof(LiveGameTitle));
    public static string LiveGameGlobalOff => GetString(nameof(LiveGameGlobalOff));
    public static string LiveGameUnavailable => GetString(nameof(LiveGameUnavailable));
    public static string LiveGamePending => GetString(nameof(LiveGamePending));
    public static string ShowGame => GetString(nameof(ShowGame));
    public static string GameSettingsUnavailable => GetString(nameof(GameSettingsUnavailable));
    public static string ExportHiddenGamesHint => GetString(nameof(ExportHiddenGamesHint));
    public static string AddAnotherPlayer => GetString(nameof(AddAnotherPlayer));
    public static string NewPlayerTitle => GetString(nameof(NewPlayerTitle));
    public static string AddToDraft => GetString(nameof(AddToDraft));
    public static string GamesSection => GetString(nameof(GamesSection));
    public static string AddGame => GetString(nameof(AddGame));
    public static string StartingOrderFormat => GetString(nameof(StartingOrderFormat));
    public static string DebugSettings => GetString(nameof(DebugSettings));
    public static string PhotoDatasetTitle => GetString(nameof(PhotoDatasetTitle));
    public static string PhotoDatasetCollection => GetString(nameof(PhotoDatasetCollection));
    public static string PhotoDatasetLocalHint => GetString(nameof(PhotoDatasetLocalHint));
    public static string PhotoDatasetSummary => GetString(nameof(PhotoDatasetSummary));
    public static string PhotoDatasetExport => GetString(nameof(PhotoDatasetExport));
    public static string PhotoDatasetDelete => GetString(nameof(PhotoDatasetDelete));
    public static string PhotoDatasetKeep => GetString(nameof(PhotoDatasetKeep));
    public static string PhotoDatasetDisable => GetString(nameof(PhotoDatasetDisable));
    public static string PhotoDatasetDeleteQuestion => GetString(nameof(PhotoDatasetDeleteQuestion));
    public static string PhotoDatasetFailed => GetString(nameof(PhotoDatasetFailed));
    public static string OpenSourceLicenses => GetString(nameof(OpenSourceLicenses));
    public static string AppVersionFormat => GetString(nameof(AppVersionFormat));
    public static string AboutLegal => GetString(nameof(AboutLegal));
    public static string LicenseOpenHint => GetString(nameof(LicenseOpenHint));
    public static string LicenseVersionFormat => GetString(nameof(LicenseVersionFormat));
    public static string LicenseSpdxFormat => GetString(nameof(LicenseSpdxFormat));
    public static string LicenseAdditionalNotices => GetString(nameof(LicenseAdditionalNotices));
    public static string LicensesLoadFailed => GetString(nameof(LicensesLoadFailed));
    public static string LicensesRetry => GetString(nameof(LicensesRetry));
    public static string GameMaterial => GetString(nameof(GameMaterial));
    public static string ContentLanguage => GetString(nameof(ContentLanguage));
    public static string ContentLanguageGerman => GetString(nameof(ContentLanguageGerman));
    public static string GameMaterialHint => GetString(nameof(GameMaterialHint));
    public static string TransferShare => GetString(nameof(TransferShare));
    public static string TransferImport => GetString(nameof(TransferImport));
    public static string TransferExportOne => GetString(nameof(TransferExportOne));
    public static string TransferExportMany => GetString(nameof(TransferExportMany));
    public static string TransferExportTitle => GetString(nameof(TransferExportTitle));
    public static string TransferPickFile => GetString(nameof(TransferPickFile));
    public static string TransferResolveGroup => GetString(nameof(TransferResolveGroup));
    public static string TransferMerge => GetString(nameof(TransferMerge));
    public static string TransferSplit => GetString(nameof(TransferSplit));
    public static string TransferMapPlayer => GetString(nameof(TransferMapPlayer));
    public static string TransferNewGame => GetString(nameof(TransferNewGame));
    public static string TransferResolveGame => GetString(nameof(TransferResolveGame));
    public static string TransferGameCreated => GetString(nameof(TransferGameCreated));
    public static string TransferGameMatched => GetString(nameof(TransferGameMatched));
    public static string TransferPreview => GetString(nameof(TransferPreview));
    public static string TransferCommit => GetString(nameof(TransferCommit));
    public static string TransferSuccess => GetString(nameof(TransferSuccess));
    public static string TransferResultPresentationFailed => GetString(nameof(TransferResultPresentationFailed));
    public static string TransferUpdateRequired => GetString(nameof(TransferUpdateRequired));
    public static string TransferFailed => GetString(nameof(TransferFailed));
    public static string TransferPreviewFormat => GetString(nameof(TransferPreviewFormat));
    private static readonly ResourceManager ResourceManager =
        new("BoardgameTracker.App.Resources.Localization.AppResources",
            typeof(AppResources).Assembly);

    public static string SpecialCardUsageHint => GetString(nameof(SpecialCardUsageHint));
    public static string SpecialCardManagementTitle => GetString(nameof(SpecialCardManagementTitle));
    public static string SelectedSymbol => GetString(nameof(SelectedSymbol));
    public static string NewSpecialCard => GetString(nameof(NewSpecialCard));
    public static string EditSpecialCard => GetString(nameof(EditSpecialCard));
    public static string SpecialCardName => GetString(nameof(SpecialCardName));
    public static string ShowArchivedCards => GetString(nameof(ShowArchivedCards));
    public static string ArchiveCard => GetString(nameof(ArchiveCard));
    public static string UnarchiveCard => GetString(nameof(UnarchiveCard));
    public static string SpecialCardNameValidation => GetString(nameof(SpecialCardNameValidation));
    public static string SpecialCardOperationFailed => GetString(nameof(SpecialCardOperationFailed));
    public static string NoSpecialCards => GetString(nameof(NoSpecialCards));
    public static string SelectCardSymbol => GetString(nameof(SelectCardSymbol));
    public static string NoCardSymbol => GetString(nameof(NoCardSymbol));
    public static string SymbolPositionFormat => GetString(nameof(SymbolPositionFormat));
    public static string EditSpecialCardAction => GetString(nameof(EditSpecialCardAction));
    public static string CardSymbolAfrica => GetString(nameof(CardSymbolAfrica));
    public static string CardSymbolAmerica => GetString(nameof(CardSymbolAmerica));
    public static string CardSymbolAsia => GetString(nameof(CardSymbolAsia));
    public static string CardSymbolAustralia => GetString(nameof(CardSymbolAustralia));
    public static string CardSymbolEurope => GetString(nameof(CardSymbolEurope));
    public static string CardSymbolBear => GetString(nameof(CardSymbolBear));
    public static string CardSymbolBird => GetString(nameof(CardSymbolBird));
    public static string CardSymbolHerbivore => GetString(nameof(CardSymbolHerbivore));
    public static string CardSymbolPettingAnimal => GetString(nameof(CardSymbolPettingAnimal));
    public static string CardSymbolPredator => GetString(nameof(CardSymbolPredator));
    public static string CardSymbolPrimate => GetString(nameof(CardSymbolPrimate));
    public static string CardSymbolReptile => GetString(nameof(CardSymbolReptile));
    public static string CardSymbolSeaAnimal => GetString(nameof(CardSymbolSeaAnimal));
    public static string CardSymbolScience => GetString(nameof(CardSymbolScience));

    public static string ScoringInputHelpTitle => GetString(nameof(ScoringInputHelpTitle));
    public static string NumberWheelHint => GetString(nameof(NumberWheelHint));
    public static string SuggestedValue => GetString(nameof(SuggestedValue));
    public static string ScorePreview => GetString(nameof(ScorePreview));
    public static string NumberWheelConfirmationHint => GetString(nameof(NumberWheelConfirmationHint));

    public static string ArkNovaSettingsTitle => GetString(nameof(ArkNovaSettingsTitle));
    public static string CaptureReputation => GetString(nameof(CaptureReputation));
    public static string CaptureReputationHint => GetString(nameof(CaptureReputationHint));
    public static string OldScoringDisplay => GetString(nameof(OldScoringDisplay));
    public static string OldScoringDisplayHint => GetString(nameof(OldScoringDisplayHint));
    public static string Result => GetString(nameof(Result));

    public static string SetColorForGameFormat => GetString(nameof(SetColorForGameFormat));
    public static string NoPlayerColor => GetString(nameof(NoPlayerColor));

    public static string Back =>
        GetString(nameof(Back));

    public static string Groups =>
        GetString(nameof(Groups));

    public static string NoGroupsYet =>
        GetString(nameof(NoGroupsYet));

    public static string NewGroup =>
        GetString(nameof(NewGroup));

    public static string CreateFirstGroupHint =>
        GetString(nameof(CreateFirstGroupHint));

    public static string CreateGroup =>
        GetString(nameof(CreateGroup));

    public static string CreateGroupHint =>
        GetString(nameof(CreateGroupHint));

    public static string GroupName =>
        GetString(nameof(GroupName));

    public static string GroupNamePlaceholder =>
        GetString(nameof(GroupNamePlaceholder));

    public static string NewPlayer =>
        GetString(nameof(NewPlayer));

    public static string PlayerNamePlaceholder =>
        GetString(nameof(PlayerNamePlaceholder));

    public static string Guest =>
        GetString(nameof(Guest));

    public static string AddPlayer =>
        GetString(nameof(AddPlayer));

    public static string NoAvailablePlayers =>
        GetString(nameof(NoAvailablePlayers));

    public static string GroupPlayers =>
        GetString(nameof(GroupPlayers));

    public static string DefaultOrderHint =>
        GetString(nameof(DefaultOrderHint));

    public static string NoPlayersYet =>
        GetString(nameof(NoPlayersYet));

    public static string EnterPlayerName =>
        GetString(nameof(EnterPlayerName));

    public static string LoadPlayersFailed =>
        GetString(nameof(LoadPlayersFailed));

    public static string SaveGroupFailed =>
        GetString(nameof(SaveGroupFailed));

    public static string LoadGroupsFailed =>
        GetString(nameof(LoadGroupsFailed));

    public static string Save =>
        GetString(nameof(Save));

    public static string Ok =>
        GetString(nameof(Ok));

    public static string AddExistingPlayer =>
        GetString(nameof(AddExistingPlayer));

    public static string SelectPlayer =>
        GetString(nameof(SelectPlayer));

    public static string EditGroup =>
        GetString(nameof(EditGroup));

    public static string EditGroupHint =>
        GetString(nameof(EditGroupHint));

    public static string EditGroupPlayersHint =>
        GetString(nameof(EditGroupPlayersHint));

    public static string GroupNotFound =>
        GetString(nameof(GroupNotFound));

    public static string LoadGroupFailed =>
        GetString(nameof(LoadGroupFailed));

    public static string LastPlayedFormat =>
        GetString(nameof(LastPlayedFormat));

    public static string NeverPlayed =>
        GetString(nameof(NeverPlayed));

    public static string Initializing =>
        GetString(nameof(Initializing));

    public static string StartupErrorTitle =>
        GetString(nameof(StartupErrorTitle));

    public static string StartupErrorMessage =>
        GetString(nameof(StartupErrorMessage));

    public static string Retry =>
        GetString(nameof(Retry));

    public static string TechnicalDetails =>
        GetString(nameof(TechnicalDetails));

    public static string Archived =>
        GetString(nameof(Archived));

    public static string ArchiveHint =>
        GetString(nameof(ArchiveHint));

    public static string PrepareGame =>
        GetString(nameof(PrepareGame));

    public static string DetermineStartingPlayer =>
        GetString(nameof(DetermineStartingPlayer));

    public static string DrawZooPlans =>
        GetString(nameof(DrawZooPlans));

    public static string RotateOrder =>
        GetString(nameof(RotateOrder));

    public static string ChooseColor =>
        GetString(nameof(ChooseColor));

    public static string StartGame =>
        GetString(nameof(StartGame));

    public static string RunningGame =>
        GetString(nameof(RunningGame));

    public static string EndGame =>
        GetString(nameof(EndGame));

    public static string Discard =>
        GetString(nameof(Discard));

    public static string Scoring =>
        GetString(nameof(Scoring));

    public static string ScoringPlaceholder =>
        GetString(nameof(ScoringPlaceholder));

    public static string NoPreviousGameSession =>
        GetString(nameof(NoPreviousGameSession));

    public static string GroupNotFoundForPreparation =>
        GetString(nameof(GroupNotFoundForPreparation));

    public static string ArchivedGroupCannotStart =>
        GetString(nameof(ArchivedGroupCannotStart));

    public static string ArkNovaPlayerCountError =>
        GetString(nameof(ArkNovaPlayerCountError));

    public static string LoadPreparationFailed =>
        GetString(nameof(LoadPreparationFailed));

    public static string StartGameFailed =>
        GetString(nameof(StartGameFailed));

    public static string PreviousGameSessionFormat =>
        GetString(nameof(PreviousGameSessionFormat));

    public static string Blue =>
        GetString(nameof(Blue));

    public static string Yellow =>
        GetString(nameof(Yellow));

    public static string Red =>
        GetString(nameof(Red));

    public static string Black =>
        GetString(nameof(Black));

    public static string StartValidationTitle =>
        GetString(nameof(StartValidationTitle));

    public static string UniqueColorsRequired =>
        GetString(nameof(UniqueColorsRequired));

    public static string ZooPlanSelectionRequired =>
        GetString(nameof(ZooPlanSelectionRequired));

    public static string RunningGameSessionNotFound =>
        GetString(nameof(RunningGameSessionNotFound));

    public static string LoadRunningGameSessionFailed =>
        GetString(nameof(LoadRunningGameSessionFailed));

    public static string PauseGame => GetString(nameof(PauseGame));
    public static string ResumeGame => GetString(nameof(ResumeGame));
    public static string ChangePauseFailed => GetString(nameof(ChangePauseFailed));

    public static string AdministrationFormat => GetString(nameof(AdministrationFormat));
    public static string StartTimer => GetString(nameof(StartTimer));
    public static string ResetTimer => GetString(nameof(ResetTimer));

    public static string DurationHoursFormat =>
        GetString(nameof(DurationHoursFormat));

    public static string DurationMinutesFormat =>
        GetString(nameof(DurationMinutesFormat));

    public static string EndGameFailed =>
        GetString(nameof(EndGameFailed));

    public static string DiscardGameFailed =>
        GetString(nameof(DiscardGameFailed));

    public static string DiscardGameTitle =>
        GetString(nameof(DiscardGameTitle));

    public static string DiscardGameMessage =>
        GetString(nameof(DiscardGameMessage));

    public static string Cancel =>
        GetString(nameof(Cancel));

    public static string ZooPlanFormat =>
        GetString(nameof(ZooPlanFormat));

    public static string MoveUp =>
        GetString(nameof(MoveUp));

    public static string MoveDown =>
        GetString(nameof(MoveDown));

    public static string Remove =>
        GetString(nameof(Remove));

    public static string Games => GetString(nameof(Games));
    public static string History => GetString(nameof(History));
    public static string HistoryHint => GetString(nameof(HistoryHint));
    public static string Settings => GetString(nameof(Settings));
    public static string ArkNova => GetString(nameof(ArkNova));
    public static string SupportedGame => GetString(nameof(SupportedGame));
    public static string GameCatalogHint => GetString(nameof(GameCatalogHint));
    public static string AppSettingsTitle => GetString(nameof(AppSettingsTitle));
    public static string GameSettings => GetString(nameof(GameSettings));
    public static string GameSettingsHint => GetString(nameof(GameSettingsHint));
    public static string ActiveGame => GetString(nameof(ActiveGame));
    public static string AddSpecialCard => GetString(nameof(AddSpecialCard));
    public static string SpecialCards => GetString(nameof(SpecialCards));
    public static string ScoringReputationFormat => GetString(nameof(ScoringReputationFormat));
    public static string SpecialCardAvailable => GetString(nameof(SpecialCardAvailable));
    public static string SpecialCardAlreadyAssigned => GetString(nameof(SpecialCardAlreadyAssigned));
    public static string SpecialCardAssignedHere => GetString(nameof(SpecialCardAssignedHere));
    public static string SpecialCardPickerTitleFormat => GetString(nameof(SpecialCardPickerTitleFormat));
    public static string SpecialCardMultipleTitle => GetString(nameof(SpecialCardMultipleTitle));
    public static string SpecialCardMultipleMessageFormat => GetString(nameof(SpecialCardMultipleMessageFormat));
    public static string Yes => GetString(nameof(Yes));
    public static string Close => GetString(nameof(Close));
    public static string DiscardScoringTitle => GetString(nameof(DiscardScoringTitle));
    public static string DiscardScoringMessage => GetString(nameof(DiscardScoringMessage));
    public static string DiscardScoringFailed => GetString(nameof(DiscardScoringFailed));

    public static string SaveCorrection => GetString(nameof(SaveCorrection));
    public static string CompleteScoring => GetString(nameof(CompleteScoring));
    public static string DeleteGameSession => GetString(nameof(DeleteGameSession));
    public static string DeleteGameSessionTitle => GetString(nameof(DeleteGameSessionTitle));
    public static string DeleteGameSessionMessage => GetString(nameof(DeleteGameSessionMessage));
    public static string HistoryGameFilter => GetString(nameof(HistoryGameFilter));
    public static string HistoryGroupFilter => GetString(nameof(HistoryGroupFilter));
    public static string HistoryAllGames => GetString(nameof(HistoryAllGames));
    public static string HistoryAllGroups => GetString(nameof(HistoryAllGroups));
    public static string HistoryEmpty => GetString(nameof(HistoryEmpty));
    public static string HistoryDeleteFailed => GetString(nameof(HistoryDeleteFailed));
    public static string HistoryLoadFailed => GetString(nameof(HistoryLoadFailed));
    public static string HistoryOpenFailed => GetString(nameof(HistoryOpenFailed));
    public static string CorrectionInvalid => GetString(nameof(CorrectionInvalid));
    public static string CorrectionFailed => GetString(nameof(CorrectionFailed));
    public static string NavigationAfterSaveFailed => GetString(nameof(NavigationAfterSaveFailed));
    public static string AttractivenessValidation => GetString(nameof(AttractivenessValidation));
    public static string ConservationValidation => GetString(nameof(ConservationValidation));
    public static string ReputationValidation => GetString(nameof(ReputationValidation));

    public static string ScoringNotFound => GetString(nameof(ScoringNotFound));
    public static string ScoringLoadFailed => GetString(nameof(ScoringLoadFailed));
    public static string ScoreNameFormat => GetString(nameof(ScoreNameFormat));
    public static string RawScoreFormat => GetString(nameof(RawScoreFormat));
    public static string PlaceFormat => GetString(nameof(PlaceFormat));
    public static string ResultReputationFormat => GetString(nameof(ResultReputationFormat));
    public static string PointsFormat => GetString(nameof(PointsFormat));
    public static string TieInvalid => GetString(nameof(TieInvalid));
    public static string CalculatedPoints => GetString(nameof(CalculatedPoints));
    public static string OptionalValue => GetString(nameof(OptionalValue));
    public static string OptionalReputation => GetString(nameof(OptionalReputation));
    public static string PhotoRecognition => GetString(nameof(PhotoRecognition));
    public static string PhotoRecognitionPending => GetString(nameof(PhotoRecognitionPending));

    public static string Done => GetString(nameof(Done));
    public static string Reputation => GetString(nameof(Reputation));
    public static string Attractiveness => GetString(nameof(Attractiveness));
    public static string Conservation => GetString(nameof(Conservation));

    public static string ResolveTies => GetString(nameof(ResolveTies));
    public static string ResolveTiesHint => GetString(nameof(ResolveTiesHint));
    public static string SaveScoring => GetString(nameof(SaveScoring));

    public static string AppearanceTheme => GetString(nameof(AppearanceTheme));
    public static string ThemeDeepForest => GetString(nameof(ThemeDeepForest));
    public static string ThemeRoyalBlue => GetString(nameof(ThemeRoyalBlue));
    public static string ThemeDarkTfm => GetString(nameof(ThemeDarkTfm));
    public static string ThemeDark => GetString(nameof(ThemeDark));
    public static string HistoryFilterSelectedFormat => GetString(nameof(HistoryFilterSelectedFormat));
    public static string HistoryFilterFormat => GetString(nameof(HistoryFilterFormat));
    public static string ZooPlanSelected => GetString(nameof(ZooPlanSelected));

    public static string PlayerColorGreen => GetString(nameof(PlayerColorGreen));
    public static string PlayerColorWhite => GetString(nameof(PlayerColorWhite));
    public static string PlayerColorOrange => GetString(nameof(PlayerColorOrange));
    public static string PlayerColorBrown => GetString(nameof(PlayerColorBrown));
    public static string PlayerColorPurple => GetString(nameof(PlayerColorPurple));
    public static string PlayerColorPink => GetString(nameof(PlayerColorPink));
    public static string PlayerColorTurquoise => GetString(nameof(PlayerColorTurquoise));
    public static string PlayerColorGray => GetString(nameof(PlayerColorGray));

    public static string PreviousGameSection => GetString(nameof(PreviousGameSection));
    public static string PreviousGameWinnerFormat => GetString(nameof(PreviousGameWinnerFormat));
    public static string GroupNameExample => GetString(nameof(GroupNameExample));
    public static string PlayerNameExample => GetString(nameof(PlayerNameExample));
    public static string PlayerNameLabel => GetString(nameof(PlayerNameLabel));
    public static string NewPlayerInline => GetString(nameof(NewPlayerInline));
    public static string AddExistingPlayerAction => GetString(nameof(AddExistingPlayerAction));

    public static string SelectExistingPlayerTitle => GetString(nameof(SelectExistingPlayerTitle));

    private static string GetString(string key)
        => ResourceManager.GetString(key, CultureInfo.CurrentUICulture)
        ?? throw new InvalidOperationException(
            $"Localization resource '{key}' was not found.");
    public static string Players => GetString(nameof(Players));
    public static string Guests => GetString(nameof(Guests));
    public static string EditPlayer => GetString(nameof(EditPlayer));
    public static string EditResult => GetString(nameof(EditResult));
    public static string PlayerCreatedFormat => GetString(nameof(PlayerCreatedFormat));
    public static string PlayerLastPlayedFormat => GetString(nameof(PlayerLastPlayedFormat));
    public static string PlayerNoGameSession => GetString(nameof(PlayerNoGameSession));
    public static string PlayersEmpty => GetString(nameof(PlayersEmpty));
    public static string PlayersLoadFailed => GetString(nameof(PlayersLoadFailed));
    public static string PlayerSaveFailed => GetString(nameof(PlayerSaveFailed));
    public static string PlayerNavigationFailed => GetString(nameof(PlayerNavigationFailed));
    public static string PlayerNameRequired => GetString(nameof(PlayerNameRequired));
    public static string PlayersInfo => GetString(nameof(PlayersInfo));
    public static string PhotoTake => GetString(nameof(PhotoTake));
    public static string PhotoChoose => GetString(nameof(PhotoChoose));
    public static string PhotoReviewTitle => GetString(nameof(PhotoReviewTitle));
    public static string PhotoReviewHint => GetString(nameof(PhotoReviewHint));
    public static string PhotoConfirm => GetString(nameof(PhotoConfirm));
    public static string PhotoConfidenceHigh => GetString(nameof(PhotoConfidenceHigh));
    public static string PhotoConfidenceMedium => GetString(nameof(PhotoConfidenceMedium));
    public static string PhotoConfidenceUncertain => GetString(nameof(PhotoConfidenceUncertain));
    public static string PhotoHelpTitle => GetString(nameof(PhotoHelpTitle));
    public static string PhotoHelpMessage => GetString(nameof(PhotoHelpMessage));
    public static string PhotoBoardNotRecognized => GetString(nameof(PhotoBoardNotRecognized));
    public static string PhotoAnalysisFailed => GetString(nameof(PhotoAnalysisFailed));
    public static string PhotoValuesInvalid => GetString(nameof(PhotoValuesInvalid));
    public static string Participants => GetString(nameof(Participants));
    public static string ChooseGames => GetString(nameof(ChooseGames));
    public static string RequiredGroupGame => GetString(nameof(RequiredGroupGame));
    public static string GroupGameUnavailable => GetString(nameof(GroupGameUnavailable));
    public static string GroupGameLocked => GetString(nameof(GroupGameLocked));
    public static string GroupArchiveLocked => GetString(nameof(GroupArchiveLocked));
    public static string DuplicateGroupTitle => GetString(nameof(DuplicateGroupTitle));
    public static string ReuseGroup => GetString(nameof(ReuseGroup));
    public static string ReactivateGroup => GetString(nameof(ReactivateGroup));
    public static string CreateAdditionalGroup => GetString(nameof(CreateAdditionalGroup));
    public static string FirstPlayerHint => GetString(nameof(FirstPlayerHint));
    public static string ShowArchived => GetString(nameof(ShowArchived));
    public static string ShowGuests => GetString(nameof(ShowGuests));
    public static string Play => GetString(nameof(Play));
    public static string ChooseExistingGroup => GetString(nameof(ChooseExistingGroup));
    public static string OpenGameSession => GetString(nameof(OpenGameSession));
    public static string PausedGameSession => GetString(nameof(PausedGameSession));
    public static string FirstGroupHint => GetString(nameof(FirstGroupHint));
    public static string NoGroupsForGame => GetString(nameof(NoGroupsForGame));
    public static string LoadGamesFailed => GetString(nameof(LoadGamesFailed));
    public static string GroupNavigationFailed => GetString(nameof(GroupNavigationFailed));
    public static string OpenGroupFailed => GetString(nameof(OpenGroupFailed));
    public static string MyGames => GetString(nameof(MyGames));
    public static string GameEnabled => GetString(nameof(GameEnabled));
    public static string GameDisabled => GetString(nameof(GameDisabled));
    public static string GameDisableBlocked => GetString(nameof(GameDisableBlocked));
    public static string MyGamesLoadFailed => GetString(nameof(MyGamesLoadFailed));
    public static string GameActivationSaveFailed => GetString(nameof(GameActivationSaveFailed));
}
