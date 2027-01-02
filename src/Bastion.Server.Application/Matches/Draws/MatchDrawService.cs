using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Draws;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Matches.Draws;

/// <inheritdoc/>
public sealed class MatchDrawService : IMatchDrawService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchDrawService));

    private readonly ISessionVerifier _sessionVerifier;
    private readonly IMatchRepository _matchRepository;
    private readonly IMatchCloser _matchCloser;
    private readonly IMatchDrawNotifier _drawNotifier;
    private readonly ConfirmedMatchSave _confirmedSave;

    public MatchDrawService(
        ISessionVerifier sessionVerifier,
        IMatchRepository matchRepository,
        IMatchCloser matchCloser,
        IMatchDrawNotifier drawNotifier)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(matchCloser);
        ArgumentNullException.ThrowIfNull(drawNotifier);

        _sessionVerifier = sessionVerifier;
        _matchRepository = matchRepository;
        _matchCloser = matchCloser;
        _drawNotifier = drawNotifier;
        _confirmedSave = new ConfirmedMatchSave(matchRepository);
    }

    /// <inheritdoc/>
    public void OfferDraw(string sessionToken, int matchId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        Match match = FindPlayedMatch(player, matchId, now);
        Lookup<DrawOfferRejection> foundRejection = match.FindDrawOfferRejection(player.AccountId);
        if (foundRejection.IsFound)
        {
            DrawOfferRejection rejection = foundRejection.GetValue();
            _logger.Info(
                $"A draw offer was turned down. AccountId={player.AccountId}; MatchId={matchId}; "
                + $"Reason={rejection.Reason}; MovesLeft={rejection.MovesLeft}");
            throw new DrawOfferRejectedException(rejection);
        }

        DrawOfferOutcome outcome = match.OfferDraw(player.AccountId, now);
        if (outcome == DrawOfferOutcome.Agreed)
        {
            CloseByAgreement(match, player, now);
            return;
        }

        SaveDrawOffer(match, storedMatch => storedMatch.HasPendingDrawOfferFrom(player.AccountId));
        _logger.Info($"A player offered a draw. AccountId={player.AccountId}; MatchId={matchId}");
        Participation offerer = match.GetParticipation(player.AccountId);
        List<int> recipientAccountIds = ListOtherAccountIds(match, player.AccountId);
        _drawNotifier.NotifyDrawOffered(matchId, recipientAccountIds, offerer.TurnOrder);
    }

    /// <inheritdoc/>
    public void RespondToDraw(string sessionToken, DrawAnswer answer, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(answer);

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        Match match = FindPlayedMatch(player, answer.MatchId, now);
        if (!match.HasPendingDrawOfferFor(player.AccountId))
        {
            throw new DrawNotPendingException();
        }

        if (answer.IsAccepted)
        {
            match.AcceptDraw(player.AccountId, now);
            CloseByAgreement(match, player, now);
            return;
        }

        match.RejectDraw(player.AccountId, now);
        SaveDrawOffer(match, storedMatch => !storedMatch.HasPendingDrawOfferFor(player.AccountId));
        _logger.Info($"A player rejected a draw. AccountId={player.AccountId}; MatchId={answer.MatchId}");
        List<int> recipientAccountIds = ListOtherAccountIds(match, player.AccountId);
        _drawNotifier.NotifyDrawRejected(answer.MatchId, recipientAccountIds);
    }

    private Match FindPlayedMatch(ConnectedPlayer player, int matchId, DateTime now)
    {
        Lookup<Match> foundMatch = _matchRepository.FindMatch(matchId);
        if (!foundMatch.IsFound || !foundMatch.GetValue().IsPlayedBy(player.AccountId))
        {
            _logger.Warn(
                "A player without an active participation tried to offer or answer a draw. "
                + $"AccountId={player.AccountId}; MatchId={matchId}");
            throw new MatchNotJoinedException();
        }

        Match match = foundMatch.GetValue();
        if (match.HasClockRunOut(now))
        {
            _matchCloser.ExpireClock(match, now);
        }

        if (!match.IsPlayedBy(player.AccountId))
        {
            throw new MatchNotJoinedException();
        }

        return match;
    }

    private void CloseByAgreement(Match match, ConnectedPlayer player, DateTime now)
    {
        _matchCloser.CloseWithoutMove(match, player.AccountId, now);
        _logger.Info($"The players agreed a draw. AccountId={player.AccountId}; MatchId={match.MatchId}");
        _matchCloser.AnnounceEnd(match, player.AccountId);
    }

    private void SaveDrawOffer(Match match, Predicate<Match> isSaved)
    {
        Action saveDrawOffer = () => _matchRepository.SaveDrawOffer(match);
        _confirmedSave.Run(match.MatchId, saveDrawOffer, isSaved);
    }

    private static List<int> ListOtherAccountIds(Match match, int accountId)
    {
        IEnumerable<int> otherAccountIds = match.Participations
            .Where(participation => participation.AccountId != accountId)
            .Select(participation => participation.AccountId);
        return [.. otherAccountIds];
    }
}
