using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Matches.Connection;

/// <inheritdoc/>
public sealed class MatchConnectionService : IMatchConnectionService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchConnectionService));

    private readonly ISessionVerifier _sessionVerifier;
    private readonly IMatchRepository _matchRepository;
    private readonly IMatchCloser _matchCloser;
    private readonly IMatchConnectionNotifier _connectionNotifier;
    private readonly IMatchGate _matchGate;
    private readonly IPlayingDevice _playingDevice;
    private readonly ConfirmedMatchSave _confirmedSave;

    public MatchConnectionService(
        ISessionVerifier sessionVerifier,
        IMatchRepository matchRepository,
        IMatchCloser matchCloser,
        IMatchConnectionNotifier connectionNotifier,
        IMatchGate matchGate,
        IPlayingDevice playingDevice)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(matchCloser);
        ArgumentNullException.ThrowIfNull(connectionNotifier);
        ArgumentNullException.ThrowIfNull(matchGate);
        ArgumentNullException.ThrowIfNull(playingDevice);

        _sessionVerifier = sessionVerifier;
        _matchRepository = matchRepository;
        _matchCloser = matchCloser;
        _connectionNotifier = connectionNotifier;
        _matchGate = matchGate;
        _playingDevice = playingDevice;
        _confirmedSave = new ConfirmedMatchSave(matchRepository);
    }

    /// <inheritdoc/>
    public void MarkDisconnected(int accountId, DateTime now)
    {
        Lookup<int> foundMatchId = _matchRepository.FindUnfinishedMatchId(accountId);
        if (!foundMatchId.IsFound)
        {
            return;
        }

        int matchId = foundMatchId.GetValue();
        if (_matchGate.HasPendingClosure(matchId))
        {
            return;
        }

        Action disconnectFromMatch = () => DisconnectFromMatch(accountId, matchId, now);
        _matchGate.Run(matchId, disconnectFromMatch);
    }

    /// <inheritdoc/>
    public Lookup<MatchSnapshot> FindOngoingMatch(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        Lookup<int> foundMatchId = _matchRepository.FindUnfinishedMatchId(player.AccountId);
        if (!foundMatchId.IsFound)
        {
            return Lookup.Missing<MatchSnapshot>($"AccountId={player.AccountId}");
        }

        Lookup<Match> foundMatch = _matchRepository.FindMatch(foundMatchId.GetValue());
        if (!foundMatch.IsFound)
        {
            return Lookup.Missing<MatchSnapshot>($"AccountId={player.AccountId}");
        }

        MatchSnapshot snapshot = TakeSnapshot(foundMatch.GetValue(), player.AccountId, now);
        return Lookup.Found(snapshot);
    }

    /// <inheritdoc/>
    public Lookup<int> FindMissedMatchId(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        DateTime missedSince = now - MatchConnectionPolicy.MissedEndLifetime;
        return _matchRepository.FindMissedMatchId(player.AccountId, missedSince);
    }

    /// <inheritdoc/>
    public MatchSnapshot RejoinMatch(string sessionToken, int matchId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        PlayerSession session = _sessionVerifier.VerifySession(sessionToken, now);
        Match match = FindParticipatedMatch(player, matchId);
        _matchCloser.ExpireOverdueClock(match, now);
        if (match.IsFinished())
        {
            int decidingAccountId = MatchDecider.FindAccountId(match);
            MatchEndNotice ending = _matchCloser.DescribeEnd(match, decidingAccountId);
            MatchSnapshot endedSnapshot = TakeSnapshot(match, player.AccountId, now) with { Ending = ending };
            RecordReturnAfterEnd(match, player.AccountId);
            return endedSnapshot;
        }

        if (!match.IsPlayedBy(player.AccountId))
        {
            ParticipationEndNotice ownDeparture = _matchCloser.DescribeDeparture(match, player.AccountId, now);
            MatchSnapshot departedSnapshot = TakeSnapshot(match, player.AccountId, now) with { OwnDeparture = ownDeparture };
            RecordReturnAfterEnd(match, player.AccountId);
            return departedSnapshot;
        }

        if (_playingDevice.IsConnected(session))
        {
            _playingDevice.MoveTo(session);
            ReconnectToMatch(match, player.AccountId);
        }

        return TakeSnapshot(match, player.AccountId, now);
    }

    /// <inheritdoc/>
    public MatchSnapshot ResumeMatch(string sessionToken, int matchId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        PlayerSession session = _sessionVerifier.VerifySession(sessionToken, now);
        if (!_playingDevice.HasChosenAnotherDevice(session))
        {
            return RejoinMatch(sessionToken, matchId, now);
        }

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        Match match = FindParticipatedMatch(player, matchId);
        if (!match.IsPlayedBy(player.AccountId))
        {
            return RejoinMatch(sessionToken, matchId, now);
        }

        _logger.Info(
            $"A game went on with the match on another device. AccountId={player.AccountId}; MatchId={matchId}");
        return TakeSnapshot(match, player.AccountId, now) with { IsPlayedElsewhere = true };
    }

    /// <inheritdoc/>
    public void RecoverMatchesAfterRestart(DateTime serverStartedAt, DateTime now)
    {
        _matchGate.Close();
        IEnumerable<Match> interruptedMatches = _matchRepository.FindMatchesInProgress()
            .Where(match => match.StartedAt < serverStartedAt);
        List<Match> matches = [.. interruptedMatches];
        foreach (Match match in matches)
        {
            match.RecoverAfterRestart(now);
        }

        _matchRepository.SaveRecoveredMatches(matches);
        _matchGate.Open();
        _logger.Info($"The matches in progress were picked up after the restart. MatchCount={matches.Count}");
    }

    private void DisconnectFromMatch(int accountId, int matchId, DateTime now)
    {
        Lookup<Match> foundMatch = _matchRepository.FindMatch(matchId);
        if (!foundMatch.IsFound || !foundMatch.GetValue().IsPlayedBy(accountId))
        {
            return;
        }

        Match match = foundMatch.GetValue();
        Participation disconnecting = match.GetParticipation(accountId);
        if (!disconnecting.IsConnected || _playingDevice.HasPlayingDevice(accountId))
        {
            return;
        }

        match.Disconnect(accountId, now);
        SaveConnection(match, storedMatch => !storedMatch.GetParticipation(accountId).IsConnected);
        _logger.Info($"A player lost the connection to the match. AccountId={accountId}; MatchId={matchId}");
        var disconnection = new OpponentDisconnection(disconnecting.TurnOrder, now);
        List<int> recipientAccountIds = ListOtherAccountIds(match, accountId);
        _connectionNotifier.NotifyOpponentDisconnected(matchId, recipientAccountIds, disconnection);
    }

    private void RecordReturnAfterEnd(Match match, int accountId)
    {
        if (match.GetParticipation(accountId).IsConnected)
        {
            return;
        }

        match.ReturnAfterEnd(accountId);
        try
        {
            _matchRepository.SaveConnection(match);
            _logger.Info($"A player saw how a missed match ended. AccountId={accountId}; MatchId={match.MatchId}");
        }
        catch (MatchRepositoryException ex)
        {
            _logger.Warn(
                "It could not be saved that a player saw how a missed match ended; it will be shown again. "
                + $"AccountId={accountId}; MatchId={match.MatchId}",
                ex);
        }
    }

    private void SaveConnection(Match match, Predicate<Match> isSaved)
    {
        Action saveConnection = () => _matchRepository.SaveConnection(match);
        _confirmedSave.Run(match.MatchId, saveConnection, isSaved);
    }

    private static List<int> ListOtherAccountIds(Match match, int accountId)
    {
        IEnumerable<int> otherAccountIds = match.Participations
            .Where(participation => participation.AccountId != accountId)
            .Select(participation => participation.AccountId);
        return [.. otherAccountIds];
    }

    private MatchSnapshot TakeSnapshot(Match match, int requestingAccountId, DateTime now)
    {
        byte boardSize = MatchBoardSize.Find(_matchRepository, match);
        IEnumerable<int> participantAccountIds = match.Participations.Select(participation => participation.AccountId);
        List<int> accountIds = [.. participantAccountIds];
        IReadOnlyDictionary<int, string> nicknames = _matchRepository.FindNicknames(accountIds);
        return new MatchSnapshot
        {
            Match = match,
            BoardSize = boardSize,
            NicknamesByAccountId = nicknames,
            TakenAt = now,
            RequestingAccountId = requestingAccountId,
        };
    }

    private Match FindParticipatedMatch(ConnectedPlayer player, int matchId)
    {
        Lookup<Match> foundMatch = _matchRepository.FindMatch(matchId);
        if (!foundMatch.IsFound || !HasParticipation(foundMatch.GetValue(), player.AccountId))
        {
            _logger.Warn(
                "A player tried to return to or claim in a match they never played. "
                + $"AccountId={player.AccountId}; MatchId={matchId}");
            throw new MatchNotJoinedException();
        }

        return foundMatch.GetValue();
    }

    private static bool HasParticipation(Match match, int accountId)
    {
        return match.Participations.Any(participation => participation.AccountId == accountId);
    }

    private void ReconnectToMatch(Match match, int accountId)
    {
        Participation returning = match.GetParticipation(accountId);
        if (returning.IsConnected)
        {
            return;
        }

        match.Reconnect(accountId);
        SaveConnection(match, storedMatch => storedMatch.GetParticipation(accountId).IsConnected);
        _logger.Info($"A player came back to the match. AccountId={accountId}; MatchId={match.MatchId}");
        List<int> recipientAccountIds = ListOtherAccountIds(match, accountId);
        _connectionNotifier.NotifyOpponentReconnected(match.MatchId, recipientAccountIds, returning.TurnOrder);
    }
}
