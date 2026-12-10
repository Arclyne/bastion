using System;
using System.Data.Common;
using Bastion.Contracts.Rooms;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Rooms;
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
        Func<RoomState> inviteFriend = () => InviteFriendThroughApplication(token, invitation);
        return TranslateInvitationFailures(nameof(InviteFriend), inviteFriend);
    }

    /// <inheritdoc/>
    public RoomState AcceptInvitation(string? sessionToken, string? hostNickname)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string nickname = hostNickname ?? string.Empty;
        Func<RoomState> acceptInvitation = () => AcceptInvitationThroughApplication(token, nickname);
        return TranslateInvitationFailures(nameof(AcceptInvitation), acceptInvitation);
    }

    /// <inheritdoc/>
    public void DeclineInvitation(string? sessionToken, string? hostNickname)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string nickname = hostNickname ?? string.Empty;
        Func<bool> declineInvitation = () => DeclineInvitationThroughApplication(token, nickname);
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

    private RoomState InviteFriendThroughApplication(string token, RequestedInvitation invitation)
    {
        DateTime now = GetUtcNow();
        RoomSnapshot room = _friendInvitationService.InviteFriend(token, invitation, now);
        _logger.Info($"A player invited a friend to a room. RoomId={room.Identity.RoomId}");
        return RoomTranslator.ToState(room, now);
    }

    private RoomState AcceptInvitationThroughApplication(string token, string hostNickname)
    {
        DateTime now = GetUtcNow();
        RoomSnapshot room = _friendInvitationService.AcceptInvitation(token, hostNickname, now);
        return RoomTranslator.ToState(room, now);
    }

    private bool DeclineInvitationThroughApplication(string token, string hostNickname)
    {
        _friendInvitationService.DeclineInvitation(token, hostNickname, GetUtcNow());
        return true;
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
        catch (RoomRepositoryException ex)
        {
            _logger.Error($"The room repository failed during an invitation. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (MatchRepositoryException ex)
        {
            _logger.Error($"The match repository failed during an invitation. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DbException ex)
        {
            _logger.Error($"A database command failed during an invitation. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
