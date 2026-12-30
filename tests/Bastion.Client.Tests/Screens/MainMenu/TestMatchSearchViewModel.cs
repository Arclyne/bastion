using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications.Matchmaking;
using Bastion.Client.Networking.Rooms;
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

    public TestMatchSearchViewModel()
    {
        var session = new LoggedInSession(SessionToken, OwnNickname, PreferredLanguage);
        Func<MatchSearchViewModel> createViewModel = () => new MatchSearchViewModel(
            session,
            _matchmakingClient,
            _searchChoices,
            _timeProvider);
        _viewModel = InlineUiContext.CreateViewModel(createViewModel);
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
        _viewModel.OpenChoice();
        _viewModel.Sheet.SelectMode(PrivateRoomGameMode.FourPlayers);
        _viewModel.Sheet.SelectClock(TenMinutes);

        await _viewModel.ConfirmChoice();

        var expectedChoice = new RankedSearchChoice(RankedGameMode.FourPlayers, TenMinutes);
        Assert.Equal(expectedChoice, _matchmakingClient.StartedChoice);
    }

    [Fact]
    public async Task ConfirmChoice_NewChoice_SavesIt()
    {
        _viewModel.OpenChoice();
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
        _viewModel.OpenChoice();

        await _viewModel.ConfirmChoice();

        Assert.Equal(OwnNickname, _searchChoices.SavedNickname);
    }

    [Fact]
    public async Task ConfirmChoice_ChoiceSent_ClosesTheSheet()
    {
        _viewModel.OpenChoice();

        await _viewModel.ConfirmChoice();

        Assert.False(_viewModel.Sheet.IsOpen);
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
    public async Task StartSearch_ServerUnreachable_ShowsUnavailableStatus()
    {
        _matchmakingClient.StartSearchFailure = new ServerUnreachableException();

        await _viewModel.StartSearch();

        Assert.Equal(nameof(Strings.MatchSearchUnavailable), _viewModel.StatusKey);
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
    public async Task ClockTick_WhileSearching_ShowsElapsedTime()
    {
        await _viewModel.StartSearch();
        var elapsed = TimeSpan.FromSeconds(ElapsedSeconds);

        _timeProvider.Advance(elapsed);

        Assert.Equal(ExpectedElapsedText, _viewModel.ElapsedText);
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

    private async Task StartSearchListeningForMatchFound()
    {
        _viewModel.MatchFound += HandleMatchFound;
        await _viewModel.StartSearch();
    }

    private void HandleMatchFound(object? sender, MatchFoundEventArgs e)
    {
        _matchFoundCount++;
    }

    private void HandleUnfinishedMatchReported(object? sender, EventArgs e)
    {
        _unfinishedMatchReportCount++;
    }

    private async Task StartSearchWithPresenceRequest()
    {
        await _viewModel.StartSearch();
        _matchmakingClient.RaisePresenceRequested(_presenceWindow);
    }
}
