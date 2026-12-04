using System;
using System.Collections.Generic;
using Bastion.Contracts.Leaderboards;
using Bastion.Domain.GameModes;
using Bastion.Server.Application.Ranking;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using CoreWCF;

namespace Bastion.Server.Host.Leaderboards;

public static class LeaderboardTranslator
{
    private const GameModeCode NoGameModeCode = (GameModeCode)(-1);
    private const RankingScope NoRankingScope = (RankingScope)(-1);
    private const LeaderboardRejectionReason NoRejectionReason = (LeaderboardRejectionReason)(-1);
    private const LeaderboardGameMode NoLeaderboardGameMode = (LeaderboardGameMode)(-1);

    private static readonly IReadOnlyDictionary<LeaderboardGameMode, GameModeCode> _gameModeCodesByLeaderboardMode =
        new Dictionary<LeaderboardGameMode, GameModeCode>
        {
            [LeaderboardGameMode.Classic] = GameModeCode.Classic,
            [LeaderboardGameMode.FourPlayers] = GameModeCode.FourPlayers,
            [LeaderboardGameMode.Quick] = GameModeCode.Quick,
        };

    private static readonly IReadOnlyDictionary<GameModeCode, LeaderboardGameMode> _leaderboardModesByCode =
        new Dictionary<GameModeCode, LeaderboardGameMode>
        {
            [GameModeCode.Classic] = LeaderboardGameMode.Classic,
            [GameModeCode.FourPlayers] = LeaderboardGameMode.FourPlayers,
            [GameModeCode.Quick] = LeaderboardGameMode.Quick,
        };

    private static readonly IReadOnlyDictionary<LeaderboardScope, RankingScope> _rankingScopesByLeaderboardScope =
        new Dictionary<LeaderboardScope, RankingScope>
        {
            [LeaderboardScope.Global] = RankingScope.Global,
            [LeaderboardScope.Friends] = RankingScope.Friends,
        };

    private static readonly IReadOnlyDictionary<RankingRejection, LeaderboardRejectionReason> _reasonsByRejection =
        new Dictionary<RankingRejection, LeaderboardRejectionReason>
        {
            [RankingRejection.MissingQuery] = LeaderboardRejectionReason.MissingQuery,
            [RankingRejection.GameModeUnavailable] = LeaderboardRejectionReason.GameModeUnavailable,
        };

    public static RankingSelection ToRankingSelection(LeaderboardSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);

        GameModeCode gameModeCode = Translate(_gameModeCodesByLeaderboardMode, selection.GameMode, NoGameModeCode);
        RankingScope scope = Translate(_rankingScopesByLeaderboardScope, selection.Scope, NoRankingScope);
        return new RankingSelection(gameModeCode, scope, selection.PageIndex);
    }

    public static RankingSearchTerm ToRankingSearchTerm(LeaderboardSearchTerm searchTerm)
    {
        ArgumentNullException.ThrowIfNull(searchTerm);

        GameModeCode gameModeCode = Translate(_gameModeCodesByLeaderboardMode, searchTerm.GameMode, NoGameModeCode);
        string text = searchTerm.Text ?? string.Empty;
        return new RankingSearchTerm(gameModeCode, text);
    }

    public static LeaderboardGameMode ToLeaderboardGameMode(GameModeCode code)
    {
        return Translate(_leaderboardModesByCode, code, NoLeaderboardGameMode);
    }

    public static LeaderboardPage ToLeaderboardPage(RankingPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        LeaderboardEntry[] entries = ContractArray.ConvertAll(page.Entries, ToLeaderboardEntry);
        LeaderboardEntry ownEntry = ToLeaderboardEntry(page.OwnEntry);
        return new LeaderboardPage
        {
            Entries = entries,
            PageIndex = page.Paging.PageIndex,
            PageCount = page.Paging.PageCount,
            QualifiedPlayerCount = page.Paging.QualifiedPlayerCount,
            OwnEntry = ownEntry,
        };
    }

    public static LeaderboardEntry[] ToLeaderboardEntries(IReadOnlyList<RankingEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        LeaderboardEntry[] leaderboardEntries = ContractArray.ConvertAll(entries, ToLeaderboardEntry);
        return leaderboardEntries;
    }

    public static FaultException<LeaderboardRejectedFault> ToFault(RankingRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new LeaderboardRejectedFault
        {
            Reason = Translate(_reasonsByRejection, rejection.Rejection, NoRejectionReason),
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<LeaderboardRejectedFault> ToFault(GuestAccountException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new LeaderboardRejectedFault
        {
            Reason = LeaderboardRejectionReason.GuestAccount,
        };
        return FaultExceptionFactory.Create(fault, rejection);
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

    private static LeaderboardEntry ToLeaderboardEntry(RankingEntry entry)
    {
        int position = TranslatePosition(entry.Position);
        return new LeaderboardEntry
        {
            Nickname = entry.Player.Nickname,
            FriendCode = entry.Player.FriendCode,
            IconId = entry.Player.IconId,
            PhotoId = entry.Player.PhotoId,
            Position = position,
            EloRating = entry.EloSummary.EloRating,
            MatchesPlayed = entry.EloSummary.MatchesPlayed,
        };
    }

    private static int TranslatePosition(int position)
    {
        if (position == RankingEntry.NoPosition)
        {
            return LeaderboardEntry.NoPosition;
        }

        return position;
    }
}
