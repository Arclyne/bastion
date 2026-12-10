using System;
using Bastion.Domain.Profiles;
using Bastion.Domain.Rooms;

namespace Bastion.Server.Application.Rooms.Invitations;

public sealed record InvitationSnapshot
{
    public required int AccountId { get; init; }

    public required string Nickname { get; init; }

    public required DateTime ExpiresAt { get; init; }

    public required ProfileAvatar Avatar { get; init; }

    public static InvitationSnapshot Capture(RoomInvitation invitation)
    {
        ArgumentNullException.ThrowIfNull(invitation);

        return new InvitationSnapshot
        {
            AccountId = invitation.Invitee.AccountId,
            Nickname = invitation.Invitee.Nickname,
            ExpiresAt = invitation.ExpiresAt,
            Avatar = invitation.Invitee.Avatar,
        };
    }
}
