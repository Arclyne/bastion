using System;
using Bastion.Domain.Common;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Rooms;

/// <summary>
/// Opens private rooms, lets players join them with their code, keeps the members of each room up to date
/// and starts the private match when the host asks for it.
/// </summary>
public interface IPrivateRoomService
{
    /// <summary>
    /// Opens a private room hosted by the player of the session, with a new code and the chosen settings.
    /// </summary>
    /// <param name="sessionToken">The token of the host's open session.</param>
    /// <param name="requestedSettings">The game mode, walls per player and clock chosen by the host.</param>
    /// <param name="now">The current UTC time, used as the opening time of the room.</param>
    /// <returns>The opened room, with the host in the first seat.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="RoomRejectedException">The player cannot open a room; the rejection says why.</exception>
    /// <exception cref="RoomCodeUnavailableException">No free room code was found.</exception>
    /// <exception cref="RoomRepositoryException">The room could not be created.</exception>
    /// <exception cref="MatchRepositoryException">
    /// The unfinished matches of the player or the game mode could not be read.
    /// </exception>
    RoomSnapshot CreateRoom(string sessionToken, RequestedRoomSettings requestedSettings, DateTime now);

    /// <summary>
    /// Seats the player of the session in the open room with the given code, not ready yet.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="code">The six-character code of the room.</param>
    /// <param name="now">The current UTC time, used to limit the failed codes of the player.</param>
    /// <returns>The room after the player took a seat.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    /// <exception cref="RoomRejectedException">The player cannot join; the rejection says why.</exception>
    /// <exception cref="RoomRepositoryException">
    /// Whether a room with that code started a match could not be checked.
    /// </exception>
    /// <exception cref="MatchRepositoryException">The unfinished matches of the player could not be read.</exception>
    RoomSnapshot JoinRoom(string sessionToken, string code, DateTime now);

    /// <summary>
    /// Marks the player of the session as ready or not ready in their room.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="isReady">Whether the player is ready to play.</param>
    /// <param name="now">The current UTC time.</param>
    /// <returns>The room after the change.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="sessionToken"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    /// <exception cref="RoomRejectedException">The player is not in a room.</exception>
    RoomSnapshot SetReady(string sessionToken, bool isReady, DateTime now);

    /// <summary>
    /// Changes the settings of the room hosted by the player of the session. The other members stop being ready.
    /// </summary>
    /// <param name="sessionToken">The token of the host's open session.</param>
    /// <param name="requestedSettings">The new game mode, walls per player and clock.</param>
    /// <param name="now">The current UTC time, used as the last activity of the room.</param>
    /// <returns>The room after the change.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    /// <exception cref="RoomRejectedException">The settings cannot change; the rejection says why.</exception>
    /// <exception cref="RoomRepositoryException">The room could not be saved.</exception>
    /// <exception cref="MatchRepositoryException">The game mode could not be read.</exception>
    RoomSnapshot ChangeSettings(string sessionToken, RequestedRoomSettings requestedSettings, DateTime now);

    /// <summary>
    /// Takes a member out of the room hosted by the player of the session. The kicked player cannot join that room
    /// again while it stays open, even if they left on their own just before the kick.
    /// </summary>
    /// <param name="sessionToken">The token of the host's open session.</param>
    /// <param name="nickname">The nickname of the member to kick.</param>
    /// <param name="now">The current UTC time.</param>
    /// <returns>The room after the kick; unchanged when nobody with that nickname is in it.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    /// <exception cref="RoomRejectedException">
    /// The player is not hosting a room, or tried to kick themselves.
    /// </exception>
    RoomSnapshot KickPlayer(string sessionToken, string nickname, DateTime now);

    /// <summary>
    /// Creates the private match of the room hosted by the player of the session and tells every member,
    /// as long as every seat is taken and every member is ready. The room leaves the server's memory.
    /// </summary>
    /// <param name="sessionToken">The token of the host's open session.</param>
    /// <param name="now">The current UTC time, used as the start of the match.</param>
    /// <returns>The identifier of the created match.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="sessionToken"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    /// <exception cref="RoomRejectedException">The match cannot start; the rejection says why.</exception>
    /// <exception cref="RoomRepositoryException">The match and the room could not be saved; the room stays open.</exception>
    /// <exception cref="MatchRepositoryException">
    /// The ratings of the members could not be read; the room stays open.
    /// </exception>
    int StartMatch(string sessionToken, DateTime now);

    /// <summary>
    /// Takes the player of the session out of their room. When the host leaves, the next member becomes the host; the
    /// room closes when nobody remains. Does nothing if the player is not in a room.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="now">The current UTC time, used as the closing time of the room.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sessionToken"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    /// <exception cref="RoomRepositoryException">The closed room could not be saved.</exception>
    void LeaveRoom(string sessionToken, DateTime now);

    /// <summary>
    /// Finds the room of the player of the session, so a client that lost a reply or the connection can show where the
    /// player is. A player who had lost the connection takes their seat again, and the others are notified.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="now">The current UTC time.</param>
    /// <returns>The lookup of the player's room; it finds nothing when the player is not in a room.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="sessionToken"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    Lookup<RoomSnapshot> FindOwnRoom(string sessionToken, DateTime now);
}
