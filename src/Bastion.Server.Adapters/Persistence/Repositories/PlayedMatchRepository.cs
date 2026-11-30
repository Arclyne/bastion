using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.PlayedMatches;
using Microsoft.EntityFrameworkCore;

namespace Bastion.Server.Adapters.Persistence.Repositories;

public sealed class PlayedMatchRepository : IPlayedMatchRepository
{
    private const int NoFilterValues = 0;

    private readonly BastionDbContext _context;

    public PlayedMatchRepository(BastionDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public int CountFinished(PlayedMatchFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        IQueryable<Match> finishedMatches = SelectFinishedMatches(filter);
        return finishedMatches.Count();
    }

    public IReadOnlyList<PlayedMatch> ListFinishedPage(PlayedMatchFilter filter, int skippedCount, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(filter);

        IQueryable<Match> pageMatches = SelectFinishedMatches(filter)
            .OrderByDescending(match => match.EndedAt)
            .ThenByDescending(match => match.MatchId)
            .Skip(skippedCount)
            .Take(pageSize);
        List<Match> loadedMatches = [.. pageMatches];
        IEnumerable<int> pageMatchIds = loadedMatches
            .Select(match => match.MatchId);
        List<int> loadedMatchIds = [.. pageMatchIds];
        List<ParticipantWithAccount> participants = ListParticipants(loadedMatchIds);
        IEnumerable<PlayedMatch> playedMatches = loadedMatches
            .Select(match => ToPlayedMatch(match, participants, filter.AccountId));
        return [.. playedMatches];
    }

    private static PlayedMatch ToPlayedMatch(
        Match match,
        IReadOnlyList<ParticipantWithAccount> participants,
        int accountId)
    {
        IEnumerable<ParticipantWithAccount> matchParticipants = participants
            .Where(participant => participant.Participation.MatchId == match.MatchId)
            .OrderBy(participant => participant.Participation.TurnOrder);
        List<ParticipantWithAccount> loadedParticipants = [.. matchParticipants];
        ParticipantWithAccount ownParticipant = loadedParticipants.First(
            participant => participant.Participation.AccountId == accountId);
        IEnumerable<PlayerIdentity> rivals = loadedParticipants
            .Where(participant => participant.Participation.AccountId != accountId)
            .Select(participant => PlayerIdentity.FromAccount(participant.Account));
        return new PlayedMatch(match, ownParticipant.Participation, [.. rivals]);
    }

    private static MatchEndReason? ToStoredEndReason(MatchEndReason endReason)
    {
        return endReason;
    }

    private IQueryable<Match> SelectFinishedMatches(PlayedMatchFilter filter)
    {
        int accountId = filter.AccountId;
        IQueryable<int> playedMatchIds = _context.Participations
            .Where(participation => participation.AccountId == accountId)
            .Where(participation => participation.Result != null)
            .Select(participation => participation.MatchId);
        IQueryable<Match> finishedMatches = _context.Matches
            .AsNoTracking()
            .Where(match => match.Status == MatchStatus.Finished)
            .Where(match => playedMatchIds.Contains(match.MatchId));
        IReadOnlyCollection<byte> gameModeIds = filter.GameModeIds;
        if (gameModeIds.Count > NoFilterValues)
        {
            finishedMatches = finishedMatches.Where(match => gameModeIds.Contains(match.GameModeId));
        }

        if (filter.EndReasons.Count > NoFilterValues)
        {
            IEnumerable<MatchEndReason?> chosenEndReasons = filter.EndReasons
                .Select(ToStoredEndReason);
            List<MatchEndReason?> storedEndReasons = [.. chosenEndReasons];
            finishedMatches = finishedMatches.Where(match => storedEndReasons.Contains(match.EndReason));
        }

        return finishedMatches;
    }

    private List<ParticipantWithAccount> ListParticipants(IReadOnlyCollection<int> matchIds)
    {
        IQueryable<ParticipantWithAccount> participants = _context.Participations
            .AsNoTracking()
            .Where(participation => matchIds.Contains(participation.MatchId))
            .Join(
                _context.Accounts.AsNoTracking(),
                participation => participation.AccountId,
                account => account.AccountId,
                (participation, account) => new ParticipantWithAccount(participation, account));
        return [.. participants];
    }

    private sealed record ParticipantWithAccount
    {
        public ParticipantWithAccount(Participation participation, Account account)
        {
            ArgumentNullException.ThrowIfNull(participation);
            ArgumentNullException.ThrowIfNull(account);

            Participation = participation;
            Account = account;
        }

        public Participation Participation { get; }

        public Account Account { get; }
    }
}
