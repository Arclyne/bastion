using System;
using Bastion.Contracts.Rooms;
using Bastion.Domain.Common;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;

namespace Bastion.Server.Host.Rooms;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class RoomService : IRoomService
{
    private const string ServerFailureReason = "The server could not complete the room request.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(RoomService));

    private readonly IPrivateRoomService _privateRoomService;
    private readonly TimeProvider _timeProvider;

    public RoomService(IPrivateRoomService privateRoomService, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(privateRoomService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _privateRoomService = privateRoomService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public RoomState CreateRoom(string? sessionToken, RoomOptions? options)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        RequestedRoomSettings requestedSettings = RequireSettings(options, nameof(CreateRoom));
        Func<RoomSnapshot> createRoom = () => _privateRoomService.CreateRoom(token, requestedSettings, GetUtcNow());
        RoomSnapshot room = TranslateRoomFailures(nameof(CreateRoom), createRoom);
        return RoomTranslator.ToState(room, GetUtcNow());
    }

    /// <inheritdoc/>
    public RoomState JoinRoom(string? sessionToken, string? code)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string roomCode = code ?? string.Empty;
        Func<RoomSnapshot> joinRoom = () => _privateRoomService.JoinRoom(token, roomCode, GetUtcNow());
        RoomSnapshot room = TranslateRoomFailures(nameof(JoinRoom), joinRoom);
        return RoomTranslator.ToState(room, GetUtcNow());
    }

    /// <inheritdoc/>
    public RoomState SetReady(string? sessionToken, bool isReady)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<RoomSnapshot> setReady = () => _privateRoomService.SetReady(token, isReady, GetUtcNow());
        RoomSnapshot room = TranslateRoomFailures(nameof(SetReady), setReady);
        return RoomTranslator.ToState(room, GetUtcNow());
    }

    /// <inheritdoc/>
    public RoomState ChangeOptions(string? sessionToken, RoomOptions? options)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        RequestedRoomSettings requestedSettings = RequireSettings(options, nameof(ChangeOptions));
        Func<RoomSnapshot> changeOptions =
            () => _privateRoomService.ChangeSettings(token, requestedSettings, GetUtcNow());
        RoomSnapshot room = TranslateRoomFailures(nameof(ChangeOptions), changeOptions);
        return RoomTranslator.ToState(room, GetUtcNow());
    }

    /// <inheritdoc/>
    public void StartMatch(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Action startMatch = () => _privateRoomService.StartMatch(token, GetUtcNow());
        TranslateRoomFailures(nameof(StartMatch), startMatch);
    }

    /// <inheritdoc/>
    public RoomState KickPlayer(string? sessionToken, string? nickname)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string kickedNickname = nickname ?? string.Empty;
        Func<RoomSnapshot> kickPlayer = () => _privateRoomService.KickPlayer(token, kickedNickname, GetUtcNow());
        RoomSnapshot room = TranslateRoomFailures(nameof(KickPlayer), kickPlayer);
        _logger.Info($"A host kicked a player from their room. RoomId={room.Identity.RoomId}");
        return RoomTranslator.ToState(room, GetUtcNow());
    }

    /// <inheritdoc/>
    public void LeaveRoom(string? sessionToken)
    {
        Action<string> leaveRoom = token => _privateRoomService.LeaveRoom(token, GetUtcNow());
        LogOneWayFailures(nameof(LeaveRoom), sessionToken, leaveRoom);
    }

    /// <inheritdoc/>
    public OwnRoomResult FindOwnRoom(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<Lookup<RoomSnapshot>> findOwnRoom = () => _privateRoomService.FindOwnRoom(token, GetUtcNow());
        Lookup<RoomSnapshot> foundRoom = TranslateRoomFailures(nameof(FindOwnRoom), findOwnRoom);
        return RoomTranslator.ToOwnRoomResult(foundRoom, GetUtcNow());
    }

    private static RequestedRoomSettings RequireSettings(RoomOptions? options, string operationName)
    {
        if (options is null || !Enum.IsDefined(options.GameMode))
        {
            _logger.Warn($"A room request arrived without valid settings. Operation={operationName}");
            var invalidSettings = new RoomRejectedException(RoomRejection.InvalidSettings);
            throw RoomTranslator.ToFault(invalidSettings);
        }

        return RoomTranslator.ToRequestedSettings(options);
    }

    private static void LogOneWayFailures(string operationName, string? sessionToken, Action<string> operation)
    {
        if (sessionToken is null)
        {
            _logger.Warn($"A one-way room request arrived without a session. Operation={operationName}");
            return;
        }

        try
        {
            operation(sessionToken);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn(
                $"A one-way room request was ignored because the session is not valid. Operation={operationName}",
                ex);
        }
    }

    private static TResult TranslateRoomFailures<TResult>(string operationName, Func<TResult> operation)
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
            throw RoomTranslator.ToRoomRejectedFault(ex);
        }
        catch (RoomRejectedException ex)
        {
            throw RoomTranslator.ToFault(ex);
        }
        catch (RoomCodeUnavailableException ex)
        {
            _logger.Error($"No free room code was found during a room request. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private static void TranslateRoomFailures(string operationName, Action operation)
    {
        Func<bool> completeOperation = () => CompleteOperation(operation);
        TranslateRoomFailures(operationName, completeOperation);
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
