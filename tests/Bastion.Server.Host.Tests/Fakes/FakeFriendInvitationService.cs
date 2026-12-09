using System;
using Bastion.Domain.GameModes;
using Bastion.Server.Application.Rooms;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeFriendInvitationService : IFriendInvitationService
{
    private const byte NoWalls = 0;
    private const byte NoClock = 0;

    public RoomSnapshot RoomAnswer { get; set; } = FakeRooms.CreateEmpty();

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public RequestedInvitation ReceivedInvitation { get; private set; } = new(
        string.Empty,
        new RequestedRoomSettings(GameModeCode.Classic, NoWalls, NoClock));

    public string ReceivedHostNickname { get; private set; } = string.Empty;

    public DateTime ReceivedNow { get; private set; }

    public int InviteCallCount { get; private set; }

    public int AcceptCallCount { get; private set; }

    public int DeclineCallCount { get; private set; }

    public RoomSnapshot InviteFriend(string sessionToken, RequestedInvitation invitation, DateTime now)
    {
        InviteCallCount++;
        ReceivedInvitation = invitation;
        RecordRequest(sessionToken, now);
        return RoomAnswer;
    }

    public RoomSnapshot AcceptInvitation(string sessionToken, string hostNickname, DateTime now)
    {
        AcceptCallCount++;
        ReceivedHostNickname = hostNickname;
        RecordRequest(sessionToken, now);
        return RoomAnswer;
    }

    public void DeclineInvitation(string sessionToken, string hostNickname, DateTime now)
    {
        DeclineCallCount++;
        ReceivedHostNickname = hostNickname;
        RecordRequest(sessionToken, now);
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
