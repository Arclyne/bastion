using System.ServiceModel;
using Bastion.Contracts.Sessions;

namespace Bastion.Contracts.Leaderboards;

/// <summary>
/// Shows logged-in players the leaderboard of a game mode, global or among their friends, and finds players with their
/// entry in it. Only registered players can read it.
/// </summary>
[ServiceContract]
public interface ILeaderboardService
{
    /// <summary>
    /// Lists one page of the players who qualify for the leaderboard of a game mode, ordered by elo and then by who
    /// reached it first, with the player's own entry.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="selection">
    /// The game mode, the scope and the zero-based page to list; a page outside the leaderboard lists the nearest one.
    /// </param>
    /// <returns>
    /// The entries of the page, the page that was listed, the page count, the qualified player count and the
    /// player's own entry, whose position is <see cref="LeaderboardEntry.NoPosition"/> while the player does not
    /// qualify.
    /// </returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="LeaderboardRejectedFault"/>: the account is a guest, the selection is missing, or no active game
    /// mode has its code.
    /// </exception>
    /// <exception cref="FaultException">
    /// The server could not read the leaderboard; the reason carries an incident identifier.
    /// </exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(LeaderboardRejectedFault))]
    LeaderboardPage ListLeaderboardPage(string? sessionToken, LeaderboardSelection? selection);

    /// <summary>
    /// Finds players by friend code or, if the text is not the code of anyone, by the start of their nickname, each one
    /// with their entry in the global leaderboard of a game mode.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="searchTerm">The game mode and the friend code or the start of the nickname to look for.</param>
    /// <returns>
    /// The players found with their entry, whose position is <see cref="LeaderboardEntry.NoPosition"/> while the
    /// player does not qualify, or none if the text is missing or too short.
    /// </returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="LeaderboardRejectedFault"/>: the account is a guest, the search term is missing, or no active
    /// game mode has its code.
    /// </exception>
    /// <exception cref="FaultException">
    /// The server could not read the leaderboard; the reason carries an incident identifier.
    /// </exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(LeaderboardRejectedFault))]
    LeaderboardEntry[] SearchLeaderboardPlayers(string? sessionToken, LeaderboardSearchTerm? searchTerm);
}
