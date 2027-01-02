using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bastion.Domain.Matches;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Rooms;

public sealed class TestPrivateRoomStarts
{
    private const int StrangerAccountId = 99;
    private const int SavedMatchId = 0;
    private const int PatienceSeconds = 5;

    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(PatienceSeconds);

    private readonly PrivateRoomServiceBench _bench = new();

    [Fact]
    public void StartMatch_MatchBeingSaved_KeepsAnsweringOtherRooms()
    {
        _bench.OpenReadyRoom();
        bool isAnswered = false;
        _bench.Rooms.MatchArrived = _ => isAnswered = AskForAnotherRoom().Wait(
            _patience,
            TestContext.Current.CancellationToken);

        StartMatch();

        Assert.True(isAnswered);
    }

    [Fact]
    public void SetReady_MatchBeingSaved_RejectsMatchStarted()
    {
        _bench.OpenReadyRoom();
        RoomRejectedException? rejection = null;
        Action setReady = () => _bench.Service.SetReady(
            PrivateRoomServiceBench.GuestToken,
            isReady: false,
            PrivateRoomServiceBench.Now);
        _bench.Rooms.MatchArrived = _ => rejection = Record.Exception(setReady) as RoomRejectedException;

        StartMatch();

        Assert.Equal(RoomRejection.MatchStarted, rejection?.Rejection);
    }

    [Fact]
    public void StartMatch_AlreadyStarting_RejectsMatchStarted()
    {
        _bench.OpenReadyRoom();
        RoomRejectedException? rejection = null;
        _bench.Rooms.MatchArrived = _ => rejection = RecordStart() as RoomRejectedException;

        StartMatch();

        Assert.Equal((RoomRejection.MatchStarted, 1), (rejection?.Rejection, _bench.Rooms.MatchSaveCount));
    }

    [Fact]
    public void LeaveRoom_MatchBeingSaved_KeepsTheMatch()
    {
        _bench.OpenReadyRoom();
        _bench.Rooms.MatchArrived = _ => LeaveAsGuest();

        StartMatch();

        Assert.Single(_bench.MatchmakingNotifier.CreatedMatches);
    }

    [Fact]
    public void LeaveRoom_MatchBeingSaved_DoesNotAnnounceTheDeparture()
    {
        _bench.OpenReadyRoom();
        int updateCount = _bench.RoomNotifier.UpdatedRooms.Count;
        _bench.Rooms.MatchArrived = _ => LeaveAsGuest();

        StartMatch();

        Assert.Equal(updateCount, _bench.RoomNotifier.UpdatedRooms.Count);
    }

    [Fact]
    public void LeaveRoom_MatchCouldNotBeSaved_FreesTheGuest()
    {
        _bench.OpenReadyRoom();
        _bench.Rooms.MatchArrived = _ => LeaveAsGuest();
        _bench.Rooms.MatchSaveFailure = new RoomRepositoryException();

        RecordStart();

        Assert.False(_bench.Registry.IsInRoom(PrivateRoomServiceBench.GuestAccountId));
    }

    [Fact]
    public void LeaveRoom_EveryoneLeftAndTheRoomCannotBeClosed_ReportsTheFailedStart()
    {
        _bench.OpenReadyRoom();
        _bench.Rooms.MatchArrived = _ => LeaveAsEveryone();
        var saveFailure = new RoomRepositoryException();
        _bench.Rooms.MatchSaveFailure = saveFailure;
        _bench.Rooms.CloseFailure = new RoomRepositoryException();

        Exception? failure = RecordStart();

        Assert.Same(saveFailure, failure);
    }

    [Fact]
    public void StartMatch_GuestWithoutChannel_RejectsNotReadyToStart()
    {
        _bench.OpenReadyRoom();
        _bench.MatchmakingNotifier.SubscribedAccountIds.Remove(PrivateRoomServiceBench.GuestAccountId);

        var rejection = RecordStart() as RoomRejectedException;

        Assert.Equal((RoomRejection.NotReadyToStart, 0), (rejection?.Rejection, _bench.Rooms.MatchSaveCount));
    }

    [Fact]
    public void StartMatch_GuestInAnotherMatch_RejectsNotReadyToStart()
    {
        _bench.OpenReadyRoom();
        _bench.Matches.AccountIdsWithUnfinishedParticipation.Add(PrivateRoomServiceBench.GuestAccountId);

        var rejection = RecordStart() as RoomRejectedException;

        Assert.Equal((RoomRejection.NotReadyToStart, 0), (rejection?.Rejection, _bench.Rooms.MatchSaveCount));
    }

    [Fact]
    public void StartMatch_AfterARejectedStart_StartsTheMatch()
    {
        _bench.OpenReadyRoom();
        _bench.MatchmakingNotifier.SubscribedAccountIds.Remove(PrivateRoomServiceBench.GuestAccountId);
        RecordStart();
        _bench.MatchmakingNotifier.SubscribedAccountIds.Add(PrivateRoomServiceBench.GuestAccountId);

        StartMatch();

        Assert.Single(_bench.MatchmakingNotifier.CreatedMatches);
    }

    [Fact]
    public void StartMatch_SavedButAnswerLost_AnnouncesTheSavedMatch()
    {
        _bench.OpenReadyRoom();
        _bench.Rooms.MatchArrived = KeepAsUnfinished;
        _bench.Rooms.MatchSaveFailure = new RoomRepositoryException();

        StartMatch();

        Assert.Equal(SavedMatchId, Assert.Single(_bench.MatchmakingNotifier.CreatedMatches).MatchId);
    }

    [Fact]
    public void StartMatch_SavedButAnswerLost_FreesTheRoom()
    {
        _bench.OpenReadyRoom();
        _bench.Rooms.MatchArrived = KeepAsUnfinished;
        _bench.Rooms.MatchSaveFailure = new RoomRepositoryException();

        StartMatch();

        Assert.False(_bench.Registry.IsInRoom(PrivateRoomServiceBench.HostAccountId));
    }

    [Fact]
    public void StartMatch_SecondTryAfterALostAnswer_DoesNotSaveAnotherMatch()
    {
        _bench.OpenReadyRoom();
        _bench.Rooms.MatchArrived = KeepAsUnfinishedWithoutReads;
        _bench.Rooms.MatchSaveFailure = new RoomRepositoryException();
        RecordStart();
        _bench.Matches.MatchReadFailure = null;

        StartMatch();

        Assert.Equal(
            (1, 1),
            (_bench.Rooms.MatchSaveCount, _bench.MatchmakingNotifier.CreatedMatches.Count));
    }

    [Fact]
    public void StartMatch_HostInAMatchWithoutTheGuest_RejectsNotReadyToStart()
    {
        _bench.OpenReadyRoom();
        Match otherMatch = CreateMatchAgainstStranger();
        KeepAsUnfinished(otherMatch);

        var rejection = RecordStart() as RoomRejectedException;

        Assert.Equal(RoomRejection.NotReadyToStart, rejection?.Rejection);
    }

    private void KeepAsUnfinished(Match match)
    {
        _bench.Matches.MatchesById[match.MatchId] = match;
        _bench.Matches.UnfinishedMatchIdsByAccountId[PrivateRoomServiceBench.HostAccountId] = match.MatchId;
        _bench.Matches.AccountIdsWithUnfinishedParticipation.Add(PrivateRoomServiceBench.HostAccountId);
    }

    private void KeepAsUnfinishedWithoutReads(Match match)
    {
        KeepAsUnfinished(match);
        _bench.Matches.MatchReadFailure = new MatchRepositoryException();
    }

    private static Match CreateMatchAgainstStranger()
    {
        var format = new MatchFormat(GameModeSampleFactory.CreateClassic(), MatchmakingPolicy.DefaultClockMinutes);
        List<MatchEntrant> entrants =
        [
            new MatchEntrant(PrivateRoomServiceBench.HostAccountId, EloRating: null),
            new MatchEntrant(StrangerAccountId, EloRating: null),
        ];
        return Match.StartPrivate(format, entrants, PrivateRoomServiceBench.Now);
    }

    private Task<bool> AskForAnotherRoom()
    {
        return Task.Run(() => _bench.Registry.IsInRoom(StrangerAccountId));
    }

    private void LeaveAsGuest()
    {
        _bench.Service.LeaveRoom(PrivateRoomServiceBench.GuestToken, PrivateRoomServiceBench.Now);
    }

    private void LeaveAsEveryone()
    {
        LeaveAsGuest();
        _bench.Service.LeaveRoom(PrivateRoomServiceBench.HostToken, PrivateRoomServiceBench.Now);
    }

    private int StartMatch()
    {
        return _bench.Service.StartMatch(PrivateRoomServiceBench.HostToken, PrivateRoomServiceBench.Now);
    }

    private Exception? RecordStart()
    {
        return Record.Exception(() => StartMatch());
    }
}
