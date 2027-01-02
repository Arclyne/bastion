using System;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Rooms;
using Xunit;

namespace Bastion.Server.Application.Tests.Rooms;

public sealed class TestPrivateRoomKicks
{
    private const int AttemptsBelowLimit = RoomPolicy.MaximumFailedCodeAttempts - 1;

    private readonly PrivateRoomServiceBench _bench = new();

    [Fact]
    public void KickPlayer_GuestWhoJustLeft_KeepsThemOut()
    {
        _bench.OpenRoomWithGuest();
        LeaveAsGuest();
        KickGuest();

        RoomRejectedException? rejection = RecordJoin(PrivateRoomServiceBench.Code);

        Assert.Equal(RoomRejection.Kicked, rejection?.Rejection);
    }

    [Fact]
    public void KickPlayer_FormerHostWhoLeft_KeepsThemOut()
    {
        _bench.OpenRoomWithGuest();
        _bench.Service.LeaveRoom(PrivateRoomServiceBench.HostToken, PrivateRoomServiceBench.Now);
        _bench.Service.KickPlayer(
            PrivateRoomServiceBench.GuestToken,
            PrivateRoomServiceBench.HostNickname,
            PrivateRoomServiceBench.Now);
        Action join = () => _bench.Service.JoinRoom(
            PrivateRoomServiceBench.HostToken,
            PrivateRoomServiceBench.Code,
            PrivateRoomServiceBench.Now);

        var rejection = Record.Exception(join) as RoomRejectedException;

        Assert.Equal(RoomRejection.Kicked, rejection?.Rejection);
    }

    [Fact]
    public void KickPlayer_GuestWhoJustLeft_NotifiesNobody()
    {
        _bench.OpenRoomWithGuest();
        LeaveAsGuest();

        KickGuest();

        Assert.Empty(_bench.RoomNotifier.KickedAccountIds);
    }

    [Fact]
    public void KickPlayer_GuestWhoLeftAndCameBack_FreesTheSeat()
    {
        _bench.OpenRoomWithGuest();
        LeaveAsGuest();
        _bench.JoinGuest();

        RoomSnapshot room = KickGuest();

        Assert.Single(room.Members);
    }

    [Fact]
    public void KickPlayer_NeverInTheRoom_DoesNotKeepThemOut()
    {
        _bench.OpenHostRoom();
        _bench.AddGuest();
        KickGuest();

        RoomSnapshot room = _bench.JoinGuest();

        Assert.Equal(2, room.Members.Count);
    }

    [Fact]
    public void JoinRoom_MatchStartedAfterWrongCodes_DoesNotCountAsAFailedCode()
    {
        _bench.OpenHostRoom();
        _bench.AddGuest();
        FailCodes(AttemptsBelowLimit);
        _bench.Rooms.CodesInMatch.Add(PrivateRoomServiceBench.WrongCode);
        RecordJoin(PrivateRoomServiceBench.WrongCode);

        RoomRejectedException? rejection = RecordJoin(PrivateRoomServiceBench.WrongCode);

        Assert.Equal(RoomRejection.MatchStarted, rejection?.Rejection);
    }

    [Fact]
    public void JoinRoom_MatchStarted_ForgivesOnlyThatAttempt()
    {
        _bench.OpenHostRoom();
        _bench.AddGuest();
        FailCodes(AttemptsBelowLimit);
        _bench.Rooms.CodesInMatch.Add(PrivateRoomServiceBench.WrongCode);
        RecordJoin(PrivateRoomServiceBench.WrongCode);
        _bench.Rooms.CodesInMatch.Clear();
        RecordJoin(PrivateRoomServiceBench.WrongCode);

        RoomRejectedException? rejection = RecordJoin(PrivateRoomServiceBench.WrongCode);

        Assert.Equal(RoomRejection.TooManyAttempts, rejection?.Rejection);
    }

    [Theory]
    [InlineData(AttemptsBelowLimit, false)]
    [InlineData(RoomPolicy.MaximumFailedCodeAttempts, true)]
    public void HasUsedUpCodeAttempts_WrongCodes_IsTrueFromTheLimit(int failureCount, bool isExpectedToBeOut)
    {
        _bench.AddGuest();
        FailCodes(failureCount);

        bool hasUsedUpAttempts = _bench.Registry.HasUsedUpCodeAttempts(
            PrivateRoomServiceBench.GuestAccountId,
            PrivateRoomServiceBench.Now);

        Assert.Equal(isExpectedToBeOut, hasUsedUpAttempts);
    }

    [Fact]
    public void HasUsedUpCodeAttempts_NoWrongCodes_IsFalse()
    {
        bool hasUsedUpAttempts = _bench.Registry.HasUsedUpCodeAttempts(
            PrivateRoomServiceBench.GuestAccountId,
            PrivateRoomServiceBench.Now);

        Assert.False(hasUsedUpAttempts);
    }

    [Fact]
    public void LeaveRoom_Guest_IsNotToldAboutTheirOwnDeparture()
    {
        _bench.OpenRoomWithGuest();

        LeaveAsGuest();

        Assert.Equal(PrivateRoomServiceBench.GuestAccountId, _bench.RoomNotifier.UpdatedRooms[^1].OriginAccountId);
    }

    private void LeaveAsGuest()
    {
        _bench.Service.LeaveRoom(PrivateRoomServiceBench.GuestToken, PrivateRoomServiceBench.Now);
    }

    private RoomSnapshot KickGuest()
    {
        return _bench.Service.KickPlayer(
            PrivateRoomServiceBench.HostToken,
            PrivateRoomServiceBench.GuestNickname,
            PrivateRoomServiceBench.Now);
    }

    private void FailCodes(int failureCount)
    {
        for (int failureIndex = 0; failureIndex < failureCount; failureIndex++)
        {
            RecordJoin(PrivateRoomServiceBench.WrongCode);
        }
    }

    private RoomRejectedException? RecordJoin(string code)
    {
        Action join = () => _bench.Service.JoinRoom(
            PrivateRoomServiceBench.GuestToken,
            code,
            PrivateRoomServiceBench.Now);
        return Record.Exception(join) as RoomRejectedException;
    }
}
