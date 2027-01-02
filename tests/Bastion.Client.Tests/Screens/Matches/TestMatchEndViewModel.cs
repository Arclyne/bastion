using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Screens.Matches.Closure;
using Bastion.Client.Screens.Matches.Connection;
using Bastion.Client.Tests.Fakes;
using Bastion.Client.Tests.Localization;
using Bastion.Domain.Matches;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

[Collection(nameof(GlobalCultureCollectionDefinition))]
public sealed class TestMatchEndViewModel : IDisposable
{
    private const string OwnWinEloText = "1210 » 1222";
    private const string OwnWinEloChangeText = "+12";
    private const string OwnLossEloChangeText = "-20";
    private const string PlayedTimeText = "12:48";
    private const int OneRequest = 1;
    private const int NoRequests = 0;
    private const string GuestRivalNickname = "Guest#7";
    private const string SpanishGuestRivalName = "Invitado#7";
    private const string SpanishCultureName = "es-MX";
    private const int NoMoves = 0;
    private const int OneMove = 1;

    private static readonly DateTimeOffset _startedAt = new(2026, 11, 19, 18, 0, 0, TimeSpan.Zero);

    private readonly FakeMatchClient _matchClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly List<IDisposable> _createdViewModels = [];
    private readonly CultureInfo _originalUiCulture = CultureInfo.CurrentUICulture;
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private int _searchAgainRequestCount;
    private int _returnToMenuRequestCount;

    public void Dispose()
    {
        foreach (IDisposable viewModel in _createdViewModels)
        {
            viewModel.Dispose();
        }

        CultureInfo.CurrentUICulture = _originalUiCulture;
        CultureInfo.CurrentCulture = _originalCulture;
    }

    [Fact]
    public void MatchEnded_OwnGoalWin_ShowsDialog()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.True(viewModel.IsShown);
    }

    [Fact]
    public void MatchEnded_OwnGoalWin_ShowsVictoryTitle()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(Strings.MatchEndVictoryTitle, viewModel.TitleText);
    }

    [Fact]
    public void MatchEnded_RivalGoalWin_ShowsDefeatTitle()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.SecondTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalGoalWin(Match.SecondTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(Strings.MatchEndDefeatTitle, viewModel.TitleText);
    }

    [Fact]
    public void MatchEnded_OwnGoalWin_ShowsOwnGoalReason()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(Strings.MatchEndOwnGoal, viewModel.ReasonText);
    }

    [Fact]
    public void MatchEnded_RivalAbandoned_NamesRivalInReason()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchEndRivalAbandonmentFormat,
            JoinedMatchSampleFactory.RivalNickname);
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(expectedText, viewModel.ReasonText);
    }

    [Fact]
    public void MatchEnded_OwnAbandonment_ShowsOwnAbandonmentReason()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnAbandonment(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(Strings.MatchEndOwnAbandonment, viewModel.ReasonText);
    }

    [Fact]
    public void MatchEnded_OwnAbandonment_ShowsEloLoss()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnAbandonment(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.True(viewModel.HasEloLoss);
    }

    [Fact]
    public void MatchEnded_RivalAbandoned_MarksRivalRowLeft()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        MatchEndRow rivalRow = viewModel.Rows.First(row => !row.IsOwn);
        Assert.Equal(Strings.MatchEndResultLeft, rivalRow.ResultText);
    }

    [Fact]
    public void MatchEnded_Ranked_ShowsRankedKind()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(Strings.MatchEndRankedKind, viewModel.KindText);
    }

    [Fact]
    public void MatchEnded_OwnWin_ShowsEloTransition()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(OwnWinEloText, viewModel.EloText);
    }

    [Fact]
    public void MatchEnded_OwnWin_ShowsSignedEloGain()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(OwnWinEloChangeText, viewModel.EloChangeText);
    }

    [Fact]
    public void MatchEnded_OwnLoss_ShowsSignedEloLoss()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.SecondTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalGoalWin(Match.SecondTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(OwnLossEloChangeText, viewModel.EloChangeText);
    }

    [Fact]
    public void MatchEnded_OwnLoss_ShowsEloLoss()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.SecondTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalGoalWin(Match.SecondTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.True(viewModel.HasEloLoss);
    }

    [Fact]
    public void MatchEnded_PrivateMatch_HidesElo()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreatePrivateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.False(viewModel.HasElo);
    }

    [Fact]
    public void MatchEnded_PrivateMatch_ShowsTheNotice()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreatePrivateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.True(viewModel.HasNotice);
    }

    [Fact]
    public void MatchEnded_PrivateMatch_ShowsPrivateNotice()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreatePrivateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(Strings.MatchEndPrivateNotice, viewModel.NoticeText);
    }

    [Fact]
    public void MatchEnded_RankedWinWithElo_HidesTheNotice()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.False(viewModel.HasNotice);
    }

    [Fact]
    public void MatchEnded_RankedGoalWithoutElo_HidesTheNotice()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRankedOwnGoalWinWithoutElo(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.False(viewModel.HasNotice);
    }

    [Theory]
    [InlineData(StandingResult.Won, MatchEndSampleFactory.MoveCount, nameof(Strings.MatchEndShortestPathVerdict))]
    [InlineData(StandingResult.Lost, MatchEndSampleFactory.MoveCount, nameof(Strings.MatchEndShortestPathVerdict))]
    [InlineData(StandingResult.Draw, NoMoves, nameof(Strings.MatchEndNoMovesVerdict))]
    [InlineData(StandingResult.Draw, OneMove, nameof(Strings.MatchEndEqualPathsVerdict))]
    public void MatchEnded_RivalLostTheConnection_AddsTheVerdictToTheReason(
        StandingResult ownResult,
        int moveCount,
        string verdictKey)
    {
        string? verdict = Strings.ResourceManager.GetString(verdictKey, Strings.Culture);
        string rivalReason = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchEndRivalLostConnectionFormat,
            JoinedMatchSampleFactory.RivalNickname);
        string expectedText = string.Join(' ', rivalReason, verdict);
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateFirstTurnDisconnection(
            Match.SecondTurnOrder,
            ownResult,
            moveCount);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(expectedText, viewModel.ReasonText);
    }

    [Fact]
    public void MatchEnded_OwnLostConnection_SaysYouDidNotComeBack()
    {
        string expectedText = string.Join(
            ' ',
            Strings.MatchEndOwnLostConnection,
            Strings.MatchEndShortestPathVerdict);
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateFirstTurnDisconnection(
            Match.FirstTurnOrder,
            StandingResult.Lost,
            MatchEndSampleFactory.MoveCount);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(expectedText, viewModel.ReasonText);
    }

    [Fact]
    public void MatchEnded_TwoPlayerDisconnection_HidesElo()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateFirstTurnDisconnection(
            Match.SecondTurnOrder,
            StandingResult.Won,
            MatchEndSampleFactory.MoveCount);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.False(viewModel.HasElo);
    }

    [Fact]
    public void MatchEnded_TwoPlayerDisconnection_ShowsTheNotice()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateFirstTurnDisconnection(
            Match.SecondTurnOrder,
            StandingResult.Won,
            MatchEndSampleFactory.MoveCount);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.True(viewModel.HasNotice);
    }

    [Fact]
    public void MatchEnded_TwoPlayerDisconnection_ShowsDisconnectionNotice()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateFirstTurnDisconnection(
            Match.SecondTurnOrder,
            StandingResult.Won,
            MatchEndSampleFactory.MoveCount);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(Strings.MatchEndDisconnectionNotice, viewModel.NoticeText);
    }

    [Fact]
    public void MatchEnded_FourPlayerDisconnection_AddsNoVerdict()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchEndRivalLostConnectionFormat,
            JoinedMatchSampleFactory.SecondRivalNickname);
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateFourPlayerSecondTurnDisconnection();

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(expectedText, viewModel.ReasonText);
    }

    [Fact]
    public void MatchEnded_FourPlayerDisconnectionWithOwnElo_HidesTheNotice()
    {
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateFourPlayerSecondTurnDisconnection();

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.False(viewModel.HasNotice);
    }

    [Fact]
    public void MatchEnded_AnyEnd_ShowsSummary()
    {
        string movesText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchEndMovesFormat,
            MatchEndSampleFactory.MoveCount);
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchEndSummaryFormat,
            movesText,
            PlayedTimeText,
            MatchEndSampleFactory.OwnRemainingWalls);
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(expectedText, viewModel.SummaryText);
    }

    [Fact]
    public void OwnParticipationEnded_SecondPlace_ShowsPlacementTitle()
    {
        string expectedText = Strings.PlacementSecond;
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs participationEnd = MatchEndSampleFactory.CreateOwnThirdTurnSecondPlace();

        _matchClient.RaiseParticipationEnded(participationEnd);

        Assert.Equal(expectedText, viewModel.TitleText);
    }

    [Fact]
    public void OwnParticipationEnded_SecondPlace_SaysMatchGoesOn()
    {
        string goesOn = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchEndGoesOnFormat,
            MatchEndSampleFactory.TwoActivePlayers);
        string expectedText = string.Join(' ', Strings.MatchEndOwnGoal, goesOn);
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs participationEnd = MatchEndSampleFactory.CreateOwnThirdTurnSecondPlace();

        _matchClient.RaiseParticipationEnded(participationEnd);

        Assert.Equal(expectedText, viewModel.ReasonText);
    }

    [Fact]
    public void OwnParticipationEnded_SecondPlace_ShowsWhoIsStillPlaying()
    {
        string[] expectedResults =
        [
            Strings.MatchEndResultGoal,
            Strings.MatchEndResultPlaying,
            Strings.MatchEndResultGoal,
            Strings.MatchEndResultPlaying,
        ];
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs participationEnd = MatchEndSampleFactory.CreateOwnThirdTurnSecondPlace();

        _matchClient.RaiseParticipationEnded(participationEnd);

        IEnumerable<string> results = viewModel.Rows.Select(row => row.ResultText);
        Assert.Equal(expectedResults, results);
    }

    [Fact]
    public void OwnParticipationEnded_Private_SaysPrivate()
    {
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs participationEnd = MatchEndSampleFactory.CreateOwnThirdTurnSecondPlace();

        _matchClient.RaiseParticipationEnded(participationEnd);

        Assert.Equal(Strings.MatchEndOwnPartKind, viewModel.KindText);
    }

    [Fact]
    public void OwnParticipationEnded_Ranked_SaysRanked()
    {
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs participationEnd = MatchEndSampleFactory.CreateRankedOwnThirdTurnSecondPlace();

        _matchClient.RaiseParticipationEnded(participationEnd);

        Assert.Equal(Strings.MatchEndOwnPartRankedKind, viewModel.KindText);
    }

    [Fact]
    public void OwnParticipationEnded_Ranked_ShowsDecidedElo()
    {
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs participationEnd = MatchEndSampleFactory.CreateRankedOwnThirdTurnSecondPlace();

        _matchClient.RaiseParticipationEnded(participationEnd);

        Assert.Equal(OwnWinEloText, viewModel.EloText);
    }

    [Fact]
    public void OwnParticipationEnded_RankedDisconnection_SaysYouDidNotComeBack()
    {
        string goesOn = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchEndGoesOnFormat,
            MatchEndSampleFactory.ThreeActivePlayers);
        string expectedText = string.Join(' ', Strings.MatchEndOwnLostConnection, goesOn);
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs participationEnd = MatchEndSampleFactory.CreateRankedOwnThirdTurnDisconnection();

        _matchClient.RaiseParticipationEnded(participationEnd);

        Assert.Equal(expectedText, viewModel.ReasonText);
    }

    [Fact]
    public void OwnParticipationEnded_RankedDisconnection_ShowsOwnDisconnectionNotice()
    {
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs participationEnd = MatchEndSampleFactory.CreateRankedOwnThirdTurnDisconnection();

        _matchClient.RaiseParticipationEnded(participationEnd);

        Assert.Equal(Strings.MatchEndOwnDisconnectionNotice, viewModel.NoticeText);
    }

    [Fact]
    public void OwnParticipationEnded_RankedWithElo_HidesTheNotice()
    {
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs participationEnd = MatchEndSampleFactory.CreateRankedOwnThirdTurnSecondPlace();

        _matchClient.RaiseParticipationEnded(participationEnd);

        Assert.False(viewModel.HasNotice);
    }

    [Fact]
    public void OtherParticipationEnded_RivalLeft_KeepsDialogClosed()
    {
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.FourthTurnOrder,
            EndedMatchReason.Abandonment);

        _matchClient.RaiseParticipationEnded(departure);

        Assert.False(viewModel.IsShown);
    }

    [Fact]
    public void RequestSearchAgain_MatchEnded_RequestsSearch()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        viewModel.SearchAgainRequested += HandleSearchAgainRequested;
        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder));
        _timeProvider.Advance(AnswerPause.Duration);

        viewModel.RequestSearchAgain();

        Assert.Equal(OneRequest, _searchAgainRequestCount);
    }

    [Fact]
    public void RequestSearchAgain_JustShown_IgnoresTheClick()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        viewModel.SearchAgainRequested += HandleSearchAgainRequested;
        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder));

        viewModel.RequestSearchAgain();

        Assert.Equal(NoRequests, _searchAgainRequestCount);
    }

    [Fact]
    public void RequestReturnToMenu_JustShown_IgnoresTheClick()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        viewModel.ReturnToMenuRequested += HandleReturnToMenuRequested;
        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder));

        viewModel.RequestReturnToMenu();

        Assert.Equal(NoRequests, _returnToMenuRequestCount);
    }

    [Fact]
    public void RequestReturnToMenu_AfterThePause_RequestsTheMenu()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        viewModel.ReturnToMenuRequested += HandleReturnToMenuRequested;
        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder));
        _timeProvider.Advance(AnswerPause.Duration);

        viewModel.RequestReturnToMenu();

        Assert.Equal(OneRequest, _returnToMenuRequestCount);
    }

    [Fact]
    public void RequestSearchAgain_FinalResultReplacesTheOwnPart_IgnoresTheClick()
    {
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();
        viewModel.SearchAgainRequested += HandleSearchAgainRequested;
        _matchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateOwnThirdTurnSecondPlace());
        _timeProvider.Advance(AnswerPause.Duration);
        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateFourPlayerSecondTurnDisconnection());

        viewModel.RequestSearchAgain();

        Assert.Equal(NoRequests, _searchAgainRequestCount);
    }

    [Fact]
    public void RequestReturnToMenu_SameEndArrivesAgain_StillAnswers()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        viewModel.ReturnToMenuRequested += HandleReturnToMenuRequested;
        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder));
        _timeProvider.Advance(AnswerPause.Duration);
        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder));

        viewModel.RequestReturnToMenu();

        Assert.Equal(OneRequest, _returnToMenuRequestCount);
    }

    [Fact]
    public void Constructor_GuestSession_CannotSearchAgain()
    {
        MatchEndViewModel viewModel = CreateGuestViewModel();

        Assert.False(viewModel.CanSearchAgain);
    }

    [Fact]
    public void Constructor_RegisteredSession_CanSearchAgain()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);

        Assert.True(viewModel.CanSearchAgain);
    }

    [Fact]
    public void MatchEnded_GuestRivalAbandonedInSpanish_NamesInvitadoInReason()
    {
        UseCulture(SpanishCultureName);
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchEndRivalAbandonmentFormat,
            SpanishGuestRivalName);
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithRival(Match.FirstTurnOrder, GuestRivalNickname);
        MatchEndViewModel viewModel = CreateViewModel(joinedMatch);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(expectedText, viewModel.ReasonText);
    }

    [Fact]
    public void MatchEnded_GuestRivalInSpanish_KeepsTheStoredNicknameInTheRow()
    {
        UseCulture(SpanishCultureName);
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithRival(Match.FirstTurnOrder, GuestRivalNickname);
        MatchEndViewModel viewModel = CreateViewModel(joinedMatch);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        MatchEndRow rivalRow = viewModel.Rows.First(row => !row.IsOwn);
        Assert.Equal(GuestRivalNickname, rivalRow.Nickname);
    }

    [Fact]
    public void Constructor_MatchEndedDuringVersus_ShowsTheResult()
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
        MatchPlayViewModel matchPlay = CreatePlayViewModel(joinedMatch);
        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder));

        MatchEndViewModel viewModel = CreateViewModel(joinedMatch, matchPlay);

        Assert.Equal(Strings.MatchEndVictoryTitle, viewModel.TitleText);
    }

    [Fact]
    public void Constructor_MatchEndedDuringVersus_StartsShown()
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
        MatchPlayViewModel matchPlay = CreatePlayViewModel(joinedMatch);
        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder));

        MatchEndViewModel viewModel = CreateViewModel(joinedMatch, matchPlay);

        Assert.True(viewModel.IsShown);
    }

    [Fact]
    public void Constructor_OwnDepartureDuringVersus_ShowsTheOwnPlace()
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateFourPlayerWithOwnThirdTurn();
        MatchPlayViewModel matchPlay = CreatePlayViewModel(joinedMatch);
        _matchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateOwnThirdTurnSecondPlace());

        MatchEndViewModel viewModel = CreateViewModel(joinedMatch, matchPlay);

        Assert.Equal(Strings.PlacementSecond, viewModel.TitleText);
    }

    [Fact]
    public void Constructor_MatchStillPlayed_StartsHidden()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);

        Assert.False(viewModel.IsShown);
    }

    [Fact]
    public void MatchEnded_OwnWin_MarksTheEloAsGain()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder));

        Assert.True(viewModel.HasEloGain);
    }

    [Fact]
    public void MatchEnded_OwnLoss_ShowsNoGain()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateRivalGoalWin(Match.FirstTurnOrder));

        Assert.False(viewModel.HasEloGain);
    }

    [Fact]
    public void MatchEnded_DrawWithTheSameElo_ShowsNoLoss()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateAgreedDrawWithTheSameElo());

        Assert.False(viewModel.HasEloLoss);
    }

    [Fact]
    public void MatchEnded_PrivateMatch_ShowsNoLoss()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreatePrivateOwnGoalWin(Match.FirstTurnOrder));

        Assert.False(viewModel.HasEloLoss);
    }

    [Fact]
    public void MatchEnded_TwoPlayers_ShowsNoPlace()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder));

        MatchEndRow ownRow = viewModel.Rows.Single(row => row.IsOwn);
        Assert.Empty(ownRow.PlaceText);
    }

    [Fact]
    public void OwnParticipationEnded_SecondPlace_ShowsTheOwnPlace()
    {
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();

        _matchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateOwnThirdTurnSecondPlace());

        MatchEndRow ownRow = viewModel.Rows.Single(row => row.IsOwn);
        string expectedPlace = MatchEndSampleFactory.SecondPlacement.ToString(CultureInfo.CurrentCulture);
        Assert.Equal(expectedPlace, ownRow.PlaceText);
    }

    [Fact]
    public void OwnParticipationEnded_SecondPlace_ShowsDialog()
    {
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();

        _matchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateOwnThirdTurnSecondPlace());

        Assert.True(viewModel.IsShown);
    }

    [Fact]
    public void OwnParticipationEnded_SecondPlace_ShowsSummary()
    {
        MatchEndViewModel viewModel = CreateFourPlayerViewModel();

        _matchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateOwnThirdTurnSecondPlace());

        Assert.Contains(PlayedTimeText, viewModel.SummaryText, StringComparison.Ordinal);
    }

    [Fact]
    public void MatchEnded_AnyEnd_TellsThatTheRowsChanged()
    {
        MatchEndViewModel viewModel = CreateTwoPlayerViewModel(Match.FirstTurnOrder);
        int changeCount = 0;
        viewModel.RowsChanged += (_, _) => changeCount++;

        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder));

        Assert.Equal(OneRequest, changeCount);
    }

    [Fact]
    public void MatchEnded_RivalTakenOutWhileAway_SaysTheRivalLostTheConnection()
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
        MatchPlayViewModel matchPlay = CreatePlayViewModel(joinedMatch);
        MatchEndViewModel viewModel = CreateViewModel(joinedMatch, matchPlay);
        viewModel.FollowConnection(CreateConnection(joinedMatch, matchPlay));
        _matchClient.RaiseOpponentDisconnected(CreateRivalDisconnection());

        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder));

        string expectedReason = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchEndRivalLostConnectionFormat,
            JoinedMatchSampleFactory.RivalNickname);
        Assert.Equal(expectedReason, viewModel.ReasonText);
    }

    private MatchConnectionViewModel CreateConnection(JoinedMatch joinedMatch, MatchPlayViewModel matchPlay)
    {
        Func<MatchConnectionViewModel> createConnection = () => new MatchConnectionViewModel(
            joinedMatch,
            matchPlay,
            new FakeNotificationClient(),
            _matchClient,
            _timeProvider);
        MatchConnectionViewModel connection = InlineUiContext.CreateViewModel(createConnection);
        _createdViewModels.Add(connection);
        return connection;
    }

    private static OpponentConnectionEventArgs CreateRivalDisconnection()
    {
        return new OpponentConnectionEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            TurnOrder = Match.SecondTurnOrder,
        };
    }

    private MatchEndViewModel CreateTwoPlayerViewModel(byte ownTurnOrder)
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(ownTurnOrder);
        return CreateViewModel(joinedMatch);
    }

    private MatchEndViewModel CreateFourPlayerViewModel()
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateFourPlayerWithOwnThirdTurn();
        return CreateViewModel(joinedMatch);
    }

    private MatchEndViewModel CreateGuestViewModel()
    {
        JoinedMatch registeredMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
        LoggedInSession registeredSession = registeredMatch.Session;
        var guestSession = new LoggedInSession(
            registeredSession.Token,
            registeredSession.Nickname,
            registeredSession.PreferredLanguage)
        {
            IsGuest = true,
        };
        var guestMatch = new JoinedMatch(guestSession, registeredMatch.FoundMatch);
        return CreateViewModel(guestMatch);
    }

    private MatchEndViewModel CreateViewModel(JoinedMatch joinedMatch)
    {
        MatchPlayViewModel matchPlayViewModel = CreatePlayViewModel(joinedMatch);
        return CreateViewModel(joinedMatch, matchPlayViewModel);
    }

    private MatchPlayViewModel CreatePlayViewModel(JoinedMatch joinedMatch)
    {
        Func<MatchPlayViewModel> createPlayViewModel = () => new MatchPlayViewModel(
            joinedMatch,
            _matchClient,
            _timeProvider);
        MatchPlayViewModel matchPlayViewModel = InlineUiContext.CreateViewModel(createPlayViewModel);
        _createdViewModels.Add(matchPlayViewModel);
        return matchPlayViewModel;
    }

    private MatchEndViewModel CreateViewModel(JoinedMatch joinedMatch, MatchPlayViewModel matchPlayViewModel)
    {
        var viewModel = new MatchEndViewModel(joinedMatch, matchPlayViewModel, _timeProvider);
        _createdViewModels.Add(viewModel);
        return viewModel;
    }

    private void HandleReturnToMenuRequested(object? sender, EventArgs e)
    {
        _returnToMenuRequestCount++;
    }

    private void HandleSearchAgainRequested(object? sender, EventArgs e)
    {
        _searchAgainRequestCount++;
    }

    private static void UseCulture(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
    }
}
