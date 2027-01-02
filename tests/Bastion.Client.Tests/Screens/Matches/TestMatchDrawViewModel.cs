using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Matches.Draws;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Screens.Matches.Draws;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Draws;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

public sealed class TestMatchDrawViewModel : IDisposable
{
    private const int OtherMatchId = 40;
    private const int ThreeMovesLeft = 3;
    private const string SecondRowSquare = "e2";
    private const int OneRequest = 1;
    private const int NoRequests = 0;

    private static readonly DateTimeOffset _now = new(2026, 11, 19, 18, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan _toastDuration = TimeSpan.FromSeconds(3);

    private readonly FakeMatchClient _matchClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly List<IDisposable> _viewModels = [];
    private readonly JoinedMatch _joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
    private readonly MatchPlayViewModel _matchPlay;
    private readonly MatchDrawViewModel _draw;
    private int _stateRequestCount;
    private int _sessionEndCount;

    public TestMatchDrawViewModel()
    {
        Func<MatchPlayViewModel> createMatchPlay = () => new MatchPlayViewModel(
            _joinedMatch,
            _matchClient,
            _timeProvider);
        _matchPlay = InlineUiContext.CreateViewModel(createMatchPlay);
        Func<MatchDrawViewModel> createDraw = () => new MatchDrawViewModel(
            _joinedMatch,
            _matchPlay,
            _matchClient,
            _timeProvider);
        _draw = InlineUiContext.CreateViewModel(createDraw);
        _matchPlay.StateRequested += HandleStateRequested;
        _matchPlay.SessionEnded += HandleSessionEnded;
    }

    public static TheoryData<Exception> UnclearAnswers { get; } =
    [
        new ConnectionLostException(),
        new ServerErrorException(),
    ];

    public static TheoryData<Exception> FailedOffers { get; } =
    [
        new MatchNotJoinedException(),
        new InvalidSessionException(),
        new ServerUnreachableException(),
        new ConnectionLostException(),
        new ServerErrorException(),
    ];

    public void Dispose()
    {
        _draw.Dispose();
        _matchPlay.Dispose();
        _viewModels.ForEach(viewModel => viewModel.Dispose());
    }

    [Fact]
    public void Constructor_TwoPlayers_ShowsTheOfferButton()
    {
        Assert.True(_draw.IsOfferButtonShown);
    }

    [Fact]
    public void Constructor_FourPlayers_HidesTheOfferButton()
    {
        JoinedMatch fourPlayerMatch = JoinedMatchSampleFactory.CreateFourPlayerWithOwnThirdTurn();
        Func<MatchPlayViewModel> createMatchPlay = () => new MatchPlayViewModel(
            fourPlayerMatch,
            _matchClient,
            _timeProvider);
        MatchPlayViewModel fourPlayerPlay = InlineUiContext.CreateViewModel(createMatchPlay);
        _viewModels.Add(fourPlayerPlay);
        Func<MatchDrawViewModel> createDraw = () => new MatchDrawViewModel(
            fourPlayerMatch,
            fourPlayerPlay,
            _matchClient,
            _timeProvider);

        MatchDrawViewModel fourPlayerDraw = InlineUiContext.CreateViewModel(createDraw);

        _viewModels.Add(fourPlayerDraw);
        Assert.False(fourPlayerDraw.IsOfferButtonShown);
    }

    [Fact]
    public async Task OfferDraw_ServerUp_SendsTheOffer()
    {
        await _draw.OfferDraw();

        Assert.Equal(1, _matchClient.DrawOfferCount);
    }

    [Fact]
    public async Task OfferDraw_ServerUp_MarksTheOwnOfferPending()
    {
        await _draw.OfferDraw();

        Assert.True(_draw.IsOwnOfferPending);
    }

    [Fact]
    public async Task OfferDraw_OfferPending_CannotOfferAgain()
    {
        await _draw.OfferDraw();

        Assert.False(_draw.CanOfferDraw);
    }

    [Fact]
    public async Task OfferDraw_TooSoon_TakesTheMovesLeft()
    {
        var cause = new InvalidOperationException();
        _matchClient.DrawOfferFailure = new DrawOfferRejectedException(DrawOfferRefusal.TooSoon, ThreeMovesLeft, cause);

        await _draw.OfferDraw();

        Assert.Equal(ThreeMovesLeft, _draw.MovesLeft);
    }

    [Fact]
    public async Task OfferDraw_ServerDown_ShowsTheFailure()
    {
        _matchClient.DrawOfferFailure = new ServerUnreachableException();

        await _draw.OfferDraw();

        Assert.True(_draw.HasToast);
    }

    [Fact]
    public void DrawOffered_ByTheRival_ShowsTheOffer()
    {
        RaiseRivalOffer();

        Assert.True(_draw.HasRivalOffer);
    }

    [Fact]
    public void DrawOffered_OtherMatch_ShowsNothing()
    {
        _matchClient.RaiseDrawOffered(CreateDraw(OtherMatchId, Match.SecondTurnOrder));

        Assert.False(_draw.HasRivalOffer);
    }

    [Fact]
    public async Task AcceptDraw_RivalOffer_SendsTheAcceptance()
    {
        RaiseAnswerableRivalOffer();

        await _draw.AcceptDraw();

        Assert.True(_matchClient.LastDrawAnswer);
    }

    [Fact]
    public async Task AcceptDraw_OfferJustShown_IgnoresTheClick()
    {
        RaiseRivalOffer();

        await _draw.AcceptDraw();

        Assert.Null(_matchClient.LastDrawAnswer);
    }

    [Fact]
    public async Task RejectDraw_RivalOffer_HidesTheOffer()
    {
        RaiseAnswerableRivalOffer();

        await _draw.RejectDraw();

        Assert.False(_draw.HasRivalOffer);
    }

    [Fact]
    public async Task RejectDraw_OfferExpiredMeanwhile_HidesTheOffer()
    {
        RaiseAnswerableRivalOffer();
        _matchClient.DrawAnswerFailure = new DrawNotPendingException();

        await _draw.RejectDraw();

        Assert.False(_draw.HasRivalOffer);
    }

    [Fact]
    public async Task DrawRejected_OwnOffer_WaitsFiveMoves()
    {
        await _draw.OfferDraw();

        _matchClient.RaiseDrawRejected(CreateDraw(JoinedMatchSampleFactory.MatchId, Match.FirstTurnOrder));

        Assert.Equal(MatchDrawPolicy.OwnMovesBetweenOffers, _draw.MovesLeft);
    }

    [Fact]
    public async Task DrawRejected_OwnOffer_SaysItWasDeclined()
    {
        await _draw.OfferDraw();

        _matchClient.RaiseDrawRejected(CreateDraw(JoinedMatchSampleFactory.MatchId, Match.FirstTurnOrder));

        Assert.True(_draw.HasToast);
    }

    [Fact]
    public void DrawOfferExpired_RivalOffer_HidesTheOffer()
    {
        RaiseRivalOffer();

        _matchClient.RaiseDrawOfferExpired(CreateDraw(JoinedMatchSampleFactory.MatchId, Match.SecondTurnOrder));

        Assert.False(_draw.HasRivalOffer);
    }

    [Fact]
    public async Task PawnMoved_OwnMoveWhileWaiting_CountsDownTheMovesLeft()
    {
        await _draw.OfferDraw();
        _matchClient.RaiseDrawRejected(CreateDraw(JoinedMatchSampleFactory.MatchId, Match.FirstTurnOrder));

        RaiseOwnMove();

        Assert.Equal(MatchDrawPolicy.OwnMovesBetweenOffers - 1, _draw.MovesLeft);
    }

    [Fact]
    public async Task DrawRejected_AfterAnOwnMove_KeepsTheCountOfTheServer()
    {
        await _draw.OfferDraw();
        RaiseOwnMove();

        _matchClient.RaiseDrawRejected(CreateDraw(JoinedMatchSampleFactory.MatchId, Match.FirstTurnOrder));

        Assert.Equal(MatchDrawPolicy.OwnMovesBetweenOffers - 1, _draw.MovesLeft);
    }

    [Fact]
    public async Task DrawOfferExpired_AfterAnOwnMove_KeepsTheCountOfTheServer()
    {
        await _draw.OfferDraw();
        RaiseOwnMove();

        _matchClient.RaiseDrawOfferExpired(CreateDraw(JoinedMatchSampleFactory.MatchId, Match.FirstTurnOrder));

        Assert.Equal(MatchDrawPolicy.OwnMovesBetweenOffers - 1, _draw.MovesLeft);
    }

    [Fact]
    public async Task OfferDraw_RejectedBeforeTheAnswer_LeavesNoOfferPending()
    {
        _matchClient.DrawOfferStarted = RaiseOwnOfferRejected;

        await _draw.OfferDraw();

        Assert.False(_draw.IsOwnOfferPending);
    }

    [Fact]
    public async Task OfferDraw_RejectedBeforeTheAnswer_WaitsFiveMoves()
    {
        _matchClient.DrawOfferStarted = RaiseOwnOfferRejected;

        await _draw.OfferDraw();

        Assert.Equal(MatchDrawPolicy.OwnMovesBetweenOffers, _draw.MovesLeft);
    }

    [Theory]
    [MemberData(nameof(FailedOffers))]
    public async Task OfferDraw_NotSent_LeavesNoOfferPending(Exception failure)
    {
        _matchClient.DrawOfferFailure = failure;

        await _draw.OfferDraw();

        Assert.False(_draw.IsOwnOfferPending);
    }

    [Theory]
    [MemberData(nameof(FailedOffers))]
    public async Task OfferDraw_NotSent_CanBeSentAgain(Exception failure)
    {
        _matchClient.DrawOfferFailure = failure;

        await _draw.OfferDraw();

        Assert.True(_draw.CanOfferDraw);
    }

    [Fact]
    public async Task OfferDraw_TooSoon_LeavesNoOfferPending()
    {
        var cause = new InvalidOperationException();
        _matchClient.DrawOfferFailure = new DrawOfferRejectedException(DrawOfferRefusal.TooSoon, ThreeMovesLeft, cause);

        await _draw.OfferDraw();

        Assert.False(_draw.IsOwnOfferPending);
    }

    [Fact]
    public async Task OfferDraw_AlreadyOffered_KeepsTheOfferPending()
    {
        var cause = new InvalidOperationException();
        _matchClient.DrawOfferFailure = new DrawOfferRejectedException(DrawOfferRefusal.AlreadyOffered, 0, cause);

        await _draw.OfferDraw();

        Assert.True(_draw.IsOwnOfferPending);
    }

    [Fact]
    public async Task OfferDraw_NotTwoPlayers_LeavesNoOfferPending()
    {
        var cause = new InvalidOperationException();
        _matchClient.DrawOfferFailure = new DrawOfferRejectedException(DrawOfferRefusal.NotTwoPlayers, 0, cause);

        await _draw.OfferDraw();

        Assert.False(_draw.IsOwnOfferPending);
    }

    [Fact]
    public void MatchEnded_RivalOffer_HidesTheOffer()
    {
        RaiseRivalOffer();
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.False(_draw.HasRivalOffer);
    }

    [Fact]
    public void ApplyRejoinedMatch_RivalOfferPending_ShowsTheOffer()
    {
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch) with
        {
            PendingDrawOffererTurnOrder = Match.SecondTurnOrder,
        };

        _matchPlay.ApplyRejoinedMatch(rejoinedMatch);

        Assert.True(_draw.HasRivalOffer);
    }

    [Fact]
    public async Task OfferDraw_SessionOver_EndsTheSession()
    {
        _matchClient.DrawOfferFailure = new InvalidSessionException();

        await _draw.OfferDraw();

        Assert.Equal(OneRequest, _sessionEndCount);
    }

    [Fact]
    public async Task OfferDraw_MatchAlreadyOver_AsksForTheResult()
    {
        _matchClient.DrawOfferFailure = new MatchNotJoinedException();

        await _draw.OfferDraw();

        Assert.Equal(OneRequest, _stateRequestCount);
    }

    [Theory]
    [MemberData(nameof(UnclearAnswers))]
    public async Task OfferDraw_NoClearAnswer_AsksForTheState(Exception failure)
    {
        _matchClient.DrawOfferFailure = failure;

        await _draw.OfferDraw();

        Assert.Equal(OneRequest, _stateRequestCount);
    }

    [Fact]
    public async Task OfferDraw_NoClearAnswer_ShowsNoFailureYet()
    {
        _matchClient.DrawOfferFailure = new ConnectionLostException();

        await _draw.OfferDraw();

        Assert.False(_draw.HasToast);
    }

    [Fact]
    public async Task ApplyRejoinedMatch_UnansweredOfferWasLost_ShowsTheFailure()
    {
        _matchClient.DrawOfferFailure = new ConnectionLostException();
        await _draw.OfferDraw();
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);

        _matchPlay.ApplyRejoinedMatch(rejoinedMatch);

        Assert.Equal(Strings.DrawOfferFailed, _draw.ToastText);
    }

    [Fact]
    public async Task ApplyRejoinedMatch_UnansweredOfferArrived_ShowsNoFailure()
    {
        _matchClient.DrawOfferFailure = new ConnectionLostException();
        await _draw.OfferDraw();

        _matchPlay.ApplyRejoinedMatch(CreateRejoinedMatchWithOffer(Match.FirstTurnOrder));

        Assert.False(_draw.HasToast);
    }

    [Fact]
    public async Task ApplyRejoinedMatch_UnansweredOfferAlreadyRejected_ShowsNoFailure()
    {
        _matchClient.DrawOfferFailure = new ConnectionLostException();
        await _draw.OfferDraw();
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch) with
        {
            DrawMovesLeft = MatchDrawPolicy.OwnMovesBetweenOffers,
        };

        _matchPlay.ApplyRejoinedMatch(rejoinedMatch);

        Assert.False(_draw.HasToast);
    }

    [Fact]
    public void ApplyRejoinedMatch_NothingUnanswered_ShowsNoFailure()
    {
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);

        _matchPlay.ApplyRejoinedMatch(rejoinedMatch);

        Assert.False(_draw.HasToast);
    }

    [Fact]
    public async Task ApplyRejoinedMatch_UnansweredOfferSettled_SaysItOnlyOnce()
    {
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _matchClient.DrawOfferFailure = new ConnectionLostException();
        await _draw.OfferDraw();
        _matchPlay.ApplyRejoinedMatch(rejoinedMatch);
        _timeProvider.Advance(_toastDuration);

        _matchPlay.ApplyRejoinedMatch(rejoinedMatch);

        Assert.False(_draw.HasToast);
    }

    [Fact]
    public async Task AcceptDraw_ServerUp_AsksForTheResult()
    {
        RaiseAnswerableRivalOffer();

        await _draw.AcceptDraw();

        Assert.Equal(OneRequest, _stateRequestCount);
    }

    [Fact]
    public async Task RejectDraw_ServerUp_AsksNothing()
    {
        RaiseAnswerableRivalOffer();

        await _draw.RejectDraw();

        Assert.Equal(NoRequests, _stateRequestCount);
    }

    [Fact]
    public async Task AcceptDraw_SessionOver_EndsTheSession()
    {
        RaiseAnswerableRivalOffer();
        _matchClient.DrawAnswerFailure = new InvalidSessionException();

        await _draw.AcceptDraw();

        Assert.Equal(OneRequest, _sessionEndCount);
    }

    [Fact]
    public async Task AcceptDraw_MatchAlreadyOver_AsksForTheResult()
    {
        RaiseAnswerableRivalOffer();
        _matchClient.DrawAnswerFailure = new MatchNotJoinedException();

        await _draw.AcceptDraw();

        Assert.Equal(OneRequest, _stateRequestCount);
    }

    [Theory]
    [MemberData(nameof(UnclearAnswers))]
    public async Task AcceptDraw_NoClearAnswer_AsksForTheState(Exception failure)
    {
        RaiseAnswerableRivalOffer();
        _matchClient.DrawAnswerFailure = failure;

        await _draw.AcceptDraw();

        Assert.Equal(OneRequest, _stateRequestCount);
    }

    [Fact]
    public async Task ApplyRejoinedMatch_UnansweredAnswerWasLost_ShowsTheFailure()
    {
        RaiseAnswerableRivalOffer();
        _matchClient.DrawAnswerFailure = new ConnectionLostException();
        await _draw.AcceptDraw();

        _matchPlay.ApplyRejoinedMatch(CreateRejoinedMatchWithOffer(Match.SecondTurnOrder));

        Assert.Equal(Strings.DrawAnswerFailed, _draw.ToastText);
    }

    [Fact]
    public async Task ApplyRejoinedMatch_UnansweredRejectionArrived_ShowsNoFailure()
    {
        RaiseAnswerableRivalOffer();
        _matchClient.DrawAnswerFailure = new ConnectionLostException();
        await _draw.RejectDraw();
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);

        _matchPlay.ApplyRejoinedMatch(rejoinedMatch);

        Assert.False(_draw.HasToast);
    }

    [Fact]
    public async Task MatchEnded_FailureShown_HidesTheFailure()
    {
        _matchClient.DrawOfferFailure = new ServerUnreachableException();
        await _draw.OfferDraw();

        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder));

        Assert.False(_draw.HasToast);
    }

    private RejoinedMatch CreateRejoinedMatchWithOffer(byte offererTurnOrder)
    {
        return RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch) with
        {
            PendingDrawOffererTurnOrder = offererTurnOrder,
        };
    }

    private void RaiseOwnMove()
    {
        PawnMovedEventArgs ownMove = PawnMovedSampleFactory.CreateFirstMove(
            JoinedMatchSampleFactory.MatchId,
            JoinedMatchSampleFactory.OwnNickname,
            SecondRowSquare);
        _matchClient.RaisePawnMoved(ownMove);
    }

    private void RaiseOwnOfferRejected()
    {
        _matchClient.RaiseDrawRejected(CreateDraw(JoinedMatchSampleFactory.MatchId, Match.FirstTurnOrder));
    }

    private void RaiseAnswerableRivalOffer()
    {
        RaiseRivalOffer();
        _timeProvider.Advance(AnswerPause.Duration);
    }

    private void HandleStateRequested(object? sender, EventArgs e)
    {
        _stateRequestCount++;
    }

    private void HandleSessionEnded(object? sender, EventArgs e)
    {
        _sessionEndCount++;
    }

    private void RaiseRivalOffer()
    {
        DrawEventArgs rivalOffer = CreateDraw(JoinedMatchSampleFactory.MatchId, Match.SecondTurnOrder);
        _matchClient.RaiseDrawOffered(rivalOffer);
    }

    private static DrawEventArgs CreateDraw(int matchId, byte offererTurnOrder)
    {
        return new DrawEventArgs
        {
            MatchId = matchId,
            OffererTurnOrder = offererTurnOrder,
        };
    }
}
