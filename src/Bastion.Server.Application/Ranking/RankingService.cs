using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Ranking;

/// <inheritdoc/>
public sealed class RankingService : IRankingService
{
    public const int PageSize = 10;

    private const int FirstPosition = 1;

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IMatchRepository _matchRepository;

    public RankingService(IUnitOfWork unitOfWork, ISessionVerifier sessionVerifier, IMatchRepository matchRepository)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(matchRepository);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
        _matchRepository = matchRepository;
    }

    /// <inheritdoc/>
    public RankingPage ListRankingPage(string sessionToken, RankingSelection selection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(selection);

        PlayerIdentity player = _sessionVerifier.VerifyRegisteredIdentity(sessionToken, now);
        GameMode gameMode = FindActiveGameMode(selection.GameModeCode);
        RankingFilter filter = CreateFilter(player.AccountId, selection.Scope, gameMode.GameModeId);
        int qualifiedPlayerCount = _unitOfWork.ModeStatistics.CountQualified(filter);
        var paging = RankingPaging.Create(qualifiedPlayerCount, selection.PageIndex, PageSize);
        List<RankingEntry> entries = ListPageEntries(filter, paging.PageIndex);
        RankingEntry ownEntry = FindOwnEntry(player, filter);
        return new RankingPage(entries, paging, ownEntry);
    }

    /// <inheritdoc/>
    public IReadOnlyList<RankingEntry> SearchRanking(string sessionToken, RankingSearchTerm searchTerm, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(searchTerm);

        _sessionVerifier.VerifyRegisteredIdentity(sessionToken, now);
        GameMode gameMode = FindActiveGameMode(searchTerm.GameModeCode);
        IReadOnlyList<PlayerIdentity> foundPlayers = PlayerSearch.FindByCodeOrNickname(
            _unitOfWork.Accounts,
            searchTerm.Text);
        if (foundPlayers.Count == 0)
        {
            return [];
        }

        return PositionPlayers(foundPlayers, gameMode.GameModeId);
    }

    private GameMode FindActiveGameMode(GameModeCode code)
    {
        Lookup<GameMode> foundGameMode = _matchRepository.FindActiveGameMode(code);
        if (!foundGameMode.IsFound)
        {
            throw new RankingRejectedException(RankingRejection.GameModeUnavailable);
        }

        return foundGameMode.GetValue();
    }

    private RankingFilter CreateFilter(int accountId, RankingScope scope, byte gameModeId)
    {
        RankingFilter filter;
        switch (scope)
        {
            case RankingScope.Global:
                filter = RankingFilter.CreateGlobal(gameModeId);
                break;
            case RankingScope.Friends:
                filter = CreateFriendsFilter(accountId, gameModeId);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(scope), scope, "Unsupported ranking scope.");
        }

        return filter;
    }

    private RankingFilter CreateFriendsFilter(int accountId, byte gameModeId)
    {
        IReadOnlyList<int> friendAccountIds = _unitOfWork.Friendships.ListFriendAccountIds(accountId);
        List<int> friendAndOwnAccountIds = [.. friendAccountIds, accountId];
        return RankingFilter.CreateForFriends(gameModeId, friendAndOwnAccountIds);
    }

    private List<RankingEntry> ListPageEntries(RankingFilter filter, int pageIndex)
    {
        int skippedCount = pageIndex * PageSize;
        IReadOnlyList<ModeStatistic> pageStatistics = _unitOfWork.ModeStatistics.ListQualifiedPage(
            filter,
            skippedCount,
            PageSize);
        Dictionary<int, PlayerIdentity> playersByAccountId = MapPlayersByAccountId(pageStatistics);
        var entries = new List<RankingEntry>(pageStatistics.Count);
        int position = skippedCount + FirstPosition;
        foreach (ModeStatistic statistic in pageStatistics)
        {
            PlayerIdentity player = playersByAccountId[statistic.AccountId];
            RankingEntry entry = CreateEntry(player, position, statistic);
            entries.Add(entry);
            position++;
        }

        return entries;
    }

    private Dictionary<int, PlayerIdentity> MapPlayersByAccountId(IReadOnlyList<ModeStatistic> statistics)
    {
        IEnumerable<int> statisticAccountIds = statistics.Select(statistic => statistic.AccountId);
        List<int> accountIds = [.. statisticAccountIds];
        IReadOnlyList<PlayerIdentity> players = _unitOfWork.Accounts.ListPlayerIdentities(accountIds);
        var playersByAccountId = new Dictionary<int, PlayerIdentity>(players.Count);
        foreach (PlayerIdentity player in players)
        {
            playersByAccountId[player.AccountId] = player;
        }

        return playersByAccountId;
    }

    private static RankingEntry CreateEntry(PlayerIdentity player, int position, ModeStatistic statistic)
    {
        var eloSummary = new EloSummary(statistic.EloRating, statistic.MatchesPlayed);
        return new RankingEntry(player, position, eloSummary);
    }

    private RankingEntry FindOwnEntry(PlayerIdentity player, RankingFilter filter)
    {
        int[] ownAccountIds = [player.AccountId];
        IReadOnlyList<ModeStatistic> ownStatistics = _matchRepository.FindModeStatistics(
            filter.GameModeId,
            ownAccountIds);
        ModeStatistic ownStatistic = FindOrStartStatistic(ownStatistics, player.AccountId, filter.GameModeId);
        return PositionEntry(player, ownStatistic, filter);
    }

    private static ModeStatistic FindOrStartStatistic(
        IReadOnlyList<ModeStatistic> statistics,
        int accountId,
        byte gameModeId)
    {
        ModeStatistic? storedStatistic = statistics.FirstOrDefault(statistic => statistic.AccountId == accountId);
        ModeStatistic modeStatistic = storedStatistic ?? ModeStatistic.StartFor(accountId, gameModeId);
        return modeStatistic;
    }

    private RankingEntry PositionEntry(PlayerIdentity player, ModeStatistic statistic, RankingFilter filter)
    {
        int position = FindPosition(statistic, filter);
        return CreateEntry(player, position, statistic);
    }

    private int FindPosition(ModeStatistic statistic, RankingFilter filter)
    {
        if (!RankingPolicy.IsQualified(statistic.MatchesPlayed))
        {
            return RankingEntry.NoPosition;
        }

        int aheadCount = _unitOfWork.ModeStatistics.CountQualifiedAhead(filter, statistic);
        int position = aheadCount + FirstPosition;
        return position;
    }

    private List<RankingEntry> PositionPlayers(IReadOnlyList<PlayerIdentity> players, byte gameModeId)
    {
        IEnumerable<int> foundAccountIds = players.Select(player => player.AccountId);
        List<int> accountIds = [.. foundAccountIds];
        IReadOnlyList<ModeStatistic> statistics = _matchRepository.FindModeStatistics(gameModeId, accountIds);
        var globalFilter = RankingFilter.CreateGlobal(gameModeId);
        var entries = new List<RankingEntry>(players.Count);
        foreach (PlayerIdentity player in players)
        {
            ModeStatistic statistic = FindOrStartStatistic(statistics, player.AccountId, gameModeId);
            RankingEntry entry = PositionEntry(player, statistic, globalFilter);
            entries.Add(entry);
        }

        return entries;
    }
}
