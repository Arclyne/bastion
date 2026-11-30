using System;

namespace Bastion.Server.Application.Rooms;

public sealed record RoomInvitationDesk
{
    public RoomInvitationDesk(
        IRoomPlayerVerifier playerVerifier,
        IRoomSettingsValidator settingsValidator,
        IRoomKeeper roomKeeper)
    {
        ArgumentNullException.ThrowIfNull(playerVerifier);
        ArgumentNullException.ThrowIfNull(settingsValidator);
        ArgumentNullException.ThrowIfNull(roomKeeper);

        PlayerVerifier = playerVerifier;
        SettingsValidator = settingsValidator;
        RoomKeeper = roomKeeper;
    }

    public IRoomPlayerVerifier PlayerVerifier { get; }

    public IRoomSettingsValidator SettingsValidator { get; }

    public IRoomKeeper RoomKeeper { get; }
}
