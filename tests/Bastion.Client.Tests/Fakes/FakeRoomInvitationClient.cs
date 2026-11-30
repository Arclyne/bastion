using System;
using System.Collections.Generic;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Rooms;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeRoomInvitationClient : IRoomInvitationClient
{
    public FakeRoomInvitationClient()
    {
        InvitedFriendCodes = [];
        AcceptedHostNicknames = [];
        DeclinedHostNicknames = [];
    }

    public event EventHandler<RoomInvitationReceivedEventArgs>? InvitationReceived;

    public event EventHandler<RoomInvitationEndedEventArgs>? InvitationEnded;

    public PrivateRoom? NextRoom { get; set; }

    public Exception? Failure { get; set; }

    public List<string> InvitedFriendCodes { get; }

    public PrivateRoomOptions? InvitedOptions { get; private set; }

    public List<string> AcceptedHostNicknames { get; }

    public List<string> DeclinedHostNicknames { get; }

    public PrivateRoom InviteFriend(string sessionToken, string friendCode, PrivateRoomOptions options)
    {
        InvitedFriendCodes.Add(friendCode);
        InvitedOptions = options;
        return AnswerRoom();
    }

    public PrivateRoom AcceptInvitation(string sessionToken, string hostNickname)
    {
        AcceptedHostNicknames.Add(hostNickname);
        return AnswerRoom();
    }

    public void DeclineInvitation(string sessionToken, string hostNickname)
    {
        ThrowFailure();
        DeclinedHostNicknames.Add(hostNickname);
    }

    public void RaiseInvitationReceived(string hostNickname, PrivateRoomOptions options, TimeSpan remainingTime)
    {
        var invitation = new RoomInvitationReceivedEventArgs(hostNickname, options, remainingTime);
        InvitationReceived?.Invoke(this, invitation);
    }

    public void RaiseInvitationEnded(string hostNickname, string inviteeNickname, InvitationEndReason reason)
    {
        var endedInvitation = new RoomInvitationEndedEventArgs(hostNickname, inviteeNickname, reason);
        InvitationEnded?.Invoke(this, endedInvitation);
    }

    private PrivateRoom AnswerRoom()
    {
        ThrowFailure();
        if (NextRoom is null)
        {
            throw new InvalidOperationException("The fake has no room to answer with.");
        }

        return NextRoom;
    }

    private void ThrowFailure()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
