using System;
using Bastion.Domain.Common;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Matches.Abandonment;

/// <inheritdoc/>
public sealed class MatchAbandonmentService : IMatchAbandonmentService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchAbandonmentService));

    private readonly ISessionVerifier _sessionVerifier;
    private readonly IMatchRepository _matchRepository;
    private readonly IMatchCloser _matchCloser;
    private readonly IMatchGate _matchGate;
    private readonly ConfirmedMatchSave _confirmedSave;

    public MatchAbandonmentService(
        ISessionVerifier sessionVerifier,
        IMatchRepository matchRepository,
        IMatchCloser matchCloser,
        IMatchGate matchGate)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(matchCloser);
        ArgumentNullException.ThrowIfNull(matchGate);

        _sessionVerifier = sessionVerifier;
        _matchRepository = matchRepository;
        _matchCloser = matchCloser;
        _matchGate = matchGate;
        _confirmedSave = new ConfirmedMatchSave(matchRepository);
    }

    /// <inheritdoc/>
    public void AbandonMatch(string sessionToken, int matchId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        Match match = FindAbandonableMatch(player, matchId);
        _matchCloser.SettleOverdue(match, now);
        if (!match.CanBeAbandonedBy(player.AccountId))
        {
            _logger.Info(
                "A player tried to leave when already out of the match. "
                + $"AccountId={player.AccountId}; MatchId={matchId}");
            throw new MatchNotJoinedException();
        }

        match.Abandon(player.AccountId, now);
        bool isMatchOver = match.IsFinished();
        SaveAbandonment(match, player.AccountId, now);
        _logger.Info(
            $"A player left the match. AccountId={player.AccountId}; MatchId={matchId}; IsMatchOver={isMatchOver}");
        AnnounceAbandonment(match, player.AccountId, now);
    }

    /// <inheritdoc/>
    public void AbandonForSanction(int accountId, DateTime now)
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

        Action abandonMatch = () => AbandonSanctionedMatch(accountId, matchId, now);
        _matchGate.Run(matchId, abandonMatch);
    }

    /// <inheritdoc/>
    public AbandonmentPreview PreviewAbandonment(string sessionToken, int matchId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        Match match = FindAbandonableMatch(player, matchId);
        AbandonmentPreview preview = match.PreviewAbandonment(player.AccountId, now);
        return preview;
    }

    private void AbandonSanctionedMatch(int accountId, int matchId, DateTime now)
    {
        Lookup<Match> foundMatch = _matchRepository.FindMatch(matchId);
        if (!foundMatch.IsFound || !foundMatch.GetValue().CanBeAbandonedBy(accountId))
        {
            return;
        }

        Match match = foundMatch.GetValue();
        _matchCloser.SettleOverdue(match, now);
        if (!match.CanBeAbandonedBy(accountId))
        {
            return;
        }

        match.Abandon(accountId, now);
        bool isMatchOver = match.IsFinished();
        SaveAbandonment(match, accountId, now);
        _logger.Info(
            $"A sanctioned player was taken out of the match. AccountId={accountId}; MatchId={matchId}; " +
            $"IsMatchOver={isMatchOver}");
        AnnounceAbandonment(match, accountId, now);
    }

    private Match FindAbandonableMatch(ConnectedPlayer player, int matchId)
    {
        Lookup<Match> foundMatch = _matchRepository.FindMatch(matchId);
        if (!foundMatch.IsFound || !foundMatch.GetValue().CanBeAbandonedBy(player.AccountId))
        {
            _logger.Warn(
                "A player without an active participation tried to leave the match or see what leaving costs. "
                + $"AccountId={player.AccountId}; MatchId={matchId}");
            throw new MatchNotJoinedException();
        }

        return foundMatch.GetValue();
    }

    private void SaveAbandonment(Match match, int abandoningAccountId, DateTime now)
    {
        if (match.IsFinished())
        {
            _matchCloser.CloseWithoutMove(match, abandoningAccountId, now);
            return;
        }

        byte boardSize = MatchBoardSize.Find(_matchRepository, match);
        match.SkipBlockedPlayers(boardSize);
        Action saveDeparture = () => _matchRepository.SaveDeparture(match);
        _confirmedSave.Run(match.MatchId, saveDeparture, storedMatch => !storedMatch.IsPlayedBy(abandoningAccountId));
    }

    private void AnnounceAbandonment(Match match, int abandoningAccountId, DateTime now)
    {
        if (match.IsFinished())
        {
            _matchCloser.AnnounceEnd(match, abandoningAccountId);
            return;
        }

        _matchCloser.AnnounceDeparture(match, abandoningAccountId, now);
    }
}
