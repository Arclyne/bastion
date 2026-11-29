using System;
using System.Collections.Generic;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Ranking;

/// <summary>
/// Builds the ranking of a game mode, global or among the player's friends, and finds players in it.
/// </summary>
public interface IRankingService
{
    /// <summary>
    /// Lists one page of the players who qualify for the ranking of a game mode, ordered by elo and then by who reached
    /// it first, with the player's own entry.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="selection">The game mode, the scope and the page to list.</param>
    /// <param name="now">The current UTC time, used to check the session.</param>
    /// <returns>
    /// The entries of the page, the page that was listed with the page count and the qualified player count, and the
    /// player's own entry, which has no position while the player does not qualify.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="sessionToken"/> or <paramref name="selection"/> is null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The scope of <paramref name="selection"/> is not a known scope.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="RankingRejectedException">No active game mode has the requested code.</exception>
    /// <exception cref="MatchRepositoryException">
    /// The game mode or the player's own statistics in it could not be read.
    /// </exception>
    RankingPage ListRankingPage(string sessionToken, RankingSelection selection, DateTime now);

    /// <summary>
    /// Finds players by friend code or, if the text is not the code of anyone, by the start of their nickname, each one
    /// with their entry in the global ranking of a game mode.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="searchTerm">The game mode and the friend code or the start of the nickname to look for.</param>
    /// <param name="now">The current UTC time, used to check the session.</param>
    /// <returns>The players found with their entry, or an empty list if the text is too short.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="sessionToken"/> or <paramref name="searchTerm"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session is not open.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="RankingRejectedException">No active game mode has the requested code.</exception>
    /// <exception cref="MatchRepositoryException">
    /// The game mode or the statistics of the players found in it could not be read.
    /// </exception>
    IReadOnlyList<RankingEntry> SearchRanking(string sessionToken, RankingSearchTerm searchTerm, DateTime now);
}
