using System;
using Bastion.Contracts.Rooms;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeRoomInvitationService : IRoomInvitationService
{
    public Exception? Failure { get; set; }

    public RoomState InviteFriend(string? sessionToken, FriendChallenge? challenge)
    {
        ThrowFailureIfSet();
        return new RoomState();
    }

    public RoomState AcceptInvitation(string? sessionToken, string? hostNickname)
    {
        ThrowFailureIfSet();
        return new RoomState();
    }

    public void DeclineInvitation(string? sessionToken, string? hostNickname)
    {
        ThrowFailureIfSet();
    }

    private void ThrowFailureIfSet()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
