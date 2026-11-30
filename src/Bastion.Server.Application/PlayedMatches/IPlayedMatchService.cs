using System;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.PlayedMatches;

/// <summary>
/// Reads the finished matches of the logged-in player, ranked and private, newest first, a page at a time.
/// </summary>
public interface IPlayedMatchService
{
    /// <summary>
    /// Reads one page of the player's finished matches, filtered by game mode and by how they ended. An empty filter
    /// means any; a page past the last one comes back empty.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="selection">The game modes, the end reasons and the page to read.</param>
    /// <param name="now">The time of the request.</param>
    /// <returns>The matches of the page with their rivals, and how many pages there are.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="sessionToken"/> or <paramref name="selection"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    PlayedMatchPage ListPlayedMatches(string sessionToken, PlayedMatchSelection selection, DateTime now);
}
