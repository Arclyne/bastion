using System;
using Bastion.Domain.Rooms;
using Xunit;

namespace Bastion.Domain.Tests.Rooms;

public sealed class TestWaitingRoomIdleness
{
    private const int GuestAccountId = 8;
    private const string GuestNickname = "pedro_peon";

    private static readonly DateTime _firstReview = new(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _limit = _firstReview + RoomPolicy.IdleLimit;

    [Fact]
    public void IsIdle_NeverReviewed_ReturnsFalse()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();

        Assert.False(room.IsIdle(_limit));
    }

    [Fact]
    public void IsIdle_JustBeforeTheLimit_ReturnsFalse()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        room.NoteChanges(_firstReview);

        Assert.False(room.IsIdle(_limit.AddTicks(-1)));
    }

    [Fact]
    public void IsIdle_NothingChangedUntilTheLimit_ReturnsTrue()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        room.NoteChanges(_firstReview);
        room.NoteChanges(_limit);

        Assert.True(room.IsIdle(_limit));
    }

    [Fact]
    public void IsIdle_SomeoneJoinedMeanwhile_ReturnsFalse()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        room.NoteChanges(_firstReview);
        room.Admit(new RoomMember(GuestAccountId, GuestNickname));
        room.NoteChanges(_limit);

        Assert.False(room.IsIdle(_limit));
    }

    [Fact]
    public void IsIdle_NothingChangedSinceSomeoneJoined_ReturnsTrue()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        room.NoteChanges(_firstReview);
        room.Admit(new RoomMember(GuestAccountId, GuestNickname));
        room.NoteChanges(_limit);
        DateTime secondLimit = _limit + RoomPolicy.IdleLimit;
        room.NoteChanges(secondLimit);

        Assert.True(room.IsIdle(secondLimit));
    }
}
