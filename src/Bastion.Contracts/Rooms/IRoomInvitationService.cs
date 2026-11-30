using System.ServiceModel;
using Bastion.Contracts.Sessions;

namespace Bastion.Contracts.Rooms;

/// <summary>
/// Invites an online friend to a private room without sharing its code, and lets the friend accept or decline. An
/// invitation expires after a minute; the room is a friendly room like any other, so its match does not change elo.
/// </summary>
[ServiceContract]
public interface IRoomInvitationService
{
    /// <summary>
    /// Invites the friend with the given code to the room the player hosts, or to a new room with the given options
    /// when the player is not in a room. The friend gets a notice; the room keeps a seat for the friend.
    /// </summary>
    /// <param name="sessionToken">The token of the inviting player's open session.</param>
    /// <param name="challenge">The friend code and the options of the room to open if there is none.</param>
    /// <returns>The room with the invited friend's reserved seat.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="RoomInvitationRejectedFault"/>: the player is a guest, the code is not a friend's, the friend is
    /// offline, playing, searching or in a room, or already has an invitation from the player (with the seconds it has
    /// left).
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="RoomRejectedFault"/>: the player is searching or playing, is in someone else's room, the room
    /// is full or the options are not valid.
    /// </exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(RoomInvitationRejectedFault))]
    [FaultContract(typeof(RoomRejectedFault))]
    RoomState InviteFriend(string? sessionToken, FriendChallenge? challenge);

    /// <summary>
    /// Accepts the invitation of the host with the given nickname and seats the player in the room without its code.
    /// </summary>
    /// <param name="sessionToken">The token of the invited player's open session.</param>
    /// <param name="hostNickname">The nickname of the player who sent the invitation.</param>
    /// <returns>The room the player joined.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="RoomInvitationRejectedFault"/>: the player is a guest, the invitation expired or the room is
    /// gone.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="RoomRejectedFault"/>: the player is searching a match, playing one or already in a room.
    /// </exception>
    /// <exception cref="FaultException">The server could not read the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(RoomInvitationRejectedFault))]
    [FaultContract(typeof(RoomRejectedFault))]
    RoomState AcceptInvitation(string? sessionToken, string? hostNickname);

    /// <summary>
    /// Declines the invitation of the host with the given nickname; the host is told and the seat is freed.
    /// </summary>
    /// <param name="sessionToken">The token of the invited player's open session.</param>
    /// <param name="hostNickname">The nickname of the player who sent the invitation.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="RoomInvitationRejectedFault"/>: the player is a guest or the invitation already ended.
    /// </exception>
    /// <exception cref="FaultException">The server could not read the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(RoomInvitationRejectedFault))]
    void DeclineInvitation(string? sessionToken, string? hostNickname);
}
