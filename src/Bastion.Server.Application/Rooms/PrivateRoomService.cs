using System;
using Bastion.Domain.Common;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Rooms;

/// <inheritdoc/>
public sealed class PrivateRoomService : IPrivateRoomService
{
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IRoomPlayerVerifier _playerVerifier;
    private readonly IRoomSettingsValidator _settingsValidator;
    private readonly IRoomKeeper _roomKeeper;
    private readonly IPlayingDevice _playingDevice;

    public PrivateRoomService(
        ISessionVerifier sessionVerifier,
        IRoomPlayerVerifier playerVerifier,
        IRoomSettingsValidator settingsValidator,
        IRoomKeeper roomKeeper,
        IPlayingDevice playingDevice)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(playerVerifier);
        ArgumentNullException.ThrowIfNull(settingsValidator);
        ArgumentNullException.ThrowIfNull(roomKeeper);
        ArgumentNullException.ThrowIfNull(playingDevice);

        _sessionVerifier = sessionVerifier;
        _playerVerifier = playerVerifier;
        _settingsValidator = settingsValidator;
        _roomKeeper = roomKeeper;
        _playingDevice = playingDevice;
    }

    /// <inheritdoc/>
    public RoomSnapshot CreateRoom(string sessionToken, RequestedRoomSettings requestedSettings, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(requestedSettings);

        ConnectedPlayer host = _playerVerifier.VerifyRegisteredPlayerCanEnterRoom(sessionToken, now);
        RoomSettings settings = _settingsValidator.Validate(requestedSettings);
        PlayFromThisDevice(sessionToken, now);
        return _roomKeeper.Open(host, settings, now);
    }

    /// <inheritdoc/>
    public RoomSnapshot JoinRoom(string sessionToken, string code, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(code);

        ConnectedPlayer player = _playerVerifier.VerifyPlayerCanEnterRoom(sessionToken, now);
        string normalizedCode = RoomPolicy.NormalizeCode(code);
        PlayFromThisDevice(sessionToken, now);
        return _roomKeeper.Join(player, normalizedCode, now);
    }

    /// <inheritdoc/>
    public RoomSnapshot SetReady(string sessionToken, bool isReady, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        return _roomKeeper.SetReady(player.AccountId, isReady);
    }

    /// <inheritdoc/>
    public RoomSnapshot ChangeSettings(string sessionToken, RequestedRoomSettings requestedSettings, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(requestedSettings);

        ConnectedPlayer host = _sessionVerifier.Verify(sessionToken, now);
        RoomSettings settings = _settingsValidator.Validate(requestedSettings);
        return _roomKeeper.ChangeSettings(host.AccountId, settings, now);
    }

    /// <inheritdoc/>
    public RoomSnapshot KickPlayer(string sessionToken, string nickname, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(nickname);

        ConnectedPlayer host = _sessionVerifier.Verify(sessionToken, now);
        return _roomKeeper.Kick(host.AccountId, nickname);
    }

    /// <inheritdoc/>
    public int StartMatch(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer host = _sessionVerifier.Verify(sessionToken, now);
        return _roomKeeper.StartMatch(host.AccountId, now);
    }

    /// <inheritdoc/>
    public void LeaveRoom(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        _roomKeeper.Leave(player.AccountId, now);
    }

    /// <inheritdoc/>
    public Lookup<RoomSnapshot> FindOwnRoom(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        PlayerSession session = _sessionVerifier.VerifySession(sessionToken, now);
        Lookup<RoomSnapshot> foundRoom = _roomKeeper.ReturnToRoom(session.AccountId);
        if (foundRoom.IsFound)
        {
            _playingDevice.MoveTo(session);
        }

        return foundRoom;
    }

    private void PlayFromThisDevice(string sessionToken, DateTime now)
    {
        PlayerSession session = _sessionVerifier.VerifySession(sessionToken, now);
        _playingDevice.MoveTo(session);
    }
}
