using System;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Matches.Moves;

/// <summary>
/// Makes the move of the player who has the turn, moving the pawn or placing a wall, after checking it against the
/// board rebuilt on the server.
/// </summary>
public interface IMatchMoveService
{
    /// <summary>
    /// Moves the pawn of the player of the session to the chosen square, records the move, passes the turn and
    /// notifies every player of the match. A pawn that reaches its goal row ends a two-player match and takes the
    /// best free place in a four-player one; a match that ends records the elo and statistics if it is ranked.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="chosenMove">The match, the move number the player expects and the destination square.</param>
    /// <param name="now">The current UTC time, which closes the player's turn and dates the move.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="sessionToken"/> or <paramref name="chosenMove"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    /// <exception cref="MatchNotJoinedException">
    /// The player is not playing that match, or the match is over.
    /// </exception>
    /// <exception cref="NotYourTurnException">
    /// Another player has the turn or the move number is not the expected one.
    /// </exception>
    /// <exception cref="IllegalMoveException">The pawn cannot reach the destination square.</exception>
    /// <exception cref="MatchRepositoryException">The match could not be read or saved.</exception>
    /// <exception cref="MatchClosurePendingException">
    /// The match ended but its closure could not be saved; the result is kept and the closure is tried again.
    /// </exception>
    void MovePawn(string sessionToken, ChosenPawnMove chosenMove, DateTime now);

    /// <summary>
    /// Places one wall of the player of the session in the chosen groove, records the move, spends the wall, passes
    /// the turn and notifies every player of the match.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="chosenWall">The match, the move number the player expects, the groove and the orientation.</param>
    /// <param name="now">The current UTC time, which closes the player's turn and dates the move.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="sessionToken"/> or <paramref name="chosenWall"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    /// <exception cref="MatchNotJoinedException">
    /// The player is not playing that match, or the match is over.
    /// </exception>
    /// <exception cref="NotYourTurnException">
    /// Another player has the turn or the move number is not the expected one.
    /// </exception>
    /// <exception cref="IllegalWallException">
    /// The player has no walls left, or the wall falls outside the board, takes a groove already used or would leave
    /// a player without a way to the goal.
    /// </exception>
    /// <exception cref="MatchRepositoryException">The match could not be read or saved.</exception>
    /// <exception cref="MatchClosurePendingException">
    /// The match ended but its closure could not be saved; the result is kept and the closure is tried again.
    /// </exception>
    void PlaceWall(string sessionToken, ChosenWall chosenWall, DateTime now);
}
