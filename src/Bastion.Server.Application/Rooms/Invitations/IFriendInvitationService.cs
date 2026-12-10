using System;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Rooms.Invitations;

/// <summary>
/// Invites an online friend to a private room without sharing its code, and lets the friend accept or decline. An
/// invitation expires after a minute; the room is a friendly room like any other, so its match does not change elo.
/// </summary>
public interface IFriendInvitationService
{
    /// <summary>
    /// Invites the friend with the given code to the room the player hosts, or to a new room with the chosen
    /// settings when the player is not in a room.
    /// </summary>
    /// <param name="sessionToken">The token of the inviting player's open session.</param>
    /// <param name="invitation">The friend code and the settings of the room to open if there is none.</param>
    /// <param name="now">The time of the request.</param>
    /// <returns>The room with the invited friend's reserved seat.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="sessionToken"/> or <paramref name="invitation"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The player is a guest, who has no friends to invite.</exception>
    /// <exception cref="RoomInvitationRejectedException">
    /// The code is not a friend's, the friend is offline, playing, searching or in a room, or already has an
    /// invitation from the player; the exception says how long that one has left.
    /// </exception>
    /// <exception cref="RoomRejectedException">
    /// The player is searching a match, is playing one, is in a room hosted by someone else, the room is full or the
    /// settings are not valid.
    /// </exception>
    RoomSnapshot InviteFriend(string sessionToken, RequestedInvitation invitation, DateTime now);

    /// <summary>
    /// Accepts the invitation of the host with the given nickname and seats the player in the host's room without its
    /// code.
    /// </summary>
    /// <param name="sessionToken">The token of the invited player's open session.</param>
    /// <param name="hostNickname">The nickname of the player who sent the invitation.</param>
    /// <param name="now">The time of the request.</param>
    /// <returns>The room the player joined.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="sessionToken"/> or <paramref name="hostNickname"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="RoomInvitationRejectedException">The invitation expired or the room is gone.</exception>
    /// <exception cref="RoomRejectedException">
    /// The player is searching a match, is playing one or is already in a room.
    /// </exception>
    RoomSnapshot AcceptInvitation(string sessionToken, string hostNickname, DateTime now);

    /// <summary>
    /// Declines the invitation of the host with the given nickname and frees the seat it kept.
    /// </summary>
    /// <param name="sessionToken">The token of the invited player's open session.</param>
    /// <param name="hostNickname">The nickname of the player who sent the invitation.</param>
    /// <param name="now">The time of the request.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="sessionToken"/> or <paramref name="hostNickname"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="RoomInvitationRejectedException">The invitation already ended.</exception>
    void DeclineInvitation(string sessionToken, string hostNickname, DateTime now);
}
