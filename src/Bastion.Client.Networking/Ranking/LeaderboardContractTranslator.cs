using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Profiles;
using Bastion.Contracts.Leaderboards;

namespace Bastion.Client.Networking.Ranking;

public static class LeaderboardContractTranslator
{
    private const string MissingEntriesMessage = "The leaderboard reply carries no entries.";
    private const string MissingEntryMessage = "The leaderboard reply carries a null entry.";
    private const string MissingOwnEntryMessage = "The leaderboard reply carries no entry for the player.";
    private const string InconsistentPagingMessage = "The leaderboard reply carries impossible paging values.";
    private const int FirstPageIndex = 0;
    private const LeaderboardGameMode NoLeaderboardGameMode = (LeaderboardGameMode)(-1);
    private const LeaderboardScope NoLeaderboardScope = (LeaderboardScope)(-1);
    private const RankingRejection NoRankingRejection = (RankingRejection)(-1);
    private const RankingGameMode NoRankingGameMode = (RankingGameMode)(-1);

    private static readonly IReadOnlyDictionary<RankingGameMode, LeaderboardGameMode>
        _leaderboardGameModesByRankingGameMode = new Dictionary<RankingGameMode, LeaderboardGameMode>
        {
            [RankingGameMode.Classic] = LeaderboardGameMode.Classic,
            [RankingGameMode.FourPlayers] = LeaderboardGameMode.FourPlayers,
            [RankingGameMode.Quick] = LeaderboardGameMode.Quick,
        };

    private static readonly IReadOnlyDictionary<LeaderboardGameMode, RankingGameMode>
        _rankingGameModesByLeaderboardGameMode = new Dictionary<LeaderboardGameMode, RankingGameMode>
        {
            [LeaderboardGameMode.Classic] = RankingGameMode.Classic,
            [LeaderboardGameMode.FourPlayers] = RankingGameMode.FourPlayers,
            [LeaderboardGameMode.Quick] = RankingGameMode.Quick,
        };

    private static readonly IReadOnlyDictionary<RankingScope, LeaderboardScope> _leaderboardScopesByRankingScope =
        new Dictionary<RankingScope, LeaderboardScope>
        {
            [RankingScope.Global] = LeaderboardScope.Global,
            [RankingScope.Friends] = LeaderboardScope.Friends,
        };

    private static readonly IReadOnlyDictionary<LeaderboardRejectionReason, RankingRejection> _rejectionsByReason =
        new Dictionary<LeaderboardRejectionReason, RankingRejection>
        {
            [LeaderboardRejectionReason.GuestAccount] = RankingRejection.GuestAccount,
            [LeaderboardRejectionReason.MissingQuery] = RankingRejection.MissingQuery,
            [LeaderboardRejectionReason.GameModeUnavailable] = RankingRejection.GameModeUnavailable,
        };

    public static LeaderboardSelection ToLeaderboardSelection(RankingSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);

        LeaderboardGameMode gameMode = Translate(
            _leaderboardGameModesByRankingGameMode,
            selection.GameMode,
            NoLeaderboardGameMode);
        LeaderboardScope scope = Translate(_leaderboardScopesByRankingScope, selection.Scope, NoLeaderboardScope);
        return new LeaderboardSelection
        {
            GameMode = gameMode,
            Scope = scope,
            PageIndex = selection.PageIndex,
        };
    }

    public static LeaderboardSearchTerm ToLeaderboardSearchTerm(RankingSearchTerm searchTerm)
    {
        ArgumentNullException.ThrowIfNull(searchTerm);

        LeaderboardGameMode gameMode = Translate(
            _leaderboardGameModesByRankingGameMode,
            searchTerm.GameMode,
            NoLeaderboardGameMode);
        return new LeaderboardSearchTerm
        {
            GameMode = gameMode,
            Text = searchTerm.Text,
        };
    }

    public static RankingPage ToRankingPage(LeaderboardPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        LeaderboardEntry leaderboardOwnEntry = page.OwnEntry ?? throw new ServerErrorException(MissingOwnEntryMessage);
        if (!IsPagingConsistent(page))
        {
            throw new ServerErrorException(InconsistentPagingMessage);
        }

        IReadOnlyList<RankingEntry> entries = ToRankingEntries(page.Entries);
        RankingEntry ownEntry = ToRankingEntry(leaderboardOwnEntry);
        var paging = new RankingPaging(page.PageIndex, page.PageCount);
        return new RankingPage(entries, paging, ownEntry);
    }

    public static IReadOnlyList<RankingEntry> ToRankingEntries(LeaderboardEntry[]? entries)
    {
        LeaderboardEntry[] leaderboardEntries = entries ?? throw new ServerErrorException(MissingEntriesMessage);
        IEnumerable<RankingEntry> rankingEntries = leaderboardEntries.Select(ToRankingEntry);
        return [.. rankingEntries];
    }

    public static RankingRejection ToRejection(LeaderboardRejectionReason reason)
    {
        return Translate(_rejectionsByReason, reason, NoRankingRejection);
    }

    public static RankingGameMode ToRankingGameMode(LeaderboardGameMode gameMode)
    {
        return Translate(_rankingGameModesByLeaderboardGameMode, gameMode, NoRankingGameMode);
    }

    private static TValue Translate<TKey, TValue>(
        IReadOnlyDictionary<TKey, TValue> translationsByKey,
        TKey key,
        TValue noTranslation)
        where TKey : struct, Enum
        where TValue : struct, Enum
    {
        TValue translation = translationsByKey.GetValueOrDefault(key, noTranslation);
        if (translation.Equals(noTranslation))
        {
            string message = $"The value has no translation. Type={typeof(TKey).Name}";
            throw new ArgumentOutOfRangeException(nameof(key), key, message);
        }

        return translation;
    }

    private static bool IsPagingConsistent(LeaderboardPage page)
    {
        bool isPageInRange = page.PageIndex >= FirstPageIndex && page.PageIndex < page.PageCount;
        bool isQualifiedPlayerCountValid = page.QualifiedPlayerCount >= 0;
        return isPageInRange && isQualifiedPlayerCountValid;
    }

    private static RankingEntry ToRankingEntry(LeaderboardEntry? entry)
    {
        LeaderboardEntry leaderboardEntry = entry ?? throw new ServerErrorException(MissingEntryMessage);
        var player = FriendContractTranslator.ToPlayerTag(leaderboardEntry.Nickname, leaderboardEntry.FriendCode);
        string photoId = leaderboardEntry.PhotoId ?? string.Empty;
        var avatar = new PlayerAvatar(leaderboardEntry.IconId, photoId);
        var eloSummary = new EloSummary(leaderboardEntry.EloRating, leaderboardEntry.MatchesPlayed);
        return new RankingEntry(player, avatar, leaderboardEntry.Position, eloSummary);
    }
}
