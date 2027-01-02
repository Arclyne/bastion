using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Chat;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Moves;
using Bastion.Domain.Rooms;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Closure;
using Microsoft.EntityFrameworkCore;

namespace Bastion.Server.Adapters.Persistence.Repositories;

public sealed class MatchRepository : IMatchRepository
{
    private readonly NewContextRunner<MatchRepositoryException> _newContextRunner;

    public MatchRepository(IDbContextFactory<BastionDbContext> contextFactory)
    {
        ArgumentNullException.ThrowIfNull(contextFactory);

        _newContextRunner = new NewContextRunner<MatchRepositoryException>(
            contextFactory,
            innerException => new MatchRepositoryException(innerException));
    }

    public bool HasUnfinishedParticipation(int accountId)
    {
        Func<BastionDbContext, bool> hasUnfinishedParticipation = context => HasUnfinishedParticipationInContext(
            context,
            accountId);
        return _newContextRunner.Run(hasUnfinishedParticipation);
    }

    public Lookup<GameMode> FindActiveGameMode(GameModeCode code)
    {
        Func<BastionDbContext, Lookup<GameMode>> findActiveGameMode = context => LoadActiveGameMode(context, code);
        return _newContextRunner.Run(findActiveGameMode);
    }

    public IReadOnlyDictionary<int, short> FindEloRatingsByAccountId(
        byte gameModeId,
        IReadOnlyCollection<int> accountIds)
    {
        ArgumentNullException.ThrowIfNull(accountIds);

        Func<BastionDbContext, Dictionary<int, short>> findEloRatings = context => LoadEloRatingsByAccountId(
            context,
            gameModeId,
            accountIds);
        return _newContextRunner.Run(findEloRatings);
    }

    public Lookup<short> FindEloRating(int accountId, GameModeCode code)
    {
        Func<BastionDbContext, Lookup<short>> findEloRating = context => LoadEloRating(context, accountId, code);
        return _newContextRunner.Run(findEloRating);
    }

    public int SaveMatch(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);

        Func<BastionDbContext, int> saveMatch = context => AddMatch(context, match);
        return _newContextRunner.Run(saveMatch);
    }

    public IReadOnlyList<int> FindAccountIdsWithUnfinishedParticipation(int matchId)
    {
        Func<BastionDbContext, List<int>> findAccountIds = context => LoadAccountIdsWithUnfinishedParticipation(
            context,
            matchId);
        return _newContextRunner.Run(findAccountIds);
    }

    public long SaveMatchChatMessage(Message message)
    {
        ArgumentNullException.ThrowIfNull(message);

        Func<BastionDbContext, long> saveMatchChatMessage = context => AddMatchChatMessage(context, message);
        return _newContextRunner.Run(saveMatchChatMessage);
    }

    public Lookup<Match> FindMatch(int matchId)
    {
        Func<BastionDbContext, Lookup<Match>> findMatch = context => LoadMatch(context, matchId);
        return _newContextRunner.Run(findMatch);
    }

    public void SaveDeparture(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);

        Func<BastionDbContext, int> saveDeparture = context => UpdateMatchAndRoom(context, match);
        _newContextRunner.Run(saveDeparture);
    }

    public Lookup<GameMode> FindGameMode(byte gameModeId)
    {
        Func<BastionDbContext, Lookup<GameMode>> findGameMode = context => LoadGameMode(context, gameModeId);
        return _newContextRunner.Run(findGameMode);
    }

    public void SaveMove(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);

        Func<BastionDbContext, int> saveMove = context => UpdateMatchWithNewestMove(context, match);
        _newContextRunner.Run(saveMove);
    }

    public IReadOnlyList<ModeStatistic> FindModeStatistics(byte gameModeId, IReadOnlyCollection<int> accountIds)
    {
        ArgumentNullException.ThrowIfNull(accountIds);

        Func<BastionDbContext, List<ModeStatistic>> findModeStatistics = context => LoadModeStatistics(
            context,
            gameModeId,
            accountIds);
        return _newContextRunner.Run(findModeStatistics);
    }

    public void SaveFinalMove(MatchClosure closure)
    {
        ArgumentNullException.ThrowIfNull(closure);

        Func<BastionDbContext, int> saveFinalMove = context => UpdateClosureWithNewestMove(context, closure);
        _newContextRunner.Run(saveFinalMove);
    }

    public void SaveClosureWithoutMove(MatchClosure closure)
    {
        ArgumentNullException.ThrowIfNull(closure);

        Func<BastionDbContext, int> saveClosureWithoutMove = context => UpdateClosure(context, closure);
        _newContextRunner.Run(saveClosureWithoutMove);
    }

    public IReadOnlyList<int> FindMatchIdsWithRunOutClock(DateTime now)
    {
        Func<BastionDbContext, List<int>> findMatchIds = context => LoadMatchIdsWithRunOutClock(context, now);
        return _newContextRunner.Run(findMatchIds);
    }

    public IReadOnlyList<int> FindMatchIdsWithAbsentPlayer(DateTime now)
    {
        Func<BastionDbContext, List<int>> findMatchIds = context => LoadMatchIdsWithAbsentPlayer(context, now);
        return _newContextRunner.Run(findMatchIds);
    }

    public Lookup<int> FindUnfinishedMatchId(int accountId)
    {
        Func<BastionDbContext, Lookup<int>> findMatchId = context => LoadUnfinishedMatchId(context, accountId);
        return _newContextRunner.Run(findMatchId);
    }

    public Lookup<int> FindMissedMatchId(int accountId, DateTime missedSince)
    {
        Func<BastionDbContext, Lookup<int>> findMatchId = context => LoadMissedMatchId(context, accountId, missedSince);
        return _newContextRunner.Run(findMatchId);
    }

    public IReadOnlyDictionary<int, string> FindNicknames(IReadOnlyCollection<int> accountIds)
    {
        ArgumentNullException.ThrowIfNull(accountIds);

        Func<BastionDbContext, Dictionary<int, string>> findNicknames = context => LoadNicknames(context, accountIds);
        return _newContextRunner.Run(findNicknames);
    }

    public void SaveConnection(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);

        Func<BastionDbContext, int> saveConnection = context => UpdateMatchAndRoom(context, match);
        _newContextRunner.Run(saveConnection);
    }

    public void SaveDrawOffer(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);

        Func<BastionDbContext, int> saveDrawOffer = context => UpdateMatchAndRoom(context, match);
        _newContextRunner.Run(saveDrawOffer);
    }

    public IReadOnlyList<Match> FindMatchesInProgress()
    {
        return _newContextRunner.Run(LoadMatchesInProgress);
    }

    public void SaveRecoveredMatches(IReadOnlyList<Match> matches)
    {
        ArgumentNullException.ThrowIfNull(matches);

        Func<BastionDbContext, int> saveMatches = context => UpdateMatches(context, matches);
        _newContextRunner.Run(saveMatches);
    }

    private static bool HasUnfinishedParticipationInContext(BastionDbContext context, int accountId)
    {
        IQueryable<Participation> accountUnfinishedParticipations = SelectUnfinishedParticipations(context)
            .Where(participation => participation.AccountId == accountId);
        return accountUnfinishedParticipations.Any();
    }

    private static IQueryable<Participation> SelectUnfinishedParticipations(BastionDbContext context)
    {
        IQueryable<Participation> unfinishedParticipations = context.Participations
            .AsNoTracking()
            .Where(participation => !participation.Result.HasValue);
        return unfinishedParticipations;
    }

    private static Lookup<GameMode> LoadActiveGameMode(BastionDbContext context, GameModeCode code)
    {
        IQueryable<GameMode> activeModesWithCode = context.GameModes
            .AsNoTracking()
            .Where(gameMode => gameMode.Code == code)
            .Where(gameMode => gameMode.IsActive);
        GameMode? activeMode = activeModesWithCode.FirstOrDefault();
        return Lookup.FromNullable(activeMode, $"GameModeCode={code}");
    }

    private static Dictionary<int, short> LoadEloRatingsByAccountId(
        BastionDbContext context,
        byte gameModeId,
        IReadOnlyCollection<int> accountIds)
    {
        IQueryable<KeyValuePair<int, short>> eloRatings = context.ModeStatistics
            .AsNoTracking()
            .Where(statistic => statistic.GameModeId == gameModeId)
            .Where(statistic => accountIds.Contains(statistic.AccountId))
            .Select(statistic => new KeyValuePair<int, short>(statistic.AccountId, statistic.EloRating));
        return new Dictionary<int, short>(eloRatings);
    }

    private static Lookup<short> LoadEloRating(BastionDbContext context, int accountId, GameModeCode code)
    {
        IQueryable<short> eloRatings = context.ModeStatistics
            .AsNoTracking()
            .Where(statistic => statistic.AccountId == accountId)
            .Where(statistic => context.GameModes.Any(
                gameMode => gameMode.GameModeId == statistic.GameModeId && gameMode.Code == code))
            .Select(statistic => statistic.EloRating);
        short[] foundEloRatings = [.. eloRatings.Take(1)];
        if (foundEloRatings.Length == 0)
        {
            return Lookup.Missing<short>($"AccountId={accountId}; GameModeCode={code}");
        }

        return Lookup.Found(foundEloRatings[0]);
    }

    private static int AddMatch(BastionDbContext context, Match match)
    {
        context.Matches.Add(match);
        context.SaveChanges();
        return match.MatchId;
    }

    private static List<int> LoadAccountIdsWithUnfinishedParticipation(BastionDbContext context, int matchId)
    {
        IQueryable<int> accountIds = SelectUnfinishedParticipations(context)
            .Where(participation => participation.MatchId == matchId)
            .Select(participation => participation.AccountId);
        return [.. accountIds];
    }

    private static long AddMatchChatMessage(BastionDbContext context, Message message)
    {
        context.Messages.Add(message);
        context.SaveChanges();
        return message.MessageId;
    }

    private static Lookup<Match> LoadMatch(BastionDbContext context, int matchId)
    {
        IQueryable<Match> matchesWithId = context.Matches
            .AsNoTracking()
            .Include(match => match.Participations)
            .Include(match => match.Moves)
            .Include(match => match.DrawOffers)
            .AsSplitQuery()
            .Where(match => match.MatchId == matchId);
        Match? storedMatch = matchesWithId.FirstOrDefault();
        return Lookup.FromNullable(storedMatch, $"MatchId={matchId}");
    }

    private static int UpdateMatchAndRoom(BastionDbContext context, Match match)
    {
        TrackMatchWithStoredMoves(context, match);
        int savedRowCount = SaveMatchAndRoom(context, match);
        return savedRowCount;
    }

    private static void TrackMatchWithStoredMoves(BastionDbContext context, Match match)
    {
        context.Matches.Update(match);
        foreach (Move playedMove in match.Moves)
        {
            context.Entry(playedMove).State = EntityState.Unchanged;
        }
    }

    private static int SaveMatchAndRoom(BastionDbContext context, Match match)
    {
        if (match.MatchType == MatchType.Private && match.IsFinished())
        {
            FinishRoomOfMatch(context, match);
        }

        return context.SaveChanges();
    }

    private static void FinishRoomOfMatch(BastionDbContext context, Match match)
    {
        IQueryable<Room> roomsInMatch = context.Rooms
            .Where(candidate => candidate.MatchId == match.MatchId)
            .Where(candidate => candidate.Status == RoomStatus.InMatch);
        Room? room = roomsInMatch.FirstOrDefault();
        if (room is null)
        {
            return;
        }

        DateTime endedAt = match.EndedAt ?? throw new InvalidOperationException("A finished match has no end time.");
        room.FinishMatch(endedAt);
    }

    private static Lookup<GameMode> LoadGameMode(BastionDbContext context, byte gameModeId)
    {
        IQueryable<GameMode> modesWithId = context.GameModes
            .AsNoTracking()
            .Where(gameMode => gameMode.GameModeId == gameModeId);
        GameMode? storedMode = modesWithId.FirstOrDefault();
        return Lookup.FromNullable(storedMode, $"GameModeId={gameModeId}");
    }

    private static int UpdateMatchWithNewestMove(BastionDbContext context, Match match)
    {
        TrackMatchWithStoredMoves(context, match);
        Move newestMove = match.Moves.MaxBy(playedMove => playedMove.MoveNumber)
            ?? throw new InvalidOperationException("A match with a new move has no moves.");
        context.Entry(newestMove).State = EntityState.Added;
        int savedRowCount = SaveMatchAndRoom(context, match);
        return savedRowCount;
    }

    private static List<int> LoadMatchIdsWithRunOutClock(BastionDbContext context, DateTime now)
    {
        IQueryable<int> matchIds = context.Matches
            .AsNoTracking()
            .Where(match => match.Status == MatchStatus.InProgress)
            .Where(match => match.Participations.Any(
                participation => participation.TurnOrder == match.CurrentTurnOrder
                    && participation.RemainingClockMilliseconds != null
                    && match.TurnStartedAt.AddMilliseconds(participation.RemainingClockMilliseconds.Value) <= now))
            .Select(match => match.MatchId);
        return [.. matchIds];
    }

    private static List<int> LoadMatchIdsWithAbsentPlayer(BastionDbContext context, DateTime now)
    {
        DateTime latestDisconnection = now - MatchConnectionPolicy.ReturnDelay;
        IQueryable<int> matchIds = context.Matches
            .AsNoTracking()
            .Where(match => match.Status == MatchStatus.InProgress)
            .Where(match => match.Participations.Any(
                participation => !participation.Result.HasValue
                    && !participation.IsConnected
                    && participation.DisconnectedAt <= latestDisconnection))
            .Where(match => match.Participations.Count == Match.TwoPlayerCount
                || match.Participations.Any(
                    participation => !participation.Result.HasValue && participation.IsConnected))
            .Select(match => match.MatchId);
        return [.. matchIds];
    }

    private static Lookup<int> LoadUnfinishedMatchId(BastionDbContext context, int accountId)
    {
        IQueryable<int> unfinishedMatchIds = SelectUnfinishedParticipations(context)
            .Where(participation => participation.AccountId == accountId)
            .OrderByDescending(participation => participation.MatchId)
            .Select(participation => participation.MatchId);
        return FindFirstMatchId(unfinishedMatchIds, accountId);
    }

    private static Lookup<int> LoadMissedMatchId(BastionDbContext context, int accountId, DateTime missedSince)
    {
        IQueryable<int> missedMatchIds = context.Participations
            .AsNoTracking()
            .Where(participation => participation.AccountId == accountId && participation.Result.HasValue)
            .Where(participation => !participation.IsConnected && participation.DisconnectedAt >= missedSince)
            .OrderByDescending(participation => participation.MatchId)
            .Select(participation => participation.MatchId);
        return FindFirstMatchId(missedMatchIds, accountId);
    }

    private static Lookup<int> FindFirstMatchId(IQueryable<int> sortedMatchIds, int accountId)
    {
        List<int> matchIds = [.. sortedMatchIds.Take(1)];
        if (matchIds.Count == 0)
        {
            return Lookup.Missing<int>($"AccountId={accountId}");
        }

        return Lookup.Found(matchIds[0]);
    }

    private static Dictionary<int, string> LoadNicknames(BastionDbContext context, IReadOnlyCollection<int> accountIds)
    {
        IQueryable<Account> accounts = context.Accounts
            .AsNoTracking()
            .Where(account => accountIds.Contains(account.AccountId));
        return accounts.ToDictionary(account => account.AccountId, account => account.Nickname);
    }

    private static List<Match> LoadMatchesInProgress(BastionDbContext context)
    {
        IQueryable<Match> matchesInProgress = context.Matches
            .AsNoTracking()
            .Include(match => match.Participations)
            .Where(match => match.Status == MatchStatus.InProgress);
        return [.. matchesInProgress];
    }

    private static int UpdateMatches(BastionDbContext context, IReadOnlyList<Match> matches)
    {
        context.Matches.UpdateRange(matches);
        return context.SaveChanges();
    }

    private static List<ModeStatistic> LoadModeStatistics(
        BastionDbContext context,
        byte gameModeId,
        IReadOnlyCollection<int> accountIds)
    {
        IQueryable<ModeStatistic> modeStatistics = context.ModeStatistics
            .AsNoTracking()
            .Where(statistic => statistic.GameModeId == gameModeId)
            .Where(statistic => accountIds.Contains(statistic.AccountId));
        return [.. modeStatistics];
    }

    private static int UpdateClosureWithNewestMove(BastionDbContext context, MatchClosure closure)
    {
        TrackStatistics(context, closure);
        int savedRowCount = UpdateMatchWithNewestMove(context, closure.Match);
        return savedRowCount;
    }

    private static void TrackStatistics(BastionDbContext context, MatchClosure closure)
    {
        context.ModeStatistics.UpdateRange(closure.UpdatedStatistics);
        context.ModeStatistics.AddRange(closure.StartedStatistics);
    }

    private static int UpdateClosure(BastionDbContext context, MatchClosure closure)
    {
        TrackStatistics(context, closure);
        int savedRowCount = UpdateMatchAndRoom(context, closure.Match);
        return savedRowCount;
    }
}
