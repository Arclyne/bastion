using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Matchmaking.Creation;

public sealed class RankedMatchCreator : IRankedMatchCreator
{
    private const string AccountIdSeparator = ",";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(RankedMatchCreator));

    private readonly IMatchRepository _matchRepository;
    private readonly ITurnOrderShuffler _turnOrderShuffler;
    private readonly IMatchmakingNotifier _matchmakingNotifier;
    private readonly IMatchmakingPool _matchmakingPool;

    public RankedMatchCreator(
        IMatchRepository matchRepository,
        ITurnOrderShuffler turnOrderShuffler,
        IMatchmakingNotifier matchmakingNotifier,
        IMatchmakingPool matchmakingPool)
    {
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(turnOrderShuffler);
        ArgumentNullException.ThrowIfNull(matchmakingNotifier);
        ArgumentNullException.ThrowIfNull(matchmakingPool);

        _matchRepository = matchRepository;
        _turnOrderShuffler = turnOrderShuffler;
        _matchmakingNotifier = matchmakingNotifier;
        _matchmakingPool = matchmakingPool;
    }

    public void CreateMatch(MatchPairing pairing, DateTime startedAt)
    {
        ArgumentNullException.ThrowIfNull(pairing);

        try
        {
            CreateOrRecoverMatch(pairing, startedAt);
        }
        finally
        {
            _matchmakingPool.Release(pairing);
        }
    }

    private void CreateOrRecoverMatch(MatchPairing pairing, DateTime startedAt)
    {
        try
        {
            CreateMatchInActiveMode(pairing, startedAt);
        }
        catch (MatchRepositoryException ex)
        {
            _logger.Error($"The ranked match could not be created. AccountIds={ListAccountIds(pairing)}", ex);
            SettleFailedCreation(pairing);
        }
    }

    private void CreateMatchInActiveMode(MatchPairing pairing, DateTime startedAt)
    {
        Lookup<GameMode> foundGameMode = _matchRepository.FindActiveGameMode(pairing.Choice.GameModeCode);
        if (!foundGameMode.IsFound)
        {
            _logger.Error(
                "The ranked match was not created because no active game mode has its code. "
                + $"GameModeCode={pairing.Choice.GameModeCode}; AccountIds={ListAccountIds(pairing)}");
            GiveUp(pairing);
            return;
        }

        GameMode gameMode = foundGameMode.GetValue();
        if (gameMode.PlayerCount != pairing.Players.Count)
        {
            _logger.Error(
                "The ranked match was not created because its game mode seats another number of players. "
                + $"PlayerCount={gameMode.PlayerCount}; AccountIds={ListAccountIds(pairing)}");
            GiveUp(pairing);
            return;
        }

        if (!_matchmakingPool.IsStillPaired(pairing))
        {
            _logger.Info(
                "The ranked match was not created because a paired player left; the others keep waiting. "
                + $"AccountIds={ListAccountIds(pairing)}");
            _matchmakingPool.UndoPairing(pairing);
            return;
        }

        var format = new MatchFormat(gameMode, pairing.Choice.ClockMinutes);
        CreatedMatch createdMatch = StartAndSaveMatch(pairing, format, startedAt);
        Announce(pairing, createdMatch);
    }

    private static string ListAccountIds(MatchPairing pairing)
    {
        IEnumerable<int> pairedAccountIds = pairing.Players.Select(player => player.AccountId);
        return string.Join(AccountIdSeparator, pairedAccountIds);
    }

    private void GiveUp(MatchPairing pairing)
    {
        _matchmakingPool.Complete(pairing);
        foreach (MatchSearch matchSearch in pairing.Players)
        {
            _matchmakingNotifier.NotifySearchEnded(matchSearch.AccountId, SearchEndReason.MatchCreationFailed);
        }
    }

    private void Announce(MatchPairing pairing, CreatedMatch createdMatch)
    {
        _logger.Info($"Ranked match created. MatchId={createdMatch.MatchId}; AccountIds={ListAccountIds(pairing)}");
        _matchmakingPool.Complete(pairing);
        _matchmakingNotifier.NotifyMatchFound(createdMatch);
    }

    private void SettleFailedCreation(MatchPairing pairing)
    {
        try
        {
            Lookup<Match> foundMatch = FindSavedMatch(pairing);
            if (foundMatch.IsFound)
            {
                AnnounceSavedMatch(pairing, foundMatch.GetValue());
                return;
            }

            RemovePlayersOfAnotherMatch(pairing);
        }
        catch (MatchRepositoryException ex)
        {
            _logger.Error(
                "The matches of the paired players could not be checked; they keep waiting. "
                + $"AccountIds={ListAccountIds(pairing)}",
                ex);
        }
    }

    private Lookup<Match> FindSavedMatch(MatchPairing pairing)
    {
        Lookup<int> foundMatchId = _matchRepository.FindUnfinishedMatchId(pairing.Players[0].AccountId);
        if (!foundMatchId.IsFound)
        {
            string accountIds = ListAccountIds(pairing);
            return Lookup.Missing<Match>($"AccountIds={accountIds}");
        }

        int matchId = foundMatchId.GetValue();
        Lookup<Match> foundMatch = _matchRepository.FindMatch(matchId);
        if (!foundMatch.IsFound || !IsPlayedByAll(foundMatch.GetValue(), pairing))
        {
            return Lookup.Missing<Match>($"MatchId={matchId}");
        }

        return foundMatch;
    }

    private static bool IsPlayedByAll(Match match, MatchPairing pairing)
    {
        return pairing.Players.All(player => match.IsPlayedBy(player.AccountId));
    }

    private void AnnounceSavedMatch(MatchPairing pairing, Match savedMatch)
    {
        Lookup<GameMode> foundGameMode = _matchRepository.FindGameMode(savedMatch.GameModeId);
        var format = new MatchFormat(foundGameMode.GetValue(), savedMatch.ClockMinutes);
        List<CreatedMatchParticipant> participants = ToParticipants(savedMatch, pairing.Players);
        var createdMatch = new CreatedMatch(savedMatch.MatchId, format, participants);
        Announce(pairing, createdMatch);
    }

    private void RemovePlayersOfAnotherMatch(MatchPairing pairing)
    {
        IEnumerable<int> busyAccountIds = pairing.Players
            .Select(player => player.AccountId)
            .Where(_matchRepository.HasUnfinishedParticipation);
        foreach (int accountId in busyAccountIds)
        {
            _logger.Warn(
                "A paired player already had an unfinished match; the others keep waiting. "
                + $"AccountId={accountId}");
            _matchmakingPool.TryRemove(accountId);
            _matchmakingNotifier.NotifySearchEnded(accountId, SearchEndReason.MatchCreationFailed);
        }
    }

    private CreatedMatch StartAndSaveMatch(MatchPairing pairing, MatchFormat format, DateTime startedAt)
    {
        IReadOnlyList<MatchSearch> playersInTurnOrder = _turnOrderShuffler.ShuffleTurnOrder(pairing.Players);
        List<MatchEntrant> entrants = CreateEntrants(playersInTurnOrder, format.GameMode.GameModeId);
        var match = Match.StartRanked(format, entrants, startedAt);
        int matchId = _matchRepository.SaveMatch(match);
        List<CreatedMatchParticipant> participants = ToParticipants(match, playersInTurnOrder);
        return new CreatedMatch(matchId, format, participants);
    }

    private List<MatchEntrant> CreateEntrants(IReadOnlyList<MatchSearch> playersInTurnOrder, byte gameModeId)
    {
        IEnumerable<int> accountIdsInTurnOrder = playersInTurnOrder.Select(player => player.AccountId);
        List<int> accountIds = [.. accountIdsInTurnOrder];
        IReadOnlyDictionary<int, short> eloRatingsByAccountId = _matchRepository.FindEloRatingsByAccountId(
            gameModeId,
            accountIds);

        var entrants = new List<MatchEntrant>();
        foreach (int accountId in accountIds)
        {
            short eloRating = eloRatingsByAccountId.GetValueOrDefault(accountId, ModeStatistic.DefaultEloRating);
            var entrant = new MatchEntrant(accountId, eloRating);
            entrants.Add(entrant);
        }

        return entrants;
    }

    private static List<CreatedMatchParticipant> ToParticipants(Match match, IReadOnlyList<MatchSearch> players)
    {
        var participants = new List<CreatedMatchParticipant>();
        foreach (Participation participation in match.Participations)
        {
            MatchSearch matchSearch = players.First(player => player.AccountId == participation.AccountId);
            var connectedPlayer = new ConnectedPlayer(matchSearch.AccountId, matchSearch.Nickname)
            {
                Avatar = matchSearch.Avatar,
            };
            var participant = new CreatedMatchParticipant(
                connectedPlayer,
                participation.InitialElo,
                participation.TurnOrder);
            participants.Add(participant);
        }

        return participants;
    }
}
