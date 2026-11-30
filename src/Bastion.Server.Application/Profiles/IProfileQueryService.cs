using System;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Profiles;

/// <summary>
/// Reads the profile card of a player as another player, or the same one, sees it: the nickname, the icon, the links
/// to social networks, the record in each active game mode and how the viewer is related to that player.
/// </summary>
public interface IProfileQueryService
{
    /// <summary>
    /// Reads the profile of the player with the given nickname. A guest has no links and no records; a registered
    /// player has one record for each active game mode, with the starting rating when the player has not played it.
    /// The profile of another player also has the score between both players over every finished match they played
    /// together and the most recent of those matches.
    /// </summary>
    /// <param name="sessionToken">The token of the viewer's open session.</param>
    /// <param name="nickname">The nickname of the player whose profile is shown.</param>
    /// <param name="now">The time of the request.</param>
    /// <returns>The profile of the player and the viewer's relationship to that player.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="sessionToken"/> or <paramref name="nickname"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="ProfileRejectedException">
    /// No active account has that nickname: it does not exist, or it was deleted, suspended or banned.
    /// </exception>
    PlayerProfile GetProfile(string sessionToken, string nickname, DateTime now);
}
