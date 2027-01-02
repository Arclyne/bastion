using System;
using System.Collections.Generic;
using Bastion.Client.Networking.Notifications.Rooms;
using Bastion.Client.Networking.Rooms;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeRoomInvitationClient : IRoomInvitationClient
{
    public FakeRoomInvitationClient()
    {
        InvitedFriendCodes = [];
        AcceptedHostNicknames = [];
    }

    public event EventHandler<RoomInvitationStartedEventArgs>? InvitationStarted;

    public event EventHandler<RoomInvitationEndedEventArgs>? InvitationEnded;

    public PrivateRoom? NextRoom { get; set; }

    public Exception? Failure { get; set; }

    public string InviteeEndedDuringAnswer { get; set; } = string.Empty;

    public List<string> InvitedFriendCodes { get; }

    public PrivateRoomOptions? InvitedOptions { get; private set; }

    public Action? AnswerArrived { get; set; }

    public List<string> AcceptedHostNicknames { get; }

    public PrivateRoom InviteFriend(string sessionToken, string friendCode, PrivateRoomOptions options)
    {
        InvitedFriendCodes.Add(friendCode);
        InvitedOptions = options;
        return AnswerRoom();
    }

    public PrivateRoom AcceptInvitation(string sessionToken, string hostNickname)
    {
        AcceptedHostNicknames.Add(hostNickname);
        AnswerArrived?.Invoke();
        RaiseEndDuringAnswer(hostNickname, InvitationEndReason.Accepted);
        return AnswerRoom();
    }

    public void DeclineInvitation(string sessionToken, string hostNickname)
    {
        AnswerArrived?.Invoke();
        RaiseEndDuringAnswer(hostNickname, InvitationEndReason.Declined);
        ThrowFailure();
    }

    public void RaiseInvitationStarted(string hostNickname, PrivateRoomOptions options, TimeSpan remainingTime)
    {
        var invitation = new RoomInvitationStartedEventArgs(hostNickname, options, remainingTime);
        InvitationStarted?.Invoke(this, invitation);
    }

    public void RaiseInvitationEnded(string hostNickname, string inviteeNickname, InvitationEndReason reason)
    {
        var endedInvitation = new RoomInvitationEndedEventArgs(hostNickname, inviteeNickname, reason);
        InvitationEnded?.Invoke(this, endedInvitation);
    }

    private void RaiseEndDuringAnswer(string hostNickname, InvitationEndReason reason)
    {
        if (InviteeEndedDuringAnswer.Length > 0)
        {
            RaiseInvitationEnded(hostNickname, InviteeEndedDuringAnswer, reason);
        }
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
