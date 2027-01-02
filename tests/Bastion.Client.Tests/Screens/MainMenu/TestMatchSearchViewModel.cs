using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications.Matchmaking;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu;

public sealed class TestMatchSearchViewModel : IDisposable
{
    private const string SessionToken = "session-token";
    private const string OwnNickname = "marta_muros";
    private const string RivalNickname = "leo_peon";
    private const short OwnEloRating = 1210;
    private const short RivalEloRating = 1000;
    private const byte OwnTurnOrder = 1;
    private const byte RivalTurnOrder = 2;
    private const string PreferredLanguage = "es-MX";
    private const string NotificationsUnavailableMessage = "The server has no callback channel for this session.";
    private const int OneReport = 1;
    private const string InRoomMessage = "The player is in a room.";
    private const string UnfinishedMatchMessage = "The player already takes part in an unfinished match.";
    private const string GuestAccountMessage = "A guest session cannot search a ranked match.";
    private const string ExpectedElapsedText = "00:18";
    private const int ElapsedSeconds = 18;
    private const int PresenceWindowSeconds = 60;
    private const int CountdownElapsedSeconds = 5;
    private const int ExpectedSecondsLeft = PresenceWindowSeconds - CountdownElapsedSeconds;
    private const int OneMatchFound = 1;
    private const int OneConfirmation = 1;
    private const int OneCancellation = 1;
    private const int MaximumAttempts = 3;
    private const int OneStart = 1;
    private const int TwoStarts = 2;
    private const int ThreeStarts = 3;
    private const int MaximumWaitSteps = 200;
    private const int WaitStepMilliseconds = 10;
    private const int NoActiveTimers = 0;
    private const int OneSave = 1;
    private const byte ThreeMinutes = 3;
    private const byte TenMinutes = 10;
    private const string InvalidChoiceMessage = "The chosen clock is not offered.";

    private static readonly DateTimeOffset _searchStartedAt = new(2026, 11, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly FoundMatchParticipant _own = new(OwnNickname, OwnEloRating, OwnTurnOrder);

    private static readonly FoundMatchParticipant _rival = new(
        RivalNickname,
        RivalEloRating,
        RivalTurnOrder);

    private static readonly FoundMatchParticipant[] _foundMatchParticipants = [_own, _rival];
    private static readonly TimeSpan _clockCorrection = TimeSpan.FromHours(1);
    private static readonly TimeSpan _slowSearchTime = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan _clockTick = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _halfSecond = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan _presenceWindow = TimeSpan.FromSeconds(PresenceWindowSeconds);
    private static readonly RankedSearchChoice _storedQuickChoice = new(RankedGameMode.Quick, ThreeMinutes);

    private readonly FakeMatchmakingClient _matchmakingClient = new();

    private readonly FakeSearchChoiceStore _searchChoices = new()
    {
        StoredChoice = _storedQuickChoice,
    };

    private readonly ManualTimeProvider _timeProvider = new(_searchStartedAt);
    private readonly MatchSearchViewModel _viewModel;
    private int _matchFoundCount;
    private int _unfinishedMatchReportCount;
    private int _ownRoomReportCount;
    private int _sessionEndedCount;
    private bool _wasSearchingWhenObserved;
    private string? _statusKeyWhenObserved;
    private bool _couldStartWhenObserved = true;
    private bool _couldCancelWhenObserved = true;
    private bool _wasDialogOpenWhenObserved;
    private bool _couldConfirmWhenObserved = true;
    private Task _restoration = Task.CompletedTask;

    public TestMatchSearchViewModel()
    {
        var session = new LoggedInSession(SessionToken, OwnNickname, PreferredLanguage);
        Func<MatchSearchViewModel> createViewModel = () => new MatchSearchViewModel(
            session,
            _matchmakingClient,
            _searchChoices,
            _timeProvider);
        _viewModel = InlineUiContext.CreateViewModel(createViewModel);
        _viewModel.OwnRoomReported += HandleOwnRoomReported;
        _viewModel.SessionEnded += HandleSessionEnded;
    }

    public void Dispose()
    {
        _viewModel.Dispose();
    }

    [Fact]
    public async Task StartSearch_Accepted_ShowsSearching()
    {
        await _viewModel.StartSearch();

        Assert.Equal(MatchSearchStage.Searching, _viewModel.Stage);
    }

    [Fact]
    public void Constructor_StoredChoice_DescribesStoredChoice()
    {
        string expectedText = RankedModes.Describe(_storedQuickChoice);

        Assert.Equal(expectedText, _viewModel.ChoiceText);
    }

    [Fact]
    public void OpenChoice_StoredChoice_PreselectsStoredChoice()
    {
        _viewModel.OpenChoice();

        RankedSearchChoice shownChoice = _viewModel.Sheet.GetChoice();
        Assert.Equal(_storedQuickChoice, shownChoice);
    }

    [Fact]
    public async Task ConfirmChoice_FourPlayersAndTenMinutes_SendsTheChoice()
    {
        OpenSettledChoice();
        _viewModel.Sheet.SelectMode(PrivateRoomGameMode.FourPlayers);
        _viewModel.Sheet.SelectClock(TenMinutes);

        await _viewModel.ConfirmChoice();

        var expectedChoice = new RankedSearchChoice(RankedGameMode.FourPlayers, TenMinutes);
        Assert.Equal(expectedChoice, _matchmakingClient.StartedChoice);
    }

    [Fact]
    public async Task ConfirmChoice_NewChoice_SavesIt()
    {
        OpenSettledChoice();
        _viewModel.Sheet.SelectClock(TenMinutes);

        await _viewModel.ConfirmChoice();

        var expectedChoice = new RankedSearchChoice(RankedGameMode.Quick, TenMinutes);
        (int Saves, RankedSearchChoice Stored) saved = (_searchChoices.SaveCount, _searchChoices.StoredChoice);
        Assert.Equal((OneSave, expectedChoice), saved);
    }

    [Fact]
    public void Constructor_StoredChoice_LoadsTheOwnAccountChoice()
    {
        Assert.Equal(OwnNickname, _searchChoices.LoadedNickname);
    }

    [Fact]
    public async Task ConfirmChoice_NewChoice_SavesItForTheOwnAccount()
    {
        OpenSettledChoice();

        await _viewModel.ConfirmChoice();

        Assert.Equal(OwnNickname, _searchChoices.SavedNickname);
    }

    [Fact]
    public async Task ConfirmChoice_ChoiceSent_ClosesTheSheet()
    {
        OpenSettledChoice();

        await _viewModel.ConfirmChoice();

        Assert.False(_viewModel.Sheet.IsOpen);
    }

    [Fact]
    public async Task ConfirmChoice_RightAfterOpening_KeepsTheSheetOpen()
    {
        _viewModel.OpenChoice();

        await _viewModel.ConfirmChoice();

        Assert.True(_viewModel.Sheet.IsOpen);
    }

    [Fact]
    public async Task ConfirmChoice_RightAfterOpening_SendsNothing()
    {
        _viewModel.OpenChoice();

        await _viewModel.ConfirmChoice();

        Assert.Null(_matchmakingClient.StartedChoice);
    }

    [Fact]
    public async Task ConfirmChoice_SheetClosed_SendsNothing()
    {
        await _viewModel.ConfirmChoice();

        Assert.Null(_matchmakingClient.StartedChoice);
    }

    [Fact]
    public async Task StartSearch_WithoutOpeningTheSheet_SendsStoredChoice()
    {
        await _viewModel.StartSearch();

        Assert.Equal(_storedQuickChoice, _matchmakingClient.StartedChoice);
    }

    [Fact]
    public async Task StartSearch_InvalidChoice_ShowsInvalidChoiceStatus()
    {
        var cause = new InvalidOperationException(InvalidChoiceMessage);
        _matchmakingClient.StartSearchFailure = new SearchRejectedException(SearchRejection.InvalidChoice, cause);

        await _viewModel.StartSearch();

        Assert.Equal(nameof(Strings.MatchSearchInvalidChoice), _viewModel.StatusKey);
    }

    [Fact]
    public async Task StartSearch_Accepted_DetailStartsWithTheChoice()
    {
        await _viewModel.StartSearch();

        Assert.StartsWith(_viewModel.ChoiceText, _viewModel.SearchDetail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartSearch_Accepted_DetailEndsWithRankedTag()
    {
        await _viewModel.StartSearch();

        Assert.EndsWith(Strings.MatchSearchRankedTag, _viewModel.SearchDetail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartSearch_NotificationsUnavailable_ShowsNotificationsStatus()
    {
        var cause = new InvalidOperationException(NotificationsUnavailableMessage);
        _matchmakingClient.StartSearchFailure = new SearchRejectedException(SearchRejection.NotificationsUnavailable, cause);

        await _viewModel.StartSearch();

        Assert.Equal(nameof(Strings.MatchSearchNotificationsUnavailable), _viewModel.StatusKey);
    }

    [Fact]
    public async Task StartSearch_UnfinishedMatch_ReportsTheUnfinishedMatch()
    {
        var cause = new InvalidOperationException(UnfinishedMatchMessage);
        _matchmakingClient.StartSearchFailure = new SearchRejectedException(SearchRejection.UnfinishedMatch, cause);
        _viewModel.UnfinishedMatchReported += HandleUnfinishedMatchReported;

        await _viewModel.StartSearch();

        Assert.Equal(OneReport, _unfinishedMatchReportCount);
    }

    [Fact]
    public async Task StartSearch_UnfinishedMatch_ShowsNoStatus()
    {
        var cause = new InvalidOperationException(UnfinishedMatchMessage);
        _matchmakingClient.StartSearchFailure = new SearchRejectedException(SearchRejection.UnfinishedMatch, cause);

        await _viewModel.StartSearch();

        Assert.False(_viewModel.HasStatus);
    }

    [Fact]
    public async Task StartSearch_UnfinishedMatch_CanSearchAgain()
    {
        var cause = new InvalidOperationException(UnfinishedMatchMessage);
        _matchmakingClient.StartSearchFailure = new SearchRejectedException(SearchRejection.UnfinishedMatch, cause);

        await _viewModel.StartSearch();

        Assert.True(_viewModel.CanStartSearch);
    }

    [Fact]
    public async Task StartSearch_InRoom_ReportsNoUnfinishedMatch()
    {
        var cause = new InvalidOperationException(InRoomMessage);
        _matchmakingClient.StartSearchFailure = new SearchRejectedException(SearchRejection.InRoom, cause);
        _viewModel.UnfinishedMatchReported += HandleUnfinishedMatchReported;

        await _viewModel.StartSearch();

        Assert.Equal(0, _unfinishedMatchReportCount);
    }

    [Fact]
    public async Task StartSearch_GuestAccount_ShowsRegisteredAccountsOnlyStatus()
    {
        var cause = new InvalidOperationException(GuestAccountMessage);
        _matchmakingClient.StartSearchFailure = new SearchRejectedException(SearchRejection.GuestAccount, cause);

        await _viewModel.StartSearch();

        Assert.Equal(nameof(Strings.RegisteredAccountsOnly), _viewModel.StatusKey);
    }

    [Fact]
    public async Task StartSearch_ServerUnreachable_AsksToCheckTheConnection()
    {
        _matchmakingClient.StartSearchFailure = new ServerUnreachableException();

        await _viewModel.StartSearch();

        Assert.Equal(nameof(Strings.MatchSearchServerUnreachable), _viewModel.StatusKey);
    }

    [Fact]
    public async Task StartSearch_ServerFails_AsksToTryAgain()
    {
        _matchmakingClient.StartSearchFailure = new ServerErrorException();

        await _viewModel.StartSearch();

        Assert.Equal(nameof(Strings.MatchSearchUnavailable), _viewModel.StatusKey);
    }

    [Fact]
    public async Task StartSearch_AnswerLost_SaysItIsUnconfirmed()
    {
        _matchmakingClient.StartSearchFailure = new ConnectionLostException();

        await _viewModel.StartSearch();

        Assert.Equal(nameof(Strings.MatchSearchUnconfirmed), _viewModel.StatusKey);
    }

    [Fact]
    public async Task StartSearch_InvalidSession_EndsTheSession()
    {
        _matchmakingClient.StartSearchFailure = new InvalidSessionException();

        await _viewModel.StartSearch();

        Assert.Equal(OneReport, _sessionEndedCount);
    }

    [Fact]
    public async Task StartSearch_InvalidSession_ShowsNoStatus()
    {
        _matchmakingClient.StartSearchFailure = new InvalidSessionException();

        await _viewModel.StartSearch();

        Assert.False(_viewModel.HasStatus);
    }

    [Fact]
    public async Task StartSearch_ServerUnreachable_KeepsTheSession()
    {
        _matchmakingClient.StartSearchFailure = new ServerUnreachableException();

        await _viewModel.StartSearch();

        Assert.Equal(0, _sessionEndedCount);
    }

    [Fact]
    public async Task StartSearch_InRoom_AsksToShowTheRoom()
    {
        var cause = new InvalidOperationException(InRoomMessage);
        _matchmakingClient.StartSearchFailure = new SearchRejectedException(SearchRejection.InRoom, cause);

        await _viewModel.StartSearch();

        Assert.Equal(OneReport, _ownRoomReportCount);
    }

    [Fact]
    public async Task ClearInRoomStatus_AfterInRoomRejection_LeavesNoStatus()
    {
        var cause = new InvalidOperationException(InRoomMessage);
        _matchmakingClient.StartSearchFailure = new SearchRejectedException(SearchRejection.InRoom, cause);
        await _viewModel.StartSearch();

        _viewModel.ClearInRoomStatus();

        Assert.False(_viewModel.HasStatus);
    }

    [Fact]
    public async Task ClearInRoomStatus_AnotherStatus_KeepsIt()
    {
        _matchmakingClient.StartSearchFailure = new ServerUnreachableException();
        await _viewModel.StartSearch();

        _viewModel.ClearInRoomStatus();

        Assert.Equal(nameof(Strings.MatchSearchServerUnreachable), _viewModel.StatusKey);
    }

    [Fact]
    public async Task ClearConnectionStatus_AfterDisconnection_LeavesNoStatus()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.RaiseDisconnected();

        _viewModel.ClearConnectionStatus();

        Assert.False(_viewModel.HasStatus);
    }

    [Fact]
    public async Task ClearConnectionStatus_AfterUnconfirmedStart_LeavesNoStatus()
    {
        _matchmakingClient.StartSearchFailure = new ConnectionLostException();
        await _viewModel.StartSearch();

        _viewModel.ClearConnectionStatus();

        Assert.False(_viewModel.HasStatus);
    }

    [Fact]
    public async Task ClearConnectionStatus_AnotherStatus_KeepsIt()
    {
        _matchmakingClient.StartSearchFailure = new ServerUnreachableException();
        await _viewModel.StartSearch();

        _viewModel.ClearConnectionStatus();

        Assert.Equal(nameof(Strings.MatchSearchServerUnreachable), _viewModel.StatusKey);
    }

    [Fact]
    public async Task StartSearch_InvalidChoice_ReportsNoRoom()
    {
        var cause = new InvalidOperationException(InvalidChoiceMessage);
        _matchmakingClient.StartSearchFailure = new SearchRejectedException(SearchRejection.InvalidChoice, cause);

        await _viewModel.StartSearch();

        Assert.Equal(0, _ownRoomReportCount);
    }

    [Fact]
    public async Task ConfirmChoice_AnotherMode_ShowsTheNewChoice()
    {
        OpenSettledChoice();
        _viewModel.Sheet.SelectMode(PrivateRoomGameMode.FourPlayers);

        await _viewModel.ConfirmChoice();

        Assert.Equal(RankedModes.Describe(_viewModel.Sheet.GetChoice()), _viewModel.ChoiceText);
    }

    [Fact]
    public async Task StartSearch_WaitingForTheAnswer_CannotStartAnother()
    {
        _matchmakingClient.StartSearchArrived = ObserveSearch;

        await _viewModel.StartSearch();

        Assert.False(_couldStartWhenObserved);
    }

    [Fact]
    public async Task CancelSearch_WaitingForTheAnswer_CannotCancelAgain()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchArrived = ObserveSearch;

        await _viewModel.CancelSearch();

        Assert.False(_couldCancelWhenObserved);
    }

    [Fact]
    public async Task MatchFound_PresenceDialogOpen_ClosesTheDialog()
    {
        await StartSearchWithPresenceRequest();

        _matchmakingClient.RaiseMatchFound(_foundMatchParticipants);

        Assert.False(_viewModel.IsPresenceDialogOpen);
    }

    [Fact]
    public async Task MatchFound_WhileSearching_StopsTheClock()
    {
        await _viewModel.StartSearch();

        _matchmakingClient.RaiseMatchFound(_foundMatchParticipants);

        Assert.Equal(NoActiveTimers, _timeProvider.CountActiveTimers());
    }

    [Fact]
    public async Task SearchEnded_PresenceDialogOpen_ClosesTheDialog()
    {
        await StartSearchWithPresenceRequest();

        _matchmakingClient.RaiseSearchEnded(SearchEndReason.PresenceExpired);

        Assert.False(_viewModel.IsPresenceDialogOpen);
    }

    [Fact]
    public async Task SearchEnded_WhileSearching_StopsTheClock()
    {
        await _viewModel.StartSearch();

        _matchmakingClient.RaiseSearchEnded(SearchEndReason.MatchCreationFailed);

        Assert.Equal(NoActiveTimers, _timeProvider.CountActiveTimers());
    }

    [Fact]
    public void PresenceRequested_NotSearching_OpensNoDialog()
    {
        _matchmakingClient.RaisePresenceRequested(_presenceWindow);

        Assert.False(_viewModel.IsPresenceDialogOpen);
    }

    [Fact]
    public async Task ClockTick_PartOfASecondLeft_CountsItAsAWholeSecond()
    {
        string expectedMessage = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchSearchPresenceMessageFormat,
            PresenceWindowSeconds);
        await StartSearchWithPresenceRequest();

        _timeProvider.Advance(_halfSecond);

        Assert.Equal(expectedMessage, _viewModel.PresenceMessage);
    }

    [Fact]
    public async Task OpenChoice_WhileSearching_KeepsTheSheetClosed()
    {
        await _viewModel.StartSearch();

        _viewModel.OpenChoice();

        Assert.False(_viewModel.Sheet.IsOpen);
    }

    [Fact]
    public async Task OpenChoice_AfterAFailedSearch_RemovesTheNotice()
    {
        _matchmakingClient.StartSearchFailure = new ServerErrorException();
        await _viewModel.StartSearch();

        _viewModel.OpenChoice();

        Assert.False(_viewModel.HasStatus);
    }

    [Fact]
    public async Task CancelSearch_InvalidSession_StopsSearching()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchFailure = new InvalidSessionException();

        await _viewModel.CancelSearch();

        Assert.False(_viewModel.IsSearching);
    }

    [Fact]
    public async Task CancelSearch_SecondTry_RemovesTheFirstNotice()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchFailure = new ConnectionLostException();
        await FinishThroughRetries(_viewModel.CancelSearch());
        _matchmakingClient.CancelSearchFailure = null;
        _matchmakingClient.CancelSearchArrived = ObserveSearch;

        await _viewModel.CancelSearch();

        Assert.Equal(string.Empty, _statusKeyWhenObserved);
    }

    [Fact]
    public async Task CancelSearch_InvalidSession_EndsTheSession()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchFailure = new InvalidSessionException();

        await _viewModel.CancelSearch();

        Assert.Equal(OneReport, _sessionEndedCount);
    }

    [Fact]
    public async Task ConfirmPresence_InvalidSession_EndsTheSession()
    {
        await StartSearchWithPresenceRequest();
        _matchmakingClient.ConfirmPresenceFailure = new InvalidSessionException();

        await _viewModel.ConfirmPresence();

        Assert.Equal(OneReport, _sessionEndedCount);
    }

    [Fact]
    public async Task ElapsedText_ClockCorrectedBackwards_KeepsCounting()
    {
        await _viewModel.StartSearch();
        _timeProvider.CorrectClock(-_clockCorrection);

        _timeProvider.Advance(TimeSpan.FromSeconds(ElapsedSeconds));

        Assert.Equal(ExpectedElapsedText, _viewModel.ElapsedText);
    }

    [Fact]
    public async Task PresenceMessage_ClockCorrectedBackwards_KeepsCounting()
    {
        await StartSearchWithPresenceRequest();
        _timeProvider.CorrectClock(-_clockCorrection);

        _timeProvider.Advance(TimeSpan.FromSeconds(CountdownElapsedSeconds));

        string secondsText = ExpectedSecondsLeft.ToString(CultureInfo.CurrentCulture);
        Assert.Contains(secondsText, _viewModel.PresenceMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartSearch_MatchFoundBeforeReply_KeepsMatchFound()
    {
        _matchmakingClient.ParticipantsFoundDuringStart = _foundMatchParticipants;

        await _viewModel.StartSearch();

        Assert.Equal(MatchSearchStage.MatchFound, _viewModel.Stage);
    }

    [Fact]
    public async Task MatchFound_WhileSearching_RaisesMatchFound()
    {
        await StartSearchListeningForMatchFound();

        _matchmakingClient.RaiseMatchFound(_foundMatchParticipants);

        Assert.Equal(OneMatchFound, _matchFoundCount);
    }

    [Fact]
    public async Task MatchFound_Twice_RaisesMatchFoundOnce()
    {
        await StartSearchListeningForMatchFound();
        _matchmakingClient.RaiseMatchFound(_foundMatchParticipants);

        _matchmakingClient.RaiseMatchFound(_foundMatchParticipants);

        Assert.Equal(OneMatchFound, _matchFoundCount);
    }

    [Fact]
    public async Task MatchFound_WhileSearching_StopsSearching()
    {
        await _viewModel.StartSearch();

        _matchmakingClient.RaiseMatchFound(_foundMatchParticipants);

        Assert.False(_viewModel.IsSearching);
    }

    [Fact]
    public async Task PresenceRequested_WhileSearching_OpensDialog()
    {
        await _viewModel.StartSearch();

        _matchmakingClient.RaisePresenceRequested(_presenceWindow);

        Assert.True(_viewModel.IsPresenceDialogOpen);
    }

    [Fact]
    public async Task ClockTick_PresenceDialogOpen_CountsDownSecondsLeft()
    {
        string expectedMessage = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchSearchPresenceMessageFormat,
            ExpectedSecondsLeft);
        await StartSearchWithPresenceRequest();
        var countdownElapsed = TimeSpan.FromSeconds(CountdownElapsedSeconds);

        _timeProvider.Advance(countdownElapsed);

        Assert.Equal(expectedMessage, _viewModel.PresenceMessage);
    }

    [Fact]
    public async Task ConfirmPresence_DialogOpen_SendsConfirmation()
    {
        await StartSearchWithPresenceRequest();

        await _viewModel.ConfirmPresence();

        Assert.Equal(OneConfirmation, _matchmakingClient.ConfirmPresenceCount);
    }

    [Fact]
    public async Task ConfirmPresence_DialogOpen_ClosesDialog()
    {
        await StartSearchWithPresenceRequest();

        await _viewModel.ConfirmPresence();

        Assert.False(_viewModel.IsPresenceDialogOpen);
    }

    [Fact]
    public async Task SearchEnded_PresenceExpired_ShowsExpiredStatus()
    {
        await _viewModel.StartSearch();

        _matchmakingClient.RaiseSearchEnded(SearchEndReason.PresenceExpired);

        Assert.Equal(nameof(Strings.MatchSearchPresenceExpired), _viewModel.StatusKey);
    }

    [Fact]
    public async Task SearchEnded_MatchCreationFailed_ShowsCreationFailedStatus()
    {
        await _viewModel.StartSearch();

        _matchmakingClient.RaiseSearchEnded(SearchEndReason.MatchCreationFailed);

        Assert.Equal(nameof(Strings.MatchSearchMatchCreationFailed), _viewModel.StatusKey);
    }

    [Fact]
    public async Task MatchTakenOver_WhileSearching_StopsSearching()
    {
        await _viewModel.StartSearch();

        _matchmakingClient.RaiseMatchTakenOver();

        Assert.False(_viewModel.IsSearching);
    }

    [Fact]
    public async Task MatchTakenOver_WhileSearching_SaysPlayContinuesElsewhere()
    {
        await _viewModel.StartSearch();

        _matchmakingClient.RaiseMatchTakenOver();

        Assert.Equal(nameof(Strings.MatchTakenOverTitle), _viewModel.StatusKey);
    }

    [Fact]
    public void MatchTakenOver_NotSearching_ShowsNoStatus()
    {
        _matchmakingClient.RaiseMatchTakenOver();

        Assert.False(_viewModel.HasStatus);
    }

    [Fact]
    public async Task Disconnected_WhileSearching_ShowsConnectionLostStatus()
    {
        await _viewModel.StartSearch();

        _matchmakingClient.RaiseDisconnected();

        Assert.Equal(nameof(Strings.MatchSearchConnectionLost), _viewModel.StatusKey);
    }

    [Fact]
    public async Task Disconnected_AfterMatchFound_KeepsMatchFound()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.RaiseMatchFound(_foundMatchParticipants);

        _matchmakingClient.RaiseDisconnected();

        Assert.Equal(MatchSearchStage.MatchFound, _viewModel.Stage);
    }

    [Fact]
    public async Task CancelSearch_WhileSearching_StopsSearching()
    {
        await _viewModel.StartSearch();

        await _viewModel.CancelSearch();

        Assert.False(_viewModel.IsSearching);
    }

    [Fact]
    public async Task CancelSearch_WhileSearching_SendsCancellation()
    {
        await _viewModel.StartSearch();

        await _viewModel.CancelSearch();

        Assert.Equal(OneCancellation, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task CancelSearch_WaitingForTheAnswer_KeepsThePanelOpen()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchArrived = ObserveSearch;

        await _viewModel.CancelSearch();

        Assert.True(_wasSearchingWhenObserved);
    }

    [Fact]
    public async Task CancelSearch_AnswerLost_KeepsSearching()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchFailure = new ConnectionLostException();

        await FinishThroughRetries(_viewModel.CancelSearch());

        Assert.True(_viewModel.IsSearching);
    }

    [Fact]
    public async Task CancelSearch_FirstAnswerLost_StopsSearching()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchFailure = new ConnectionLostException();
        Task cancelling = _viewModel.CancelSearch();
        await WaitUntilRetrying(cancelling);
        _matchmakingClient.CancelSearchFailure = null;

        await FinishThroughRetries(cancelling);

        Assert.False(_viewModel.IsSearching);
    }

    [Fact]
    public async Task CancelSearch_NeverAnswered_StopsAfterThreeAttempts()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchFailure = new ConnectionLostException();

        await FinishThroughRetries(_viewModel.CancelSearch());

        Assert.Equal(MaximumAttempts, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task CancelSearch_AnswerLost_AsksToTryAgain()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchFailure = new ConnectionLostException();

        await FinishThroughRetries(_viewModel.CancelSearch());

        Assert.Equal(nameof(Strings.MatchSearchCancelFailed), _viewModel.StatusKey);
    }

    [Fact]
    public async Task CancelSearch_AnswerLost_CanCancelAgain()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchFailure = new ConnectionLostException();

        await FinishThroughRetries(_viewModel.CancelSearch());

        Assert.True(_viewModel.CanCancelSearch);
    }

    [Fact]
    public async Task CancelSearch_SecondTryWorks_ClearsTheStatus()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchFailure = new ConnectionLostException();
        await FinishThroughRetries(_viewModel.CancelSearch());
        _matchmakingClient.CancelSearchFailure = null;

        await _viewModel.CancelSearch();

        Assert.False(_viewModel.HasStatus);
    }

    [Fact]
    public async Task CancelSearch_ConnectionDropsMeanwhile_KeepsTheConnectionStatus()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchArrived = _matchmakingClient.RaiseDisconnected;
        _matchmakingClient.CancelSearchFailure = new ConnectionLostException();

        await FinishThroughRetries(_viewModel.CancelSearch());

        Assert.Equal(nameof(Strings.MatchSearchConnectionLost), _viewModel.StatusKey);
    }

    [Fact]
    public async Task CancelSearch_MatchFoundMeanwhile_KeepsMatchFound()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchArrived = RaiseFoundMatch;

        await _viewModel.CancelSearch();

        Assert.Equal(MatchSearchStage.MatchFound, _viewModel.Stage);
    }

    [Fact]
    public async Task CancelSearch_AnswerLostAndMatchFound_ShowsNoStatus()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchArrived = RaiseFoundMatch;
        _matchmakingClient.CancelSearchFailure = new ConnectionLostException();

        await FinishThroughRetries(_viewModel.CancelSearch());

        Assert.False(_viewModel.HasStatus);
    }

    [Fact]
    public async Task StartSearch_AnswerLost_WithdrawsTheSearch()
    {
        _matchmakingClient.StartSearchFailure = new ConnectionLostException();

        await _viewModel.StartSearch();

        Assert.Equal(OneCancellation, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task StartSearch_AnswerLostTwice_WithdrawsTheSearchAgain()
    {
        _matchmakingClient.StartSearchFailure = new ConnectionLostException();
        _matchmakingClient.CancelSearchFailure = new ConnectionLostException();

        await FinishThroughRetries(_viewModel.StartSearch());

        Assert.Equal(MaximumAttempts, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task StartSearch_AnswerLostAndMatchFound_WithdrawsNothing()
    {
        _matchmakingClient.ParticipantsFoundDuringStart = _foundMatchParticipants;
        _matchmakingClient.StartSearchFailure = new ConnectionLostException();

        await _viewModel.StartSearch();

        Assert.Equal(0, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task StartSearch_ServerUnreachable_WithdrawsNothing()
    {
        _matchmakingClient.StartSearchFailure = new ServerUnreachableException();

        await _viewModel.StartSearch();

        Assert.Equal(0, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task ConfirmPresence_WaitingForTheAnswer_KeepsTheDialogOpen()
    {
        await StartSearchWithPresenceRequest();
        _matchmakingClient.ConfirmPresenceArrived = ObservePresenceDialog;

        await _viewModel.ConfirmPresence();

        Assert.True(_wasDialogOpenWhenObserved);
    }

    [Fact]
    public async Task ConfirmPresence_WaitingForTheAnswer_DisablesTheButton()
    {
        await StartSearchWithPresenceRequest();
        _matchmakingClient.ConfirmPresenceArrived = ObservePresenceDialog;

        await _viewModel.ConfirmPresence();

        Assert.False(_couldConfirmWhenObserved);
    }

    [Fact]
    public async Task ConfirmPresence_AnswerLost_KeepsTheDialogOpen()
    {
        await StartSearchWithPresenceRequest();
        _matchmakingClient.ConfirmPresenceFailure = new ConnectionLostException();

        await FinishThroughRetries(_viewModel.ConfirmPresence());

        Assert.True(_viewModel.CanConfirmPresence);
    }

    [Fact]
    public async Task ConfirmPresence_FirstAnswerLost_ClosesTheDialog()
    {
        await StartSearchWithPresenceRequest();
        _matchmakingClient.ConfirmPresenceFailure = new ConnectionLostException();
        Task confirming = _viewModel.ConfirmPresence();
        await WaitUntilRetrying(confirming);
        _matchmakingClient.ConfirmPresenceFailure = null;

        await FinishThroughRetries(confirming);

        Assert.False(_viewModel.IsPresenceDialogOpen);
    }

    [Fact]
    public async Task ConfirmPresence_SecondTryWorks_RemovesTheError()
    {
        await StartSearchWithPresenceRequest();
        _matchmakingClient.ConfirmPresenceFailure = new ConnectionLostException();
        await FinishThroughRetries(_viewModel.ConfirmPresence());
        _matchmakingClient.ConfirmPresenceFailure = null;

        await _viewModel.ConfirmPresence();

        Assert.False(_viewModel.HasPresenceError);
    }

    [Fact]
    public async Task ConfirmPresence_AnswerLost_AsksToTryAgain()
    {
        await StartSearchWithPresenceRequest();
        _matchmakingClient.ConfirmPresenceFailure = new ConnectionLostException();

        await FinishThroughRetries(_viewModel.ConfirmPresence());

        Assert.Equal(nameof(Strings.MatchSearchPresenceFailed), _viewModel.PresenceErrorKey);
    }

    [Fact]
    public async Task PresenceRequested_AfterAFailedAnswer_ShowsNoError()
    {
        await StartSearchWithPresenceRequest();
        _matchmakingClient.ConfirmPresenceFailure = new ConnectionLostException();
        await FinishThroughRetries(_viewModel.ConfirmPresence());

        _matchmakingClient.RaisePresenceRequested(_presenceWindow);

        Assert.False(_viewModel.HasPresenceError);
    }

    [Fact]
    public async Task ClockTick_WhileSearching_ShowsElapsedTime()
    {
        await _viewModel.StartSearch();
        var elapsed = TimeSpan.FromSeconds(ElapsedSeconds);

        _timeProvider.Advance(elapsed);

        Assert.Equal(ExpectedElapsedText, _viewModel.ElapsedText);
    }

    [Fact]
    public async Task ClockTick_JustBeforeTheSlowTime_KeepsTheChoice()
    {
        await _viewModel.StartSearch();

        _timeProvider.Advance(_slowSearchTime - _clockTick);

        Assert.StartsWith(_viewModel.ChoiceText, _viewModel.SearchDetail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ClockTick_SlowSearch_TellsItTakesLonger()
    {
        await _viewModel.StartSearch();

        _timeProvider.Advance(_slowSearchTime);

        Assert.Equal(Strings.MatchSearchSlowNotice, _viewModel.SearchDetail);
    }

    [Fact]
    public async Task ClockTick_WhileSearching_ShowsElapsedTimeInQueueTitle()
    {
        await _viewModel.StartSearch();
        var elapsed = TimeSpan.FromSeconds(ElapsedSeconds);

        _timeProvider.Advance(elapsed);

        Assert.EndsWith(ExpectedElapsedText, _viewModel.QueueTitle, StringComparison.Ordinal);
    }

    [Fact]
    public void IsSearchUnavailable_Idle_IsFalse()
    {
        bool isSearchUnavailable = _viewModel.IsSearchUnavailable;

        Assert.False(isSearchUnavailable);
    }

    [Fact]
    public async Task IsSearchUnavailable_WhileSearching_IsFalse()
    {
        await _viewModel.StartSearch();

        Assert.False(_viewModel.IsSearchUnavailable);
    }

    [Fact]
    public async Task IsSearchUnavailable_MatchFound_IsTrue()
    {
        await _viewModel.StartSearch();

        _matchmakingClient.RaiseMatchFound(_foundMatchParticipants);

        Assert.True(_viewModel.IsSearchUnavailable);
    }

    [Fact]
    public async Task Dispose_WhileSearching_StopsClock()
    {
        await _viewModel.StartSearch();

        _viewModel.Dispose();

        int activeTimers = _timeProvider.CountActiveTimers();
        Assert.Equal(NoActiveTimers, activeTimers);
    }

    [Fact]
    public void Dispose_Subscribed_RemovesNotificationHandlers()
    {
        _viewModel.Dispose();

        bool hasSubscribers = _matchmakingClient.HasSubscribers();
        Assert.False(hasSubscribers);
    }

    [Fact]
    public async Task RestoreSearch_InterruptedSearch_WithdrawsIt()
    {
        await InterruptSearch();

        await _viewModel.RestoreSearch();

        Assert.Equal(OneCancellation, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_WaitingForTheAnswer_TurnsTheSearchButtonOff()
    {
        await InterruptSearch();
        _matchmakingClient.CancelSearchArrived = ObserveSearch;

        await _viewModel.RestoreSearch();

        Assert.False(_couldStartWhenObserved);
    }

    [Fact]
    public async Task RestoreSearch_AnotherSearchAlreadyCancelled_SendsNothingElse()
    {
        await InterruptSearch();
        await _viewModel.StartSearch();
        await _viewModel.CancelSearch();

        await _viewModel.RestoreSearch();

        Assert.Equal(OneCancellation, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_RenewalNeverAnswered_WithdrawsItNextTime()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.StartSearchFailure = new ConnectionLostException();
        await FinishThroughRetries(_viewModel.RestoreSearch());

        await _viewModel.RestoreSearch();

        Assert.Equal(OneCancellation, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_WhileAFailedCancellation_RenewsTheSearchAfterwards()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchFailure = new ConnectionLostException();
        _matchmakingClient.CancelSearchArrived = RestoreMeanwhile;

        await FinishThroughRetries(_viewModel.CancelSearch());

        Assert.Equal(TwoStarts, _matchmakingClient.StartSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_AlreadyWithdrawn_SendsNothingElse()
    {
        await InterruptSearch();
        await _viewModel.RestoreSearch();

        await _viewModel.RestoreSearch();

        Assert.Equal(OneCancellation, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_WithdrawalNeverAnswered_WithdrawsItNextTime()
    {
        await InterruptSearch();
        _matchmakingClient.CancelSearchFailure = new ConnectionLostException();
        await FinishThroughRetries(_viewModel.RestoreSearch());
        _matchmakingClient.CancelSearchFailure = null;

        await _viewModel.RestoreSearch();

        Assert.Equal(MaximumAttempts + OneCancellation, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_NeverSearched_SendsNothing()
    {
        await _viewModel.RestoreSearch();

        Assert.Equal(0, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_LaterSearchCancelled_SendsNothingElse()
    {
        await InterruptSearch();
        await _viewModel.StartSearch();
        await _viewModel.CancelSearch();

        await _viewModel.RestoreSearch();

        Assert.Equal(OneCancellation, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_SearchingAgain_RenewsTheSearch()
    {
        await InterruptSearch();
        await _viewModel.StartSearch();

        await _viewModel.RestoreSearch();

        Assert.Equal(ThreeStarts, _matchmakingClient.StartSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_SearchingAgain_KeepsSearching()
    {
        await InterruptSearch();
        await _viewModel.StartSearch();

        await _viewModel.RestoreSearch();

        Assert.True(_viewModel.CanCancelSearch);
    }

    [Fact]
    public async Task RestoreSearch_MatchCreatedMeanwhile_ReportsTheUnfinishedMatch()
    {
        await _viewModel.StartSearch();
        RejectWithUnfinishedMatch();
        _viewModel.UnfinishedMatchReported += HandleUnfinishedMatchReported;

        await _viewModel.RestoreSearch();

        Assert.Equal(OneReport, _unfinishedMatchReportCount);
    }

    [Fact]
    public async Task RestoreSearch_MatchCreatedMeanwhile_StopsSearching()
    {
        await _viewModel.StartSearch();
        RejectWithUnfinishedMatch();

        await _viewModel.RestoreSearch();

        Assert.False(_viewModel.IsSearching);
    }

    [Fact]
    public async Task RestoreSearch_RejectedAfterAnotherCut_KeepsTheNoticeOfTheCut()
    {
        await _viewModel.StartSearch();
        RejectWithUnfinishedMatch();
        _matchmakingClient.StartSearchArrived = _matchmakingClient.RaiseDisconnected;

        await _viewModel.RestoreSearch();

        Assert.Equal(nameof(Strings.MatchSearchConnectionLost), _viewModel.StatusKey);
    }

    [Fact]
    public async Task RestoreSearch_RenewalNeverAnswered_SaysTheSearchWasCancelled()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.StartSearchFailure = new ConnectionLostException();

        await FinishThroughRetries(_viewModel.RestoreSearch());

        Assert.Equal(nameof(Strings.MatchSearchConnectionLost), _viewModel.StatusKey);
    }

    [Fact]
    public async Task RestoreSearch_RenewalNeverAnswered_WithdrawsTheSearchNextTime()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.StartSearchFailure = new ConnectionLostException();
        await FinishThroughRetries(_viewModel.RestoreSearch());

        await _viewModel.RestoreSearch();

        Assert.Equal(OneCancellation, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_InvalidSession_EndsTheSession()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.StartSearchFailure = new InvalidSessionException();

        await _viewModel.RestoreSearch();

        Assert.Equal(OneReport, _sessionEndedCount);
    }

    [Fact]
    public async Task RestoreSearch_WhileCancelling_RenewsNothing()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.CancelSearchArrived = RestoreMeanwhile;
        await _viewModel.CancelSearch();

        await _restoration;

        Assert.Equal(OneStart, _matchmakingClient.StartSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_FirstAnswerLost_KeepsSearching()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.StartSearchFailure = new ConnectionLostException();
        Task restoring = _viewModel.RestoreSearch();
        await WaitUntilRetrying(restoring);
        _matchmakingClient.StartSearchFailure = null;

        await FinishThroughRetries(restoring);

        Assert.True(_viewModel.IsSearching);
    }

    [Fact]
    public async Task RestoreSearch_AnotherCutWhileRenewing_WithdrawsTheSearch()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.StartSearchArrived = _matchmakingClient.RaiseDisconnected;

        await _viewModel.RestoreSearch();

        Assert.Equal(OneCancellation, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_SearchEndedWhileRenewing_WithdrawsTheRenewedSearch()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.StartSearchArrived = EndSearchWithoutPresence;

        await _viewModel.RestoreSearch();

        Assert.Equal(OneCancellation, _matchmakingClient.CancelSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_WhileStarting_RenewsTheSearchAfterwards()
    {
        _matchmakingClient.StartSearchArrived = RestoreOnce;

        await _viewModel.StartSearch();

        Assert.Equal(TwoStarts, _matchmakingClient.StartSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_WhileRestoring_StartsOverAfterwards()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.StartSearchArrived = RestoreOnce;

        await _viewModel.RestoreSearch();

        Assert.Equal(ThreeStarts, _matchmakingClient.StartSearchCount);
    }

    [Fact]
    public async Task RestoreSearch_SessionEndedWhileWithdrawing_EndsTheSession()
    {
        await InterruptSearch();
        _matchmakingClient.CancelSearchFailure = new InvalidSessionException();

        await _viewModel.RestoreSearch();

        Assert.Equal(OneReport, _sessionEndedCount);
    }

    private void OpenSettledChoice()
    {
        _viewModel.OpenChoice();
        _timeProvider.Advance(SearchChoiceSheetViewModel.PauseBeforeAnswer);
    }

    private async Task StartSearchListeningForMatchFound()
    {
        _viewModel.MatchFound += HandleMatchFound;
        await _viewModel.StartSearch();
    }

    private void HandleMatchFound(object? sender, MatchFoundEventArgs e)
    {
        _matchFoundCount++;
    }

    private void ObserveSearch()
    {
        _wasSearchingWhenObserved = _viewModel.IsSearching;
        _statusKeyWhenObserved = _viewModel.StatusKey;
        _couldStartWhenObserved = _viewModel.CanStartSearch;
        _couldCancelWhenObserved = _viewModel.CanCancelSearch;
    }

    private void ObservePresenceDialog()
    {
        _wasDialogOpenWhenObserved = _viewModel.IsPresenceDialogOpen;
        _couldConfirmWhenObserved = _viewModel.CanConfirmPresence;
    }

    private void HandleOwnRoomReported(object? sender, EventArgs e)
    {
        _ownRoomReportCount++;
    }

    private void HandleSessionEnded(object? sender, EventArgs e)
    {
        _sessionEndedCount++;
    }

    private void HandleUnfinishedMatchReported(object? sender, EventArgs e)
    {
        _unfinishedMatchReportCount++;
    }

    private void RejectWithUnfinishedMatch()
    {
        var cause = new InvalidOperationException(UnfinishedMatchMessage);
        _matchmakingClient.StartSearchFailure = new SearchRejectedException(SearchRejection.UnfinishedMatch, cause);
    }

    private void RestoreMeanwhile()
    {
        _restoration = _viewModel.RestoreSearch();
    }

    private void RestoreOnce()
    {
        _matchmakingClient.StartSearchArrived = null;
        _restoration = _viewModel.RestoreSearch();
    }

    private void EndSearchWithoutPresence()
    {
        _matchmakingClient.RaiseSearchEnded(SearchEndReason.PresenceExpired);
    }

    private async Task InterruptSearch()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.RaiseDisconnected();
    }

    private void RaiseFoundMatch()
    {
        _matchmakingClient.RaiseMatchFound(_foundMatchParticipants);
    }

    private async Task FinishThroughRetries(Task step)
    {
        for (int attempt = 1; attempt < MaximumAttempts && !step.IsCompleted; attempt++)
        {
            await WaitUntilRetrying(step);
            _timeProvider.Advance(MatchSearchViewModel.RetryDelay);
        }

        await step;
    }

    private async Task WaitUntilRetrying(Task step)
    {
        for (int wait = 0; wait < MaximumWaitSteps && !step.IsCompleted && !IsRetryScheduled(); wait++)
        {
            await Task.Delay(WaitStepMilliseconds, TestContext.Current.CancellationToken);
        }
    }

    private bool IsRetryScheduled()
    {
        return _timeProvider.ListActiveSchedules().Any(schedule => schedule.DueTime == MatchSearchViewModel.RetryDelay);
    }

    private async Task StartSearchWithPresenceRequest()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.RaisePresenceRequested(_presenceWindow);
    }
}
