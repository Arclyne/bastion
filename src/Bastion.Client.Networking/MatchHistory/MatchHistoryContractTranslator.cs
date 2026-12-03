using System;
using System.Collections.Generic;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Ranking;
using Bastion.Contracts.MatchHistory;
using Bastion.Contracts.Matches;

namespace Bastion.Client.Networking.MatchHistory;

public static class MatchHistoryContractTranslator
{
    private const string MissingEntriesMessage = "The match history reply carries no entries.";
    private const string MissingEntryMessage = "The match history reply carries a null entry.";
    private const MatchHistoryModeFilter NoModeFilter = (MatchHistoryModeFilter)(-1);
    private const MatchHistoryEndFilter NoEndFilter = (MatchHistoryEndFilter)(-1);
    private const MatchHistoryRejection NoRejection = (MatchHistoryRejection)(-1);

    private static readonly IReadOnlyDictionary<HistoryModeFilter, MatchHistoryModeFilter> _modeFiltersByChoice =
        new Dictionary<HistoryModeFilter, MatchHistoryModeFilter>
        {
            [HistoryModeFilter.Any] = MatchHistoryModeFilter.Any,
            [HistoryModeFilter.Classic] = MatchHistoryModeFilter.Classic,
            [HistoryModeFilter.FourPlayers] = MatchHistoryModeFilter.FourPlayers,
            [HistoryModeFilter.Quick] = MatchHistoryModeFilter.Quick,
        };

    private static readonly IReadOnlyDictionary<HistoryEndFilter, MatchHistoryEndFilter> _endFiltersByChoice =
        new Dictionary<HistoryEndFilter, MatchHistoryEndFilter>
        {
            [HistoryEndFilter.Any] = MatchHistoryEndFilter.Any,
            [HistoryEndFilter.Goal] = MatchHistoryEndFilter.Goal,
            [HistoryEndFilter.Timeout] = MatchHistoryEndFilter.Timeout,
            [HistoryEndFilter.Draw] = MatchHistoryEndFilter.Draw,
            [HistoryEndFilter.Abandonment] = MatchHistoryEndFilter.Abandonment,
        };

    private static readonly IReadOnlyDictionary<MatchHistoryRejectionReason, MatchHistoryRejection>
        _rejectionsByReason = new Dictionary<MatchHistoryRejectionReason, MatchHistoryRejection>
        {
            [MatchHistoryRejectionReason.InvalidSelection] = MatchHistoryRejection.InvalidSelection,
            [MatchHistoryRejectionReason.GuestAccount] = MatchHistoryRejection.GuestAccount,
        };

    public static MatchHistorySelection ToMatchHistorySelection(MatchHistoryQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        MatchHistoryModeFilter modeFilter = _modeFiltersByChoice.GetValueOrDefault(query.GameMode, NoModeFilter);
        MatchHistoryEndFilter endFilter = _endFiltersByChoice.GetValueOrDefault(query.EndReason, NoEndFilter);
        if (modeFilter == NoModeFilter || endFilter == NoEndFilter)
        {
            throw new ArgumentOutOfRangeException(nameof(query), query, "Unsupported match history filter.");
        }

        return new MatchHistorySelection
        {
            GameMode = modeFilter,
            EndReason = endFilter,
            PageIndex = query.PageIndex,
        };
    }

    public static HistoryPage ToHistoryPage(MatchHistoryPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        MatchHistoryEntry[]? entries = page.Entries;
        if (entries is null)
        {
            throw new ServerErrorException(MissingEntriesMessage);
        }

        HistoryMatch[] matches = Array.ConvertAll(entries, ToHistoryMatch);
        return new HistoryPage(matches, page.PageIndex, page.PageCount);
    }

    public static MatchHistoryRejection ToRejection(MatchHistoryRejectionReason reason)
    {
        MatchHistoryRejection rejection = _rejectionsByReason.GetValueOrDefault(reason, NoRejection);
        if (rejection == NoRejection)
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported match history rejection.");
        }

        return rejection;
    }

    private static HistoryMatch ToHistoryMatch(MatchHistoryEntry? entry)
    {
        if (entry is null)
        {
            throw new ServerErrorException(MissingEntryMessage);
        }

        MatchHistoryRival[] rivalEntries = entry.Rivals ?? Array.Empty<MatchHistoryRival>();
        PlayerTag[] rivals = Array.ConvertAll(rivalEntries, ToRival);
        var gameMode = LeaderboardContractTranslator.ToRankingGameMode(entry.GameMode);
        var lineup = new HistoryLineup(gameMode, entry.IsRanked, rivals);
        HistoryResult result = ToHistoryResult(entry.Result);
        var endReason = MatchContractTranslator.ToEndedMatchReason(entry.EndReason);
        var outcome = new HistoryOutcome(result, endReason, entry.EloChange);
        var period = new MatchPeriod(entry.StartedAt, entry.EndedAt);
        return new HistoryMatch(lineup, outcome, period);
    }

    private static PlayerTag ToRival(MatchHistoryRival rival)
    {
        return FriendContractTranslator.ToPlayerTag(rival.Nickname, rival.FriendCode);
    }

    private static HistoryResult ToHistoryResult(ParticipationResult result)
    {
        switch (result)
        {
            case ParticipationResult.Won:
                return HistoryResult.Won;
            case ParticipationResult.Lost:
                return HistoryResult.Lost;
            case ParticipationResult.Draw:
                return HistoryResult.Draw;
            default:
                throw new ArgumentOutOfRangeException(nameof(result), result, "Unsupported participation result.");
        }
    }
}
