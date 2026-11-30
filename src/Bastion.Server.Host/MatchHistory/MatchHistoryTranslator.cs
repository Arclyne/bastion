using System;
using System.Collections.Generic;
using Bastion.Contracts.MatchHistory;
using Bastion.Domain.GameModes;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Matches;
using CoreWCF;
using DomainMatchEndReason = Bastion.Domain.Matches.MatchEndReason;
using DomainMatchType = Bastion.Domain.Matches.MatchType;
using DomainParticipationResult = Bastion.Domain.Matches.ParticipationResult;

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
        if (playedMatch.OwnParticipation.Result is not DomainParticipationResult result
            || playedMatch.Match.EndReason is not DomainMatchEndReason endReason
            || playedMatch.Match.EndedAt is not DateTime endedAt)
        {
            throw new InvalidOperationException("A finished match has no result, end reason or end time.");
        }

        MatchHistoryRival[] rivals = ContractArray.ConvertAll(playedMatch.Rivals, ToMatchHistoryRival);
        return new MatchHistoryEntry
        {
            GameMode = GameModeTranslator.ToLeaderboardGameMode(entry.GameModeCode),
            IsRanked = playedMatch.Match.MatchType == DomainMatchType.Ranked,
            Result = MatchTranslator.ToContractResult(result),
            Placement = playedMatch.OwnParticipation.Placement ?? MatchHistoryEntry.NoPlacement,
            EndReason = MatchTranslator.ToContractEndReason(endReason),
            EloChange = CalculateEloChange(playedMatch),
            StartedAt = playedMatch.Match.StartedAt,
            EndedAt = endedAt,
            Rivals = rivals,
        };
    }

    private static short CalculateEloChange(PlayedMatch playedMatch)
    {
        short? initialElo = playedMatch.OwnParticipation.InitialElo;
        short? finalElo = playedMatch.OwnParticipation.FinalElo;
        if (initialElo is not short initialRating || finalElo is not short finalRating)
        {
            return NoEloChange;
        }

        int ratingDifference = finalRating - initialRating;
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
