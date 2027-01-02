using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Screens.Matches.Abandonment;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Matches;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

public sealed class TestMatchAbandonmentViewModel : IDisposable
{
    private const int OtherMatchId = 40;
    private const int OneStateRequest = 1;
    private const int NoStateRequests = 0;
    private const int OneSessionEnd = 1;
    private const int NoSessionEnds = 0;
    private const short OwnInitialElo = 1210;
    private const short OwnFinalElo = 1190;
    private const int EloLoss = 20;
    private const byte LastOfFourPlacement = 4;
    private const int ThreePlayersLeft = 3;
    private const short GainedFinalElo = 1215;
    private const int EloGain = 5;
    private const byte SecondOfFourPlacement = 2;
    private const int NoPlayersLeft = 0;
    private const int OneGameExitRequest = 1;
    private const int NoGameExitRequests = 0;
    private const int NoPreviews = 0;
    private const int OnePreview = 1;
    private const int OneAbandonment = 1;

    private static readonly DateTimeOffset _startedAt = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _departureNoticeDuration = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan _previewWait = TimeSpan.FromSeconds(5);

    private readonly FakeMatchClient _matchClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly MatchPlayViewModel _matchPlay;
    private readonly MatchAbandonmentViewModel _viewModel;
    private int _stateRequestCount;
    private int _sessionEndCount;
    private int _gameExitRequestCount;

    public TestMatchAbandonmentViewModel()
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
        Func<MatchPlayViewModel> createMatchPlay = () => new MatchPlayViewModel(
            joinedMatch,
            _matchClient,
            _timeProvider);
        _matchPlay = InlineUiContext.CreateViewModel(createMatchPlay);
        Func<MatchAbandonmentViewModel> createViewModel = () => new MatchAbandonmentViewModel(
            joinedMatch,
            _matchPlay,
            _matchClient,
            _timeProvider);
        _viewModel = InlineUiContext.CreateViewModel(createViewModel);
    }

    public void Dispose()
    {
        _viewModel.Dispose();
        _matchPlay.Dispose();
    }

    [Fact]
    public async Task AbandonMatch_Accepted_AbandonsJoinedMatch()
    {
        await _viewModel.AbandonMatch();

        Assert.Equal(JoinedMatchSampleFactory.MatchId, _matchClient.LastAbandonedMatchId);
    }

    [Fact]
    public async Task AbandonMatch_Accepted_AsksForTheResult()
    {
        _matchPlay.StateRequested += HandleStateRequested;

        await _viewModel.AbandonMatch();

        Assert.Equal(OneStateRequest, _stateRequestCount);
    }

    [Fact]
    public async Task AbandonMatch_MatchAlreadyOver_AsksForTheResult()
    {
        _matchPlay.StateRequested += HandleStateRequested;
        _matchClient.AbandonFailure = new MatchNotJoinedException();

        await _viewModel.AbandonMatch();

        Assert.Equal(OneStateRequest, _stateRequestCount);
    }

    [Theory]
    [InlineData(typeof(ConnectionLostException))]
    [InlineData(typeof(ServerErrorException))]
    public async Task AbandonMatch_NoClearAnswer_AsksForTheState(Type failureType)
    {
        _matchPlay.StateRequested += HandleStateRequested;
        _matchClient.AbandonFailure = CreateAbandonFailure(failureType);

        await _viewModel.AbandonMatch();

        Assert.Equal(OneStateRequest, _stateRequestCount);
    }

    [Theory]
    [InlineData(typeof(ConnectionLostException))]
    [InlineData(typeof(ServerErrorException))]
    public async Task AbandonMatch_NoClearAnswer_ShowsAbandonFailed(Type failureType)
    {
        _matchClient.AbandonFailure = CreateAbandonFailure(failureType);

        await _viewModel.AbandonMatch();

        Assert.Equal(Strings.MatchAbandonFailed, _viewModel.StatusText);
    }

    [Fact]
    public async Task AbandonMatch_SessionOver_EndsTheSession()
    {
        _matchPlay.SessionEnded += HandleSessionEnded;
        _matchClient.AbandonFailure = new InvalidSessionException();

        await _viewModel.AbandonMatch();

        Assert.Equal(OneSessionEnd, _sessionEndCount);
    }

    [Fact]
    public async Task ConfirmAbandonment_ExitConfirmationSessionOver_DoesNotReturnToLogin()
    {
        _matchPlay.SessionEnded += HandleSessionEnded;
        _matchClient.AbandonFailure = new InvalidSessionException();
        await _viewModel.OpenExitConfirmation();

        await _viewModel.ConfirmAbandonment();

        Assert.Equal(NoSessionEnds, _sessionEndCount);
    }

    [Fact]
    public async Task OpenConfirmation_SessionOver_EndsTheSession()
    {
        _matchPlay.SessionEnded += HandleSessionEnded;
        _matchClient.PreviewFailure = new InvalidSessionException();

        await _viewModel.OpenConfirmation();

        Assert.Equal(OneSessionEnd, _sessionEndCount);
    }

    [Fact]
    public async Task OpenConfirmation_MatchAlreadyOver_ClosesTheConfirmation()
    {
        _matchClient.PreviewFailure = new MatchNotJoinedException();

        await _viewModel.OpenConfirmation();

        Assert.False(_viewModel.IsConfirming);
    }

    [Fact]
    public async Task OpenConfirmation_MatchAlreadyOver_AsksForTheResult()
    {
        _matchPlay.StateRequested += HandleStateRequested;
        _matchClient.PreviewFailure = new MatchNotJoinedException();

        await _viewModel.OpenConfirmation();

        Assert.Equal(OneStateRequest, _stateRequestCount);
    }

    [Fact]
    public async Task AbandonMatch_ServerUnreachable_ShowsAbandonFailed()
    {
        _matchClient.AbandonFailure = new ServerUnreachableException();

        await _viewModel.AbandonMatch();

        Assert.Equal(Strings.MatchAbandonFailed, _viewModel.StatusText);
    }

    [Fact]
    public async Task AbandonMatch_ServerUnreachable_DoesNotAskForTheState()
    {
        _matchPlay.StateRequested += HandleStateRequested;
        _matchClient.AbandonFailure = new ServerUnreachableException();

        await _viewModel.AbandonMatch();

        Assert.Equal(NoStateRequests, _stateRequestCount);
    }

    [Fact]
    public async Task AbandonMatch_ServerUnreachable_AllowsAnotherTry()
    {
        _matchClient.AbandonFailure = new ServerUnreachableException();

        await _viewModel.AbandonMatch();

        Assert.True(_viewModel.CanAbandon);
    }

    [Fact]
    public async Task OpenConfirmation_AnyMatch_OpensDialog()
    {
        await _viewModel.OpenConfirmation();

        Assert.True(_viewModel.IsConfirming);
    }

    [Fact]
    public async Task OpenConfirmation_AnyMatch_DoesNotAbandon()
    {
        await _viewModel.OpenConfirmation();

        Assert.Null(_matchClient.LastAbandonedMatchId);
    }

    [Fact]
    public async Task OpenConfirmation_TwoPlayers_NamesRivalInConsequence()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchAbandonConfirmDuelFormat,
            JoinedMatchSampleFactory.RivalNickname);

        await _viewModel.OpenConfirmation();

        Assert.Equal(expectedText, _viewModel.ConsequenceText);
    }

    [Fact]
    public async Task OpenConfirmation_RankedPreview_ShowsEloLoss()
    {
        _matchClient.Preview = CreateRankedPreview();
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchAbandonEloLossFormat,
            EloLoss,
            OwnInitialElo,
            OwnFinalElo);

        await _viewModel.OpenConfirmation();

        Assert.Equal(expectedText, _viewModel.PreviewText);
    }

    [Fact]
    public async Task OpenConfirmation_RankedPreview_ShowsLossTone()
    {
        _matchClient.Preview = CreateRankedPreview();

        await _viewModel.OpenConfirmation();

        Assert.True(_viewModel.IsPreviewLoss);
    }

    [Fact]
    public async Task OpenConfirmation_PrivatePreview_ShowsPrivateNotice()
    {
        await _viewModel.OpenConfirmation();

        Assert.Equal(Strings.MatchEndPrivateNotice, _viewModel.PreviewText);
    }

    [Fact]
    public async Task OpenConfirmation_PreviewFails_SaysTheCostIsUnknown()
    {
        _matchClient.PreviewFailure = new ServerUnreachableException();

        await _viewModel.OpenConfirmation();

        Assert.Equal(Strings.MatchAbandonPreviewFailed, _viewModel.PreviewText);
    }

    [Fact]
    public async Task OpenConfirmation_PreviewFails_DoesNotAnnounceALoss()
    {
        _matchClient.PreviewFailure = new ServerUnreachableException();

        await _viewModel.OpenConfirmation();

        Assert.False(_viewModel.IsPreviewLoss);
    }

    [Fact]
    public async Task OpenConfirmation_FourPlayerPreview_DescribesPlacement()
    {
        _matchClient.Preview = new PreviewedAbandonment
        {
            IsRanked = false,
            InitialElo = null,
            FinalElo = null,
            Placement = LastOfFourPlacement,
            ActivePlayerCount = ThreePlayersLeft,
        };
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchAbandonConfirmGroupFormat,
            Strings.PlacementFourth,
            ThreePlayersLeft);

        await _viewModel.OpenConfirmation();

        Assert.Equal(expectedText, _viewModel.ConsequenceText);
    }

    [Fact]
    public async Task OpenConfirmation_RankedPreviewWithGain_ShowsEloGain()
    {
        _matchClient.Preview = CreateRankedPreview() with { FinalElo = GainedFinalElo };
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchAbandonEloGainFormat,
            EloGain,
            OwnInitialElo,
            GainedFinalElo);

        await _viewModel.OpenConfirmation();

        Assert.Equal(expectedText, _viewModel.PreviewText);
    }

    [Fact]
    public async Task OpenConfirmation_RankedPreviewWithGain_DoesNotShowLossTone()
    {
        _matchClient.Preview = CreateRankedPreview() with { FinalElo = GainedFinalElo };

        await _viewModel.OpenConfirmation();

        Assert.False(_viewModel.IsPreviewLoss);
    }

    [Fact]
    public async Task OpenConfirmation_RankedPreviewWithoutChange_ShowsSameElo()
    {
        _matchClient.Preview = CreateRankedPreview() with { FinalElo = OwnInitialElo };
        string expectedText = string.Format(CultureInfo.CurrentCulture, Strings.MatchAbandonEloSameFormat, OwnInitialElo);

        await _viewModel.OpenConfirmation();

        Assert.Equal(expectedText, _viewModel.PreviewText);
    }

    [Fact]
    public async Task OpenConfirmation_FourPlayerPreviewThatEndsTheMatch_SaysTheMatchEnds()
    {
        _matchClient.Preview = CreateRankedPreview() with
        {
            Placement = SecondOfFourPlacement,
            ActivePlayerCount = NoPlayersLeft,
        };
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchAbandonConfirmGroupEndFormat,
            Strings.PlacementSecond);

        await _viewModel.OpenConfirmation();

        Assert.Equal(expectedText, _viewModel.ConsequenceText);
    }

    [Fact]
    public async Task CancelConfirmation_Open_ClosesDialog()
    {
        await _viewModel.OpenConfirmation();

        _viewModel.CancelConfirmation();

        Assert.False(_viewModel.IsConfirming);
    }

    [Fact]
    public async Task ConfirmAbandonment_Open_AbandonsJoinedMatch()
    {
        await _viewModel.OpenConfirmation();

        await _viewModel.ConfirmAbandonment();

        Assert.Equal(JoinedMatchSampleFactory.MatchId, _matchClient.LastAbandonedMatchId);
    }

    [Fact]
    public async Task ConfirmAbandonment_Open_ClosesDialog()
    {
        await _viewModel.OpenConfirmation();

        await _viewModel.ConfirmAbandonment();

        Assert.False(_viewModel.IsConfirming);
    }

    [Fact]
    public async Task OpenExitConfirmation_InProgress_OpensDialog()
    {
        await _viewModel.OpenExitConfirmation();

        Assert.True(_viewModel.IsConfirming);
    }

    [Fact]
    public async Task OpenExitConfirmation_InProgress_ShowsClosingGameNotice()
    {
        await _viewModel.OpenExitConfirmation();

        Assert.True(_viewModel.IsClosingGame);
    }

    [Fact]
    public async Task OpenConfirmation_AbandonButton_HidesClosingGameNotice()
    {
        await _viewModel.OpenConfirmation();

        Assert.False(_viewModel.IsClosingGame);
    }

    [Fact]
    public async Task CancelConfirmation_ExitConfirmation_HidesClosingGameNotice()
    {
        await _viewModel.OpenExitConfirmation();

        _viewModel.CancelConfirmation();

        Assert.False(_viewModel.IsClosingGame);
    }

    [Fact]
    public async Task ConfirmAbandonment_ExitConfirmation_AbandonsJoinedMatch()
    {
        await _viewModel.OpenExitConfirmation();

        await _viewModel.ConfirmAbandonment();

        Assert.Equal(JoinedMatchSampleFactory.MatchId, _matchClient.LastAbandonedMatchId);
    }

    [Fact]
    public async Task ConfirmAbandonment_ExitConfirmation_RequestsGameExit()
    {
        _viewModel.GameExitRequested += HandleGameExitRequested;
        await _viewModel.OpenExitConfirmation();

        await _viewModel.ConfirmAbandonment();

        Assert.Equal(OneGameExitRequest, _gameExitRequestCount);
    }

    [Fact]
    public async Task ConfirmAbandonment_ButtonConfirmation_DoesNotRequestGameExit()
    {
        _viewModel.GameExitRequested += HandleGameExitRequested;
        await _viewModel.OpenConfirmation();

        await _viewModel.ConfirmAbandonment();

        Assert.Equal(NoGameExitRequests, _gameExitRequestCount);
    }

    [Fact]
    public async Task ConfirmAbandonment_GameClosedWhileConfirming_RequestsGameExit()
    {
        _viewModel.GameExitRequested += HandleGameExitRequested;
        await _viewModel.OpenConfirmation();
        await _viewModel.OpenExitConfirmation();

        await _viewModel.ConfirmAbandonment();

        Assert.Equal(OneGameExitRequest, _gameExitRequestCount);
    }

    [Fact]
    public async Task ConfirmAbandonment_ReturnedToMatchBeforeConfirming_DoesNotRequestGameExit()
    {
        _viewModel.GameExitRequested += HandleGameExitRequested;
        await _viewModel.OpenExitConfirmation();
        _viewModel.CancelConfirmation();
        await _viewModel.OpenConfirmation();

        await _viewModel.ConfirmAbandonment();

        Assert.Equal(NoGameExitRequests, _gameExitRequestCount);
    }

    [Theory]
    [InlineData(typeof(MatchNotJoinedException))]
    [InlineData(typeof(InvalidSessionException))]
    [InlineData(typeof(ServerUnreachableException))]
    [InlineData(typeof(ConnectionLostException))]
    [InlineData(typeof(ServerErrorException))]
    public async Task ConfirmAbandonment_ExitConfirmationAbandonFails_StillRequestsGameExit(Type failureType)
    {
        _viewModel.GameExitRequested += HandleGameExitRequested;
        _matchClient.AbandonFailure = CreateAbandonFailure(failureType);
        await _viewModel.OpenExitConfirmation();

        await _viewModel.ConfirmAbandonment();

        Assert.Equal(OneGameExitRequest, _gameExitRequestCount);
    }

    [Fact]
    public async Task ConfirmAbandonment_ExitConfirmationMatchAlreadyOver_DoesNotAskForTheResult()
    {
        _matchPlay.StateRequested += HandleStateRequested;
        _matchClient.AbandonFailure = new MatchNotJoinedException();
        await _viewModel.OpenExitConfirmation();

        await _viewModel.ConfirmAbandonment();

        Assert.Equal(NoStateRequests, _stateRequestCount);
    }

    [Fact]
    public async Task ConfirmAbandonment_EndArrivesBeforeTheAnswer_StillRequestsGameExit()
    {
        _viewModel.GameExitRequested += HandleGameExitRequested;
        _matchClient.AbandonStarted = RaiseOwnAbandonmentEnd;
        await _viewModel.OpenExitConfirmation();

        await _viewModel.ConfirmAbandonment();

        Assert.Equal(OneGameExitRequest, _gameExitRequestCount);
    }

    [Fact]
    public async Task MatchEnded_Confirming_ClosesTheConfirmation()
    {
        await _viewModel.OpenConfirmation();

        RaiseRivalAbandonmentEnd();

        Assert.False(_viewModel.IsConfirming);
    }

    [Fact]
    public async Task MatchEnded_ClosingTheGame_KeepsTheGameOpen()
    {
        await _viewModel.OpenExitConfirmation();

        RaiseRivalAbandonmentEnd();

        Assert.False(_viewModel.IsClosingGame);
    }

    [Fact]
    public async Task MatchEnded_AfterAFailedAbandonment_HidesTheFailure()
    {
        _matchClient.AbandonFailure = new ServerUnreachableException();
        await _viewModel.AbandonMatch();

        RaiseRivalAbandonmentEnd();

        Assert.False(_viewModel.HasStatus);
    }

    [Fact]
    public async Task OwnParticipationEnded_Confirming_ClosesTheConfirmation()
    {
        await _viewModel.OpenConfirmation();

        RaiseOwnTimeout();

        Assert.False(_viewModel.IsConfirming);
    }

    [Fact]
    public async Task AbandonMatch_FailsAfterTheMatchEnded_ShowsNoFailure()
    {
        _matchClient.AbandonStarted = RaiseRivalAbandonmentEnd;
        _matchClient.AbandonFailure = new ConnectionLostException();

        await _viewModel.AbandonMatch();

        Assert.False(_viewModel.HasStatus);
    }

    [Fact]
    public async Task OpenConfirmation_MatchOver_StaysClosed()
    {
        RaiseRivalAbandonmentEnd();

        await _viewModel.OpenConfirmation();

        Assert.False(_viewModel.IsConfirming);
    }

    [Fact]
    public async Task ParticipationEnded_Confirming_WorksOutTheCostAgain()
    {
        var newPreview = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await _viewModel.OpenConfirmation();
        _matchClient.PreviewStarted = newPreview.SetResult;

        RaiseRivalDeparture(EndedMatchReason.Abandonment);

        await newPreview.Task.WaitAsync(_previewWait, TestContext.Current.CancellationToken);
        Assert.True(newPreview.Task.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task ParticipationEnded_OlderCostArrivesLast_KeepsTheNewerCost()
    {
        PreviewedAbandonment olderPreview = CreateRankedPreview();
        _matchClient.PreviewStarted = () => AnswerNewerPreviewFirst(olderPreview);

        await _viewModel.OpenConfirmation();

        Assert.Equal(Strings.MatchEndPrivateNotice, _viewModel.PreviewText);
    }

    [Fact]
    public void ParticipationEnded_NotConfirming_WorksOutNoCost()
    {
        RaiseRivalDeparture(EndedMatchReason.Abandonment);

        Assert.Equal(NoPreviews, _matchClient.PreviewCount);
    }

    [Fact]
    public void ParticipationEnded_OtherMatch_IgnoresNotice()
    {
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateDeparture(
            OtherMatchId,
            Match.SecondTurnOrder,
            EndedMatchReason.Abandonment);

        _matchClient.RaiseParticipationEnded(departure);

        Assert.False(_viewModel.HasPlayerLeft);
    }

    [Fact]
    public void ParticipationEnded_RivalLeft_ShowsPlayerLeftNotice()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchPlayerLeftFormat,
            JoinedMatchSampleFactory.RivalNickname);

        RaiseRivalDeparture(EndedMatchReason.Abandonment);

        Assert.Equal(expectedText, _viewModel.PlayerLeftText);
    }

    [Fact]
    public void ParticipationEnded_RivalReachedGoal_ShowsReachedGoalNotice()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchPlayerReachedGoalFormat,
            JoinedMatchSampleFactory.RivalNickname);

        RaiseRivalDeparture(EndedMatchReason.Goal);

        Assert.Equal(expectedText, _viewModel.PlayerLeftText);
    }

    [Fact]
    public void ParticipationEnded_RivalLostTheConnection_ShowsLostConnectionNotice()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchPlayerLostConnectionFormat,
            JoinedMatchSampleFactory.RivalNickname);

        RaiseRivalDeparture(EndedMatchReason.Disconnection);

        Assert.Equal(expectedText, _viewModel.PlayerLeftText);
    }

    [Fact]
    public void ParticipationEnded_RivalRanOutOfTime_ShowsRanOutOfTimeNotice()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchPlayerRanOutOfTimeFormat,
            JoinedMatchSampleFactory.RivalNickname);

        RaiseRivalDeparture(EndedMatchReason.Timeout);

        Assert.Equal(expectedText, _viewModel.PlayerLeftText);
    }

    [Fact]
    public void ParticipationEnded_NoticeTimeElapsed_HidesDepartureNotice()
    {
        RaiseRivalDeparture(EndedMatchReason.Abandonment);

        _timeProvider.Advance(_departureNoticeDuration);

        Assert.False(_viewModel.HasPlayerLeft);
    }

    [Fact]
    public void ParticipationEnded_RivalDepartureByDraw_ThrowsArgumentOutOfRangeException()
    {
        Action raiseDeparture = () => RaiseRivalDeparture(EndedMatchReason.Draw);

        Assert.Throws<ArgumentOutOfRangeException>(raiseDeparture);
    }

    [Fact]
    public void ParticipationEnded_RivalLeft_RemembersDeparture()
    {
        string[] expectedNicknames = [JoinedMatchSampleFactory.RivalNickname];

        RaiseRivalDeparture(EndedMatchReason.Abandonment);

        IEnumerable<string> nicknames = _viewModel.Departures.Select(departure => departure.Nickname);
        Assert.Equal(expectedNicknames, nicknames);
    }

    [Fact]
    public void ParticipationEnded_OwnDeparture_ShowsNoNotice()
    {
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.FirstTurnOrder,
            EndedMatchReason.Goal);

        _matchClient.RaiseParticipationEnded(departure);

        Assert.False(_viewModel.HasPlayerLeft);
    }

    [Fact]
    public void Dispose_Subscribed_RemovesParticipationEndedHandler()
    {
        _viewModel.Dispose();
        _matchPlay.Dispose();

        bool hasSubscribers = _matchClient.HasParticipationEndedSubscribers();
        Assert.False(hasSubscribers);
    }

    [Fact]
    public async Task OpenConfirmation_WaitingForTheCost_SaysItIsWorkingItOut()
    {
        string textMeanwhile = string.Empty;
        _matchClient.PreviewStarted = () => textMeanwhile = _viewModel.PreviewText;

        await _viewModel.OpenConfirmation();

        Assert.Equal(Strings.MatchAbandonEloCalculating, textMeanwhile);
    }

    [Fact]
    public async Task OpenConfirmation_WaitingForTheCost_ShowsWaitingTone()
    {
        bool isWaitingMeanwhile = false;
        _matchClient.PreviewStarted = () => isWaitingMeanwhile = _viewModel.IsPreviewWaiting;

        await _viewModel.OpenConfirmation();

        Assert.True(isWaitingMeanwhile);
    }

    [Fact]
    public async Task OpenConfirmation_WaitingForTheCost_NamesRivalInConsequence()
    {
        string consequenceMeanwhile = string.Empty;
        _matchClient.PreviewStarted = () => consequenceMeanwhile = _viewModel.ConsequenceText;

        await _viewModel.OpenConfirmation();

        Assert.Contains(JoinedMatchSampleFactory.RivalNickname, consequenceMeanwhile, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OpenConfirmation_AlreadyOpen_WorksOutTheCostOnce()
    {
        await _viewModel.OpenConfirmation();

        await _viewModel.OpenConfirmation();

        Assert.Equal(OnePreview, _matchClient.PreviewCount);
    }

    [Fact]
    public async Task OpenConfirmation_PrivatePreview_ShowsInformationTone()
    {
        await _viewModel.OpenConfirmation();

        Assert.True(_viewModel.IsPreviewInformation);
    }

    [Fact]
    public async Task OpenConfirmation_RankedPreviewWithoutChange_ShowsInformationTone()
    {
        _matchClient.Preview = CreateRankedPreview() with { FinalElo = OwnInitialElo };

        await _viewModel.OpenConfirmation();

        Assert.True(_viewModel.IsPreviewInformation);
    }

    [Fact]
    public async Task OpenConfirmation_RankedPreviewWithoutElo_SaysTheEloIsUnknown()
    {
        _matchClient.Preview = CreateRankedPreview() with { FinalElo = null };

        await _viewModel.OpenConfirmation();

        Assert.Equal(Strings.MatchAbandonEloUnknown, _viewModel.PreviewText);
    }

    [Theory]
    [InlineData(typeof(ServerUnreachableException))]
    [InlineData(typeof(ConnectionLostException))]
    [InlineData(typeof(ServerErrorException))]
    public async Task OpenConfirmation_NoAnswer_SaysTheCostIsUnknown(Type failureType)
    {
        _matchClient.PreviewFailure = CreateAbandonFailure(failureType);

        await _viewModel.OpenConfirmation();

        Assert.Equal(Strings.MatchAbandonPreviewFailed, _viewModel.PreviewText);
    }

    [Fact]
    public async Task OpenConfirmation_SessionOver_ClosesTheConfirmation()
    {
        _matchClient.PreviewFailure = new InvalidSessionException();

        await _viewModel.OpenConfirmation();

        Assert.False(_viewModel.IsConfirming);
    }

    [Fact]
    public async Task AbandonMatch_AlreadyLeaving_AsksOnlyOnce()
    {
        int requestCount = 0;
        Task secondRequest = Task.CompletedTask;
        _matchClient.AbandonStarted = () =>
        {
            requestCount++;
            _matchClient.AbandonStarted = () => requestCount++;
            secondRequest = _viewModel.AbandonMatch();
        };

        await _viewModel.AbandonMatch();
        await secondRequest;

        Assert.Equal(OneAbandonment, requestCount);
    }

    private static PreviewedAbandonment CreateRankedPreview()
    {
        return new PreviewedAbandonment
        {
            IsRanked = true,
            InitialElo = OwnInitialElo,
            FinalElo = OwnFinalElo,
            Placement = null,
            ActivePlayerCount = 0,
        };
    }

    private void AnswerNewerPreviewFirst(PreviewedAbandonment olderPreview)
    {
        _matchClient.PreviewStarted = null;
        RaiseRivalDeparture(EndedMatchReason.Abandonment);
        _ = SpinWait.SpinUntil(IsPrivateNoticeShown, _previewWait);
        _matchClient.Preview = olderPreview;
    }

    private bool IsPrivateNoticeShown()
    {
        return string.Equals(_viewModel.PreviewText, Strings.MatchEndPrivateNotice, StringComparison.Ordinal);
    }

    private void RaiseRivalDeparture(EndedMatchReason endReason)
    {
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.SecondTurnOrder,
            endReason);
        _matchClient.RaiseParticipationEnded(departure);
    }

    private void RaiseRivalAbandonmentEnd()
    {
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder);
        _matchClient.RaiseMatchEnded(matchEnd);
    }

    private void RaiseOwnAbandonmentEnd()
    {
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnAbandonment(Match.FirstTurnOrder);
        _matchClient.RaiseMatchEnded(matchEnd);
    }

    private void RaiseOwnTimeout()
    {
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.FirstTurnOrder,
            EndedMatchReason.Timeout);
        _matchClient.RaiseParticipationEnded(departure);
    }

    private void HandleSessionEnded(object? sender, EventArgs e)
    {
        _sessionEndCount++;
    }

    private void HandleStateRequested(object? sender, EventArgs e)
    {
        _stateRequestCount++;
    }

    private void HandleGameExitRequested(object? sender, EventArgs e)
    {
        _gameExitRequestCount++;
    }

    private static Exception CreateAbandonFailure(Type failureType)
    {
        object? failure = Activator.CreateInstance(failureType);
        if (failure is not Exception abandonFailure)
        {
            throw new ArgumentOutOfRangeException(nameof(failureType));
        }

        return abandonFailure;
    }
}
