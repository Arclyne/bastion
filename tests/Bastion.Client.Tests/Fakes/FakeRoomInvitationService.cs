using System;
using Bastion.Contracts.Rooms;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeRoomInvitationService : IRoomInvitationService
{
    public RoomState RoomAnswer { get; set; } = new();

    public Exception? Failure { get; set; }

    public string? ReceivedOperation { get; private set; }

    public string? ReceivedSessionToken { get; private set; }

    public FriendChallenge? ReceivedChallenge { get; private set; }

    public string? ReceivedHostNickname { get; private set; }

    public RoomState InviteFriend(string? sessionToken, FriendChallenge? challenge)
    {
        ReceivedChallenge = challenge;
        Receive(nameof(InviteFriend), sessionToken);
        return RoomAnswer;
    }

    public RoomState AcceptInvitation(string? sessionToken, string? hostNickname)
    {
        ReceivedHostNickname = hostNickname;
        Receive(nameof(AcceptInvitation), sessionToken);
        return RoomAnswer;
    }

    public void DeclineInvitation(string? sessionToken, string? hostNickname)
    {
        ReceivedHostNickname = hostNickname;
        Receive(nameof(DeclineInvitation), sessionToken);
    }

    private void Receive(string operation, string? sessionToken)
    {
        ReceivedOperation = operation;
        ReceivedSessionToken = sessionToken;
        FakeFailure.ThrowIfSet(Failure);
    }
}
