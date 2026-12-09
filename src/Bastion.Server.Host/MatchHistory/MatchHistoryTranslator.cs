using System;
using System.Collections.Generic;
using Bastion.Contracts.MatchHistory;
using Bastion.Domain.GameModes;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Leaderboards;
using Bastion.Server.Host.Matches;
using CoreWCF;
using DomainMatchEndReason = Bastion.Domain.Matches.MatchEndReason;
using DomainMatchType = Bastion.Domain.Matches.MatchType;
using DomainParticipation = Bastion.Domain.Matches.Participation;

namespace Bastion.Server.Host.MatchHistory;

public static class MatchHistoryTranslator
{
    private const string InvalidSelectionReason = "The match history selection is missing or invalid.";
    private const short NoEloChange = 0;
    private const int FirstPageIndex = 0;

    private static readonly IReadOnlyDictionary<MatchHistoryModeFilter, GameModeCode[]> _gameModesByFilter =
        new Dictionary<MatchHistoryModeFilter, GameModeCode[]>
        {
            [MatchHistoryModeFilter.Any] = [],
            [MatchHistoryModeFilter.Classic] = [GameModeCode.Classic],
            [MatchHistoryModeFilter.FourPlayers] = [GameModeCode.FourPlayers],
            [MatchHistoryModeFilter.Quick] = [GameModeCode.Quick],
        };

    private static readonly IReadOnlyDictionary<MatchHistoryEndFilter, DomainMatchEndReason[]> _endReasonsByFilter =
        new Dictionary<MatchHistoryEndFilter, DomainMatchEndReason[]>
        {
            [MatchHistoryEndFilter.Any] = [],
            [MatchHistoryEndFilter.Goal] = [DomainMatchEndReason.Goal],
            [MatchHistoryEndFilter.Timeout] = [DomainMatchEndReason.Timeout],
            [MatchHistoryEndFilter.Draw] = [DomainMatchEndReason.Draw],
            [MatchHistoryEndFilter.Abandonment] = [DomainMatchEndReason.Abandonment, DomainMatchEndReason.Resignation],
        };

    public static PlayedMatchSelection RequireSelection(MatchHistorySelection? selection)
    {
        if (selection is null || selection.PageIndex < FirstPageIndex)
        {
            throw CreateInvalidSelectionFault();
        }

        GameModeCode[]? gameModes = _gameModesByFilter.GetValueOrDefault(selection.GameMode);
        DomainMatchEndReason[]? endReasons = _endReasonsByFilter.GetValueOrDefault(selection.EndReason);
        if (gameModes is null || endReasons is null)
        {
            throw CreateInvalidSelectionFault();
        }

        return new PlayedMatchSelection(gameModes, endReasons, selection.PageIndex);
    }

    public static MatchHistoryPage ToMatchHistoryPage(PlayedMatchPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        MatchHistoryEntry[] entries = ContractArray.ConvertAll(page.Entries, ToMatchHistoryEntry);
        return new MatchHistoryPage
        {
            Entries = entries,
            PageIndex = page.PageIndex,
            PageCount = page.PageCount,
        };
    }

    public static FaultException<MatchHistoryRejectedFault> ToFault(GuestAccountException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new MatchHistoryRejectedFault
        {
            Reason = MatchHistoryRejectionReason.GuestAccount,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    private static FaultException<MatchHistoryRejectedFault> CreateInvalidSelectionFault()
    {
        var fault = new MatchHistoryRejectedFault
        {
            Reason = MatchHistoryRejectionReason.InvalidSelection,
        };
        var reason = new FaultReason(InvalidSelectionReason);
        return new FaultException<MatchHistoryRejectedFault>(fault, reason);
    }

    private static MatchHistoryEntry ToMatchHistoryEntry(PlayedMatchEntry entry)
    {
        PlayedMatch playedMatch = entry.PlayedMatch;
        if (playedMatch.OwnParticipation.Result is null
            || playedMatch.Match.EndReason is null
            || playedMatch.Match.EndedAt is null)
        {
            throw new InvalidOperationException("A finished match has no result, end reason or end time.");
        }

        MatchHistoryRival[] rivals = ContractArray.ConvertAll(playedMatch.Rivals, ToMatchHistoryRival);
        DomainParticipation ownParticipation = playedMatch.OwnParticipation;
        DomainMatchEndReason ownEndReason = playedMatch.FindOwnEndReason();
        return new MatchHistoryEntry
        {
            GameMode = LeaderboardTranslator.ToLeaderboardGameMode(entry.GameModeCode),
            IsRanked = playedMatch.Match.MatchType == DomainMatchType.Ranked,
            Result = MatchTranslator.ToContractResult(ownParticipation.Result.Value),
            Placement = ownParticipation.Placement ?? MatchHistoryEntry.NoPlacement,
            EndReason = MatchTranslator.ToContractEndReason(ownEndReason),
            EloChange = CalculateEloChange(ownParticipation),
            HasEloChange = ownParticipation.HasEloChange(),
            StartedAt = playedMatch.Match.StartedAt,
            EndedAt = playedMatch.Match.EndedAt.Value,
            Rivals = rivals,
        };
    }

    private static short CalculateEloChange(DomainParticipation ownParticipation)
    {
        if (!ownParticipation.HasEloChange())
        {
            return NoEloChange;
        }

        short initialElo = ownParticipation.InitialElo.GetValueOrDefault();
        short finalElo = ownParticipation.FinalElo.GetValueOrDefault();
        int ratingDifference = finalElo - initialElo;
        short eloChange = (short)ratingDifference;
        return eloChange;
    }

    private static MatchHistoryRival ToMatchHistoryRival(PlayerIdentity rival)
    {
        return new MatchHistoryRival
        {
            Nickname = rival.Nickname,
            FriendCode = rival.FriendCode,
        };
    }
}
