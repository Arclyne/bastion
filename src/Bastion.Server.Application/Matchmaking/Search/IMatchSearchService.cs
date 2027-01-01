using System;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Matchmaking.Search;

/// <summary>
/// Puts registered players in the ranked matchmaking pool and takes them out of it.
/// </summary>
public interface IMatchSearchService
{
    /// <summary>
    /// Starts a ranked search for the player of the session in the chosen mode and clock.
    /// A repeated request keeps the waiting time; a request with another choice replaces the search.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="choice">The game mode and clock the player wants to play.</param>
    /// <param name="now">The current UTC time, used as the start of the search.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sessionToken"/> or <paramref name="choice"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="SearchRejectedException">The player cannot search; the rejection says why.</exception>
    /// <exception cref="MatchRepositoryException">The unfinished matches of the player could not be checked.</exception>
    void StartSearch(string sessionToken, SearchChoice choice, DateTime now);

    /// <summary>
    /// Ends the player's search. Does nothing if the player is not searching
    /// or if the search was moved to another device.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="now">The current UTC time.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sessionToken"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    void CancelSearch(string sessionToken, DateTime now);

    /// <summary>
    /// Confirms that the player is still waiting, so the search goes on. A late confirmation is ignored,
    /// and so is one from a device that no longer has the search.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="now">The current UTC time, from which the next presence check is counted.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sessionToken"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    void ConfirmPresence(string sessionToken, DateTime now);
}
