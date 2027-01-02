using System;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Clock;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matches.Connection;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Matches;

public sealed class TestMatchConnectionService
{
    private const int MatchId = 41;
    private const int UnknownMatchId = 99;
    private const int FirstAccountId = 12;
    private const int SecondAccountId = 13;
    private const int ThirdAccountId = 14;
    private const int FourthAccountId = 15;
    private const int OutsiderAccountId = 5;
    private const string FirstNickname = "marta_muros";
    private const string SecondNickname = "pedro_peon";
    private const string OutsiderNickname = "nico_nuevo";
    private const string FirstToken = "first-token";
    private const string SecondToken = "second-token";
    private const string OutsiderToken = "outsider-token";
    private const short StartingElo = 1000;
    private const byte ClockMinutes = 5;

    private static readonly DateTime _startedAt = new(2026, 11, 19, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _disconnectedAt = new(2026, 11, 19, 18, 1, 0, DateTimeKind.Utc);
    private static readonly DateTime _halfMinuteLater = _disconnectedAt.AddSeconds(30);
    private static readonly DateTime _fullDelayLater = _disconnectedAt + MatchConnectionPolicy.ReturnDelay;
    private static readonly DateTime _afterClockRanOut = new(2026, 11, 19, 18, 6, 0, DateTimeKind.Utc);
    private static readonly DateTime _restartedAt = new(2026, 11, 19, 18, 30, 0, DateTimeKind.Utc);
    private static readonly ConnectedPlayer _firstPlayer = new(FirstAccountId, FirstNickname);
    private static readonly ConnectedPlayer _secondPlayer = new(SecondAccountId, SecondNickname);
    private static readonly ConnectedPlayer _outsider = new(OutsiderAccountId, OutsiderNickname);

    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly FakeMatchRepository _matchRepository = new();
    private readonly FakeMatchEndNotifier _matchEndNotifier = new();
    private readonly MatchClosureStore _closureStore = new();
    private readonly MatchReviewLog _reviewLog = new();
    private readonly FakeMatchConnectionNotifier _connectionNotifier = new();
    private readonly FakePlayingDevice _playingDevice = new();
    private readonly MatchGate _matchGate;
    private readonly MatchConnectionService _connectionService;

    public TestMatchConnectionService()
    {
        var matchCloser = new MatchCloser(_matchRepository, _matchEndNotifier, _closureStore, _reviewLog);
        _matchGate = new MatchGate(_closureStore);
        _connectionService = new MatchConnectionService(
            _sessionVerifier, _matchRepository, matchCloser, _connectionNotifier, _matchGate, _playingDevice);
        _sessionVerifier.Add(FirstToken, _firstPlayer);
        _sessionVerifier.Add(SecondToken, _secondPlayer);
        _sessionVerifier.Add(OutsiderToken, _outsider);
        _matchRepository.NicknamesByAccountId[FirstAccountId] = FirstNickname;
        _matchRepository.NicknamesByAccountId[SecondAccountId] = SecondNickname;
    }

    [Fact]
    public void MarkDisconnected_PlayerInMatch_SavesTheDisconnection()
    {
        AddMatch();

        _connectionService.MarkDisconnected(SecondAccountId, _disconnectedAt);

        Match savedMatch = _matchRepository.MatchesSavedWithConnection.Single();
        Assert.False(savedMatch.GetParticipation(SecondAccountId).IsConnected);
    }

    [Fact]
    public void MarkDisconnected_PlayerInMatch_TellsTheRivalWhoDropped()
    {
        AddMatch();

        _connectionService.MarkDisconnected(SecondAccountId, _disconnectedAt);

        OpponentDisconnection disconnection = _connectionNotifier.Disconnections.Single();
        Assert.Equal(Match.SecondTurnOrder, disconnection.TurnOrder);
    }

    [Fact]
    public void MarkDisconnected_PlayerInMatch_NotifiesOnlyTheOtherPlayers()
    {
        AddMatch();
        int[] expectedRecipients = [FirstAccountId];

        _connectionService.MarkDisconnected(SecondAccountId, _disconnectedAt);

        Assert.Equal(expectedRecipients, _connectionNotifier.DisconnectionRecipients);
    }

    [Fact]
    public void MarkDisconnected_PlayerWithoutMatch_SavesNothing()
    {
        _connectionService.MarkDisconnected(OutsiderAccountId, _disconnectedAt);

        Assert.Empty(_matchRepository.MatchesSavedWithConnection);
    }

    [Fact]
    public void MarkDisconnected_EndWaitingToBeSaved_SavesNothing()
    {
        KeepClosure();

        _connectionService.MarkDisconnected(SecondAccountId, _disconnectedAt);

        Assert.Empty(_matchRepository.MatchesSavedWithConnection);
    }

    [Fact]
    public void MarkDisconnected_MatchNoLongerStored_NotifiesNothing()
    {
        AddMatch();
        _matchRepository.MatchesById.Clear();

        _connectionService.MarkDisconnected(SecondAccountId, _disconnectedAt);

        Assert.Empty(_connectionNotifier.Disconnections);
    }

    [Fact]
    public void MarkDisconnected_AlreadyOutOfAFourPlayerMatch_NotifiesNothing()
    {
        Match match = AddFourPlayerMatch();
        match.Abandon(SecondAccountId, _disconnectedAt);

        _connectionService.MarkDisconnected(SecondAccountId, _halfMinuteLater);

        Assert.Empty(_connectionNotifier.Disconnections);
    }

    [Fact]
    public void MarkDisconnected_BackOnANewChannel_KeepsThePlayerConnected()
    {
        Match match = AddMatch();
        _connectionService.RejoinMatch(SecondToken, MatchId, _halfMinuteLater);

        _connectionService.MarkDisconnected(SecondAccountId, _halfMinuteLater);

        Assert.True(match.GetParticipation(SecondAccountId).IsConnected);
    }

    [Fact]
    public void MarkDisconnected_AlreadyDisconnected_NotifiesNothing()
    {
        Match match = AddMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);

        _connectionService.MarkDisconnected(SecondAccountId, _halfMinuteLater);

        Assert.Empty(_connectionNotifier.Disconnections);
    }

    [Fact]
    public void FindOngoingMatch_PlayerInMatch_ReturnsTheMatch()
    {
        Match match = AddMatch();

        Lookup<MatchSnapshot> foundSnapshot = _connectionService.FindOngoingMatch(SecondToken, _halfMinuteLater);

        Assert.Same(match, foundSnapshot.GetValue().Match);
    }

    [Fact]
    public void FindOngoingMatch_PlayerDisconnected_KeepsThePlayerDisconnected()
    {
        Match match = AddMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);

        _connectionService.FindOngoingMatch(SecondToken, _halfMinuteLater);

        Assert.False(match.GetParticipation(SecondAccountId).IsConnected);
    }

    [Fact]
    public void FindOngoingMatch_PlayerWithoutMatch_ReturnsNothing()
    {
        Lookup<MatchSnapshot> foundSnapshot = _connectionService.FindOngoingMatch(OutsiderToken, _halfMinuteLater);

        Assert.False(foundSnapshot.IsFound);
    }

    [Fact]
    public void RejoinMatch_DisconnectedPlayer_MarksThePlayerConnected()
    {
        Match match = AddMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);

        _connectionService.RejoinMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.True(match.GetParticipation(SecondAccountId).IsConnected);
    }

    [Fact]
    public void RejoinMatch_DisconnectedPlayer_TellsTheRivalWhoCameBack()
    {
        Match match = AddMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);

        _connectionService.RejoinMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.Equal(Match.SecondTurnOrder, _connectionNotifier.ReconnectedTurnOrders.Single());
    }

    [Fact]
    public void ResumeMatch_NoOtherDeviceChosen_MarksThePlayerConnected()
    {
        Match match = AddMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);

        _connectionService.ResumeMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.True(match.GetParticipation(SecondAccountId).IsConnected);
    }

    [Fact]
    public void ResumeMatch_NoOtherDeviceChosen_IsPlayedHere()
    {
        AddMatch();

        MatchSnapshot snapshot = _connectionService.ResumeMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.False(snapshot.IsPlayedElsewhere);
    }

    [Fact]
    public void ResumeMatch_OtherDeviceChosen_SaysTheMatchIsPlayedElsewhere()
    {
        AddMatch();
        _playingDevice.IsAnotherDeviceChosen = true;

        MatchSnapshot snapshot = _connectionService.ResumeMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.True(snapshot.IsPlayedElsewhere);
    }

    [Fact]
    public void ResumeMatch_OtherDeviceChosen_LeavesTheMatchThere()
    {
        AddMatch();
        _playingDevice.IsAnotherDeviceChosen = true;

        _connectionService.ResumeMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.Empty(_playingDevice.TakenBySessions);
    }

    [Fact]
    public void ResumeMatch_OtherDeviceChosenAndMatchOver_ReturnsTheEnd()
    {
        Match match = AddMatch();
        match.Abandon(FirstAccountId, _halfMinuteLater);
        _playingDevice.IsAnotherDeviceChosen = true;

        MatchSnapshot snapshot = _connectionService.ResumeMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.NotNull(snapshot.Ending);
    }

    [Fact]
    public void ResumeMatch_NullSessionToken_ThrowsArgumentNullException()
    {
        Action resumeMatch = () => _connectionService.ResumeMatch(null!, MatchId, _halfMinuteLater);

        Assert.Throws<ArgumentNullException>("sessionToken", resumeMatch);
    }

    [Fact]
    public void RejoinMatch_WithoutNotificationChannel_KeepsThePlayerDisconnected()
    {
        Match match = AddMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);
        _playingDevice.ConnectedSessions.Clear();

        _connectionService.RejoinMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.False(match.GetParticipation(SecondAccountId).IsConnected);
    }

    [Fact]
    public void RejoinMatch_WithoutNotificationChannel_KeepsThePlayingDevice()
    {
        AddMatch();
        _playingDevice.ConnectedSessions.Clear();

        _connectionService.RejoinMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.Empty(_playingDevice.TakenBySessions);
    }

    [Fact]
    public void RejoinMatch_WithoutNotificationChannel_ReturnsTheMatch()
    {
        Match match = AddMatch();
        _playingDevice.ConnectedSessions.Clear();

        MatchSnapshot snapshot = _connectionService.RejoinMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.Same(match, snapshot.Match);
    }

    [Fact]
    public void RejoinMatch_ConnectedPlayer_NotifiesNothing()
    {
        AddMatch();

        _connectionService.RejoinMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.Empty(_connectionNotifier.ReconnectedTurnOrders);
    }

    [Fact]
    public void RejoinMatch_OngoingMatch_PlaysFromThatDevice()
    {
        AddMatch();

        _connectionService.RejoinMatch(SecondToken, MatchId, _halfMinuteLater);

        var expectedSession = new PlayerSession(FakeSessionVerifier.OnlySessionId, SecondAccountId);
        Assert.Equal([expectedSession], _playingDevice.TakenBySessions);
    }

    [Fact]
    public void RejoinMatch_DecidedWhileAway_KeepsThePlayingDevice()
    {
        AddMatchDecidedWhileSecondWasAway();

        _connectionService.RejoinMatch(SecondToken, MatchId, _fullDelayLater);

        Assert.Empty(_playingDevice.TakenBySessions);
    }

    [Fact]
    public void RejoinMatch_ClockRanOutWhileAway_ReturnsTheEnding()
    {
        Match match = AddMatch();
        match.Disconnect(FirstAccountId, _disconnectedAt);

        MatchSnapshot snapshot = _connectionService.RejoinMatch(FirstToken, MatchId, _afterClockRanOut);

        Assert.Equal(MatchEndReason.Timeout, snapshot.Ending?.EndReason);
    }

    [Fact]
    public void RejoinMatch_ClockRanOutDuringAPause_ReturnsTheMatchStillPlayed()
    {
        AddMatch();
        _reviewLog.RecordReview(_disconnectedAt);

        MatchSnapshot snapshot = _connectionService.RejoinMatch(FirstToken, MatchId, _afterClockRanOut);

        Assert.Null(snapshot.Ending);
    }

    [Fact]
    public void RejoinMatch_DecidedWhileAway_ReturnsTheAbsentPlayerAsDeciding()
    {
        AddMatchDecidedWhileSecondWasAway();

        MatchSnapshot snapshot = _connectionService.RejoinMatch(SecondToken, MatchId, _fullDelayLater);

        Assert.Equal(Match.SecondTurnOrder, snapshot.Ending?.DecidingTurnOrder);
    }

    [Fact]
    public void RejoinMatch_DecidedWhileAway_ReturnsTheDisconnectionEnd()
    {
        AddMatchDecidedWhileSecondWasAway();

        MatchSnapshot snapshot = _connectionService.RejoinMatch(SecondToken, MatchId, _fullDelayLater);

        Assert.Equal(MatchEndReason.Disconnection, snapshot.Ending?.EndReason);
    }

    [Fact]
    public void RejoinMatch_DecidedWhileAway_CountsTheEndAsSeen()
    {
        AddMatchDecidedWhileSecondWasAway();

        _connectionService.RejoinMatch(SecondToken, MatchId, _fullDelayLater);

        Match savedMatch = _matchRepository.MatchesSavedWithConnection.Single();
        Assert.True(savedMatch.GetParticipation(SecondAccountId).IsConnected);
    }

    [Fact]
    public void RejoinMatch_TakenOutOfAFourPlayerMatchWhileAway_CountsTheDepartureAsSeen()
    {
        Match match = AddFourPlayerMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);
        match.ResolveAbsence(_fullDelayLater, GameModeSampleFactory.CreateFourPlayers().BoardSize);

        _connectionService.RejoinMatch(SecondToken, MatchId, _fullDelayLater);

        Match savedMatch = _matchRepository.MatchesSavedWithConnection.Single();
        Assert.True(savedMatch.GetParticipation(SecondAccountId).IsConnected);
    }

    [Fact]
    public void RejoinMatch_EndAlreadySeen_SavesNothingElse()
    {
        AddMatchDecidedWhileSecondWasAway();
        _connectionService.RejoinMatch(SecondToken, MatchId, _fullDelayLater);

        _connectionService.RejoinMatch(SecondToken, MatchId, _fullDelayLater);

        Assert.Single(_matchRepository.MatchesSavedWithConnection);
    }

    [Fact]
    public void RejoinMatch_SeenEndNotSaved_StillReturnsTheEnd()
    {
        AddMatchDecidedWhileSecondWasAway();
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();

        MatchSnapshot snapshot = _connectionService.RejoinMatch(SecondToken, MatchId, _fullDelayLater);

        Assert.NotNull(snapshot.Ending);
    }

    [Fact]
    public void FindMissedMatchId_MissedMatch_ReturnsIt()
    {
        _matchRepository.MissedMatchIdsByAccountId[SecondAccountId] = MatchId;

        Lookup<int> foundMatchId = _connectionService.FindMissedMatchId(SecondToken, _fullDelayLater);

        Assert.Equal(MatchId, foundMatchId.GetValue());
    }

    [Fact]
    public void FindMissedMatchId_AnyPlayer_LooksAtTheLastDay()
    {
        _connectionService.FindMissedMatchId(SecondToken, _fullDelayLater);

        Assert.Equal(_fullDelayLater.AddDays(-1), _matchRepository.MissedSince);
    }

    [Fact]
    public void FindMissedMatchId_NullSessionToken_ThrowsArgumentNullException()
    {
        Action findMissedMatchId = () => _connectionService.FindMissedMatchId(null!, _fullDelayLater);

        Assert.Throws<ArgumentNullException>("sessionToken", findMissedMatchId);
    }

    [Fact]
    public void RejoinMatch_DrawAgreedWhileAway_ReturnsTheDrawEnd()
    {
        Match match = AddMatch();
        match.OfferDraw(FirstAccountId, _disconnectedAt);
        match.AcceptDraw(SecondAccountId, _halfMinuteLater);

        MatchSnapshot snapshot = _connectionService.RejoinMatch(FirstToken, MatchId, _fullDelayLater);

        Assert.Equal(MatchEndReason.Draw, snapshot.Ending?.EndReason);
    }

    [Fact]
    public void RejoinMatch_Outsider_ThrowsMatchNotJoinedException()
    {
        AddMatch();

        Action rejoinMatch = () => _connectionService.RejoinMatch(OutsiderToken, MatchId, _halfMinuteLater);

        Assert.Throws<MatchNotJoinedException>(rejoinMatch);
    }

    [Fact]
    public void RejoinMatch_UnknownMatch_ThrowsMatchNotJoinedException()
    {
        Action rejoinMatch = () => _connectionService.RejoinMatch(FirstToken, UnknownMatchId, _halfMinuteLater);

        Assert.Throws<MatchNotJoinedException>(rejoinMatch);
    }

    [Fact]
    public void RecoverMatchesAfterRestart_MatchInProgress_SavesIt()
    {
        AddMatchInProgress();

        _connectionService.RecoverMatchesAfterRestart(_restartedAt, _restartedAt);

        Assert.Single(_matchRepository.RecoveredMatches);
    }

    [Fact]
    public void RecoverMatchesAfterRestart_MatchInProgress_StartsTheTurnAtTheRestart()
    {
        AddMatchInProgress();

        _connectionService.RecoverMatchesAfterRestart(_restartedAt, _restartedAt);

        Match recoveredMatch = _matchRepository.RecoveredMatches.Single();
        Assert.Equal(_restartedAt, recoveredMatch.TurnStartedAt);
    }

    [Fact]
    public void RecoverMatchesAfterRestart_HalfAnHourDown_LeavesTheClockRunning()
    {
        AddMatchInProgress();

        _connectionService.RecoverMatchesAfterRestart(_restartedAt, _restartedAt);

        Match recoveredMatch = _matchRepository.RecoveredMatches.Single();
        Assert.False(recoveredMatch.HasClockRunOut(_restartedAt));
    }

    [Fact]
    public void RecoverMatchesAfterRestart_MatchStartedWithTheServerUp_LeavesItAlone()
    {
        AddMatchInProgress();

        _connectionService.RecoverMatchesAfterRestart(_startedAt, _restartedAt);

        Assert.Empty(_matchRepository.RecoveredMatches);
    }

    [Fact]
    public void RecoverMatchesAfterRestart_MatchesSaved_LetsTheMatchesGoOn()
    {
        AddMatchInProgress();

        _connectionService.RecoverMatchesAfterRestart(_restartedAt, _restartedAt);

        Assert.False(_matchGate.IsClosed);
    }

    [Fact]
    public void RecoverMatchesAfterRestart_MatchesNotSaved_HoldsTheMatches()
    {
        AddMatchInProgress();
        _matchRepository.RecoverySaveFailure = new MatchRepositoryException();

        _ = Record.Exception(RecoverMatches);

        Assert.True(_matchGate.IsClosed);
    }

    private void RecoverMatches()
    {
        _connectionService.RecoverMatchesAfterRestart(_restartedAt, _restartedAt);
    }

    private void AddMatchDecidedWhileSecondWasAway()
    {
        Match match = AddMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        match.ResolveAbsence(_fullDelayLater, classicMode.BoardSize);
    }

    [Fact]
    public void MarkDisconnected_SavedButUnconfirmed_TellsTheRival()
    {
        AddMatchUnderItsOwnId();
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();

        _connectionService.MarkDisconnected(SecondAccountId, _disconnectedAt);

        Assert.Single(_connectionNotifier.Disconnections);
    }

    [Fact]
    public void MarkDisconnected_NeverSaved_ThrowsTheFailure()
    {
        AddMatchUnderItsOwnId();
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();
        _matchRepository.SaveFailing = AddMatchUnderItsOwnId;

        Action markDisconnected = () => _connectionService.MarkDisconnected(SecondAccountId, _disconnectedAt);

        Assert.Throws<MatchRepositoryException>(markDisconnected);
    }

    [Fact]
    public void RejoinMatch_ReturnSavedButUnconfirmed_TellsTheRival()
    {
        AddMatchWithSecondPlayerAway();
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();

        _connectionService.RejoinMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.Single(_connectionNotifier.ReconnectedTurnOrders);
    }

    [Fact]
    public void RejoinMatch_ReturnNeverSaved_ThrowsTheFailure()
    {
        AddMatchWithSecondPlayerAway();
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();
        _matchRepository.SaveFailing = AddMatchWithSecondPlayerAway;

        Action rejoinMatch = () => _connectionService.RejoinMatch(SecondToken, MatchId, _halfMinuteLater);

        Assert.Throws<MatchRepositoryException>(rejoinMatch);
    }

    private void AddMatchWithSecondPlayerAway()
    {
        AddMatchUnderItsOwnId();
        _matchRepository.MatchesById[MatchId].Disconnect(SecondAccountId, _disconnectedAt);
    }

    private void AddMatchUnderItsOwnId()
    {
        Match match = AddMatch();
        _matchRepository.MatchesById[match.MatchId] = match;
    }

    private void KeepClosure()
    {
        PendingMatchClosure pendingClosure = PendingMatchClosureSampleFactory.CreateAbandoned(_fullDelayLater);
        _matchRepository.UnfinishedMatchIdsByAccountId[SecondAccountId] = pendingClosure.Ending.FinishedMatch.MatchId;
        _closureStore.Keep(pendingClosure);
    }

    private Match AddFourPlayerMatch()
    {
        GameMode fourPlayerMode = GameModeSampleFactory.CreateFourPlayers();
        _matchRepository.ActiveGameMode = fourPlayerMode;
        return AddMatch(
            fourPlayerMode,
            new MatchEntrant(FirstAccountId, StartingElo),
            new MatchEntrant(SecondAccountId, StartingElo),
            new MatchEntrant(ThirdAccountId, StartingElo),
            new MatchEntrant(FourthAccountId, StartingElo));
    }

    private Match AddMatch()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        return AddMatch(
            classicMode,
            new MatchEntrant(FirstAccountId, StartingElo),
            new MatchEntrant(SecondAccountId, StartingElo));
    }

    private Match AddMatch(GameMode gameMode, params MatchEntrant[] entrants)
    {
        var format = new MatchFormat(gameMode, ClockMinutes);
        var match = Match.StartRanked(format, entrants, _startedAt);
        _matchRepository.MatchesById[MatchId] = match;
        _matchRepository.UnfinishedMatchIdsByAccountId[FirstAccountId] = MatchId;
        _matchRepository.UnfinishedMatchIdsByAccountId[SecondAccountId] = MatchId;
        _playingDevice.Connect(FirstAccountId);
        _playingDevice.Connect(SecondAccountId);
        return match;
    }

    private void AddMatchInProgress()
    {
        Match match = AddMatch();
        _matchRepository.MatchesInProgress.Add(match);
    }
}
