using System;
using Bastion.Contracts.Rooms;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Rooms.Invitations;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;

namespace Bastion.Server.Host.Rooms;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class RoomInvitationService : IRoomInvitationService
{
    private const string ServerFailureReason = "The server could not complete the invitation request.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(RoomInvitationService));

    private readonly IFriendInvitationService _friendInvitationService;
    private readonly TimeProvider _timeProvider;

    public RoomInvitationService(IFriendInvitationService friendInvitationService, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(friendInvitationService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _friendInvitationService = friendInvitationService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public RoomState InviteFriend(string? sessionToken, FriendChallenge? challenge)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        RequestedInvitation invitation = RequireChallenge(challenge);
        DateTime now = GetUtcNow();
        Func<RoomSnapshot> inviteFriend = () => _friendInvitationService.InviteFriend(token, invitation, now);
        RoomSnapshot room = TranslateInvitationFailures(nameof(InviteFriend), inviteFriend);
        _logger.Info($"A player invited a friend to a room. RoomId={room.Identity.RoomId}");
        return RoomTranslator.ToState(room, now);
    }

    /// <inheritdoc/>
    public RoomState AcceptInvitation(string? sessionToken, string? hostNickname)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string nickname = hostNickname ?? string.Empty;
        DateTime now = GetUtcNow();
        Func<RoomSnapshot> acceptInvitation = () => _friendInvitationService.AcceptInvitation(token, nickname, now);
        RoomSnapshot room = TranslateInvitationFailures(nameof(AcceptInvitation), acceptInvitation);
        return RoomTranslator.ToState(room, now);
    }

    /// <inheritdoc/>
    public void DeclineInvitation(string? sessionToken, string? hostNickname)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string nickname = hostNickname ?? string.Empty;
        Action declineInvitation = () => _friendInvitationService.DeclineInvitation(token, nickname, GetUtcNow());
        TranslateInvitationFailures(nameof(DeclineInvitation), declineInvitation);
    }

    private static RequestedInvitation RequireChallenge(FriendChallenge? challenge)
    {
        if (challenge is null
            || challenge.FriendCode is null
            || challenge.Options is null
            || !Enum.IsDefined(challenge.Options.GameMode))
        {
            _logger.Warn("A friend invitation arrived without a friend code or valid options.");
            var invalidSettings = new RoomRejectedException(RoomRejection.InvalidSettings);
            throw RoomTranslator.ToFault(invalidSettings);
        }

        RequestedRoomSettings requestedSettings = RoomTranslator.ToRequestedSettings(challenge.Options);
        return new RequestedInvitation(challenge.FriendCode, requestedSettings);
    }

    private static TResult TranslateInvitationFailures<TResult>(string operationName, Func<TResult> operation)
    {
        try
        {
            return operation();
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
        catch (GuestAccountException ex)
        {
            throw RoomTranslator.ToInvitationRejectedFault(ex);
        }
        catch (RoomInvitationRejectedException ex)
        {
            throw RoomTranslator.ToFault(ex);
        }
        catch (RoomRejectedException ex)
        {
            throw RoomTranslator.ToFault(ex);
        }
        catch (RoomCodeUnavailableException ex)
        {
            _logger.Error($"No free room code was found for an invitation. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private static void TranslateInvitationFailures(string operationName, Action operation)
    {
        Func<bool> completeOperation = () => CompleteOperation(operation);
        TranslateInvitationFailures(operationName, completeOperation);
    }

    private static bool CompleteOperation(Action operation)
    {
        operation();
        return true;
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
