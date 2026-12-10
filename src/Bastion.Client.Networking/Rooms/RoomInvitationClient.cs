using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Notifications.Rooms;
using Bastion.Contracts.Rooms;

namespace Bastion.Client.Networking.Rooms;

public sealed class RoomInvitationClient : IRoomInvitationClient
{
    private readonly IServiceChannel<IRoomInvitationService> _channel;
    private readonly INotificationClient _notificationClient;

    public RoomInvitationClient(
        IServiceChannel<IRoomInvitationService> channel,
        INotificationClient notificationClient)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(notificationClient);

        _channel = channel;
        _notificationClient = notificationClient;
    }

    public event EventHandler<RoomInvitationReceivedEventArgs>? InvitationReceived
    {
        add => _notificationClient.RoomInvitationReceived += value;
        remove => _notificationClient.RoomInvitationReceived -= value;
    }

    public event EventHandler<RoomInvitationEndedEventArgs>? InvitationEnded
    {
        add => _notificationClient.RoomInvitationEnded += value;
        remove => _notificationClient.RoomInvitationEnded -= value;
    }

    public PrivateRoom InviteFriend(string sessionToken, string friendCode, PrivateRoomOptions options)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(friendCode);
        ArgumentNullException.ThrowIfNull(options);

        var challenge = RoomInvitationContractTranslator.ToFriendChallenge(friendCode, options);
        Func<IRoomInvitationService, RoomState> inviteFriend = service => service.InviteFriend(sessionToken, challenge);
        RoomState state = Call(inviteFriend);
        return RoomContractTranslator.ToPrivateRoom(state);
    }

    public PrivateRoom AcceptInvitation(string sessionToken, string hostNickname)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(hostNickname);

        Func<IRoomInvitationService, RoomState> acceptInvitation =
            service => service.AcceptInvitation(sessionToken, hostNickname);
        RoomState state = Call(acceptInvitation);
        return RoomContractTranslator.ToPrivateRoom(state);
    }

    public void DeclineInvitation(string sessionToken, string hostNickname)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(hostNickname);

        Action<IRoomInvitationService> declineInvitation =
            service => service.DeclineInvitation(sessionToken, hostNickname);
        Call(declineInvitation);
    }

    private void Call(Action<IRoomInvitationService> operation)
    {
        Func<IRoomInvitationService, bool> completeOperation = service => CompleteOperation(operation, service);
        Call(completeOperation);
    }

    private static bool CompleteOperation(Action<IRoomInvitationService> operation, IRoomInvitationService service)
    {
        operation(service);
        return true;
    }

    private TResult Call<TResult>(Func<IRoomInvitationService, TResult> operation)
    {
        try
        {
            return _channel.Call(operation);
        }
        catch (CommunicationException ex)
        {
            throw ToServiceCallException(ex);
        }
        catch (TimeoutException ex)
        {
            throw ToServiceCallException(ex);
        }
    }

    private static Exception ToServiceCallException(Exception cause)
    {
        Exception translated = cause switch
        {
            FaultException<RoomInvitationRejectedFault> invitationRejected => ToInvitationRejectedException(invitationRejected),
            FaultException<RoomRejectedFault> roomRejected => ToRoomRejectedException(roomRejected),
            _ => ServiceFailureTranslator.ToServiceCallException(cause),
        };
        return translated;
    }

    private static InvitationRejectedException ToInvitationRejectedException(
        FaultException<RoomInvitationRejectedFault> fault)
    {
        RoomInvitationRejectedFault detail = fault.Detail;
        InvitationRejection rejection = RoomInvitationContractTranslator.ToRejection(detail.Reason);
        var remainingTime = TimeSpan.FromSeconds(detail.RemainingSeconds);
        return new InvitationRejectedException(rejection, remainingTime, fault);
    }

    private static RoomRejectedException ToRoomRejectedException(FaultException<RoomRejectedFault> fault)
    {
        RoomRejection rejection = RoomContractTranslator.ToRejection(fault.Detail.Reason);
        var retryDelay = TimeSpan.FromSeconds(fault.Detail.RetryAfterSeconds);
        return new RoomRejectedException(rejection, retryDelay, fault);
    }
}
