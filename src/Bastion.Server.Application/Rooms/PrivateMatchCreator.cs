using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Domain.Matches;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking.Creation;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Rooms;

public sealed class PrivateMatchCreator : IPrivateMatchCreator
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(PrivateMatchCreator));

    private readonly IMatchRepository _matchRepository;
    private readonly IRoomRepository _roomRepository;
    private readonly ITurnOrderShuffler _turnOrderShuffler;

    public PrivateMatchCreator(IMatchRepository matchRepository, IRoomRepository roomRepository, ITurnOrderShuffler turnOrderShuffler)
    {
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(roomRepository);
        ArgumentNullException.ThrowIfNull(turnOrderShuffler);

        _matchRepository = matchRepository;
        _roomRepository = roomRepository;
        _turnOrderShuffler = turnOrderShuffler;
    }

    public CreatedMatch CreateMatch(RoomSnapshot room, DateTime startedAt)
    {
        ArgumentNullException.ThrowIfNull(room);

        Lookup<Match> savedMatch = FindSavedMatch(room);
        if (savedMatch.IsFound)
        {
            return ToCreatedMatch(room, savedMatch.GetValue());
        }

        VerifyMembersAreFree(room);
        return SaveOrRecoverMatch(room, startedAt);
    }

    private void VerifyMembersAreFree(RoomSnapshot room)
    {
        if (room.Members.Any(member => _matchRepository.HasUnfinishedParticipation(member.AccountId)))
        {
            throw new RoomRejectedException(RoomRejection.NotReadyToStart);
        }
    }

    private CreatedMatch SaveOrRecoverMatch(RoomSnapshot room, DateTime startedAt)
    {
        try
        {
            return StartAndSaveMatch(room, startedAt);
        }
        catch (RoomRepositoryException ex)
        {
            _logger.Error($"The private match could not be confirmed as saved. RoomId={room.Identity.RoomId}", ex);
            Lookup<Match> savedMatch = FindSavedMatch(room);
            if (!savedMatch.IsFound)
            {
                throw;
            }

            return ToCreatedMatch(room, savedMatch.GetValue());
        }
    }

    private CreatedMatch StartAndSaveMatch(RoomSnapshot room, DateTime startedAt)
    {
        IReadOnlyList<RoomMemberSnapshot> membersInTurnOrder = _turnOrderShuffler.ShuffleTurnOrder(room.Members);
        MatchFormat format = ToFormat(room);
        IReadOnlyDictionary<int, short> eloRatingsByAccountId = FindEloRatings(room);
        IEnumerable<MatchEntrant> unratedEntrants = membersInTurnOrder
            .Select(member => new MatchEntrant(member.AccountId, EloRating: null));
        List<MatchEntrant> entrants = [.. unratedEntrants];
        var match = Match.StartPrivate(format, entrants, startedAt);
        int matchId = _roomRepository.SaveRoomMatch(room.Identity.RoomId, match);
        _logger.Info($"Private match created. MatchId={matchId}; RoomId={room.Identity.RoomId}");
        List<CreatedMatchParticipant> participants = ToParticipants(match, room.Members, eloRatingsByAccountId);
        return new CreatedMatch(matchId, format, participants);
    }

    private Lookup<Match> FindSavedMatch(RoomSnapshot room)
    {
        Lookup<int> foundMatchId = _matchRepository.FindUnfinishedMatchId(room.Members[0].AccountId);
        if (!foundMatchId.IsFound)
        {
            return Lookup.Missing<Match>($"RoomId={room.Identity.RoomId}");
        }

        int matchId = foundMatchId.GetValue();
        Lookup<Match> foundMatch = _matchRepository.FindMatch(matchId);
        if (!foundMatch.IsFound || !IsMatchOf(foundMatch.GetValue(), room))
        {
            return Lookup.Missing<Match>($"MatchId={matchId}");
        }

        return foundMatch;
    }

    private static bool IsMatchOf(Match match, RoomSnapshot room)
    {
        bool isPlayedByAll = room.Members.All(member => match.IsPlayedBy(member.AccountId));
        return isPlayedByAll && match.MatchType == MatchType.Private;
    }

    private CreatedMatch ToCreatedMatch(RoomSnapshot room, Match savedMatch)
    {
        _logger.Info($"Saved private match recovered. MatchId={savedMatch.MatchId}; RoomId={room.Identity.RoomId}");
        IReadOnlyDictionary<int, short> eloRatingsByAccountId = FindEloRatings(room);
        List<CreatedMatchParticipant> participants = ToParticipants(savedMatch, room.Members, eloRatingsByAccountId);
        return new CreatedMatch(savedMatch.MatchId, ToFormat(room), participants);
    }

    private static MatchFormat ToFormat(RoomSnapshot room)
    {
        return new MatchFormat(room.Settings.GameMode, room.Settings.ClockMinutes)
        {
            WallsPerPlayer = room.Settings.WallsPerPlayer,
        };
    }

    private IReadOnlyDictionary<int, short> FindEloRatings(RoomSnapshot room)
    {
        IEnumerable<int> memberAccountIds = room.Members.Select(member => member.AccountId);
        List<int> accountIds = [.. memberAccountIds];
        return _matchRepository.FindEloRatingsByAccountId(room.Settings.GameMode.GameModeId, accountIds);
    }

    private static List<CreatedMatchParticipant> ToParticipants(
        Match match,
        IReadOnlyList<RoomMemberSnapshot> members,
        IReadOnlyDictionary<int, short> eloRatingsByAccountId)
    {
        var participants = new List<CreatedMatchParticipant>();
        foreach (Participation participation in match.Participations)
        {
            RoomMemberSnapshot member = members.First(
                candidate => candidate.AccountId == participation.AccountId);
            short registeredElo = eloRatingsByAccountId.GetValueOrDefault(member.AccountId, ModeStatistic.DefaultEloRating);
            bool isGuest = GuestPolicy.IsGuestNickname(member.Nickname);
            short? shownElo = isGuest ? null : registeredElo;
            var player = new ConnectedPlayer(member.AccountId, member.Nickname)
            {
                Avatar = member.Avatar,
            };
            var participant = new CreatedMatchParticipant(player, shownElo, participation.TurnOrder);
            participants.Add(participant);
        }

        return participants;
    }
}
