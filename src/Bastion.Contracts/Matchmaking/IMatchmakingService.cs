using System.ServiceModel;
using Bastion.Contracts.Sessions;

namespace Bastion.Contracts.Matchmaking;

/// <summary>
/// Puts a logged-in player in the ranked matchmaking pool and takes them out of it.
/// The outcome of a search arrives through the notification channel opened with <see cref="ISessionService"/>.
/// </summary>
[ServiceContract]
public interface IMatchmakingService
{
    /// <summary>
    /// Starts a ranked search for the player of the session in the chosen mode and clock.
    /// A repeated request keeps the waiting time; a request with another choice replaces the search.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="options">The game mode and the clock, in minutes, the player wants to play.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="SearchRejectedFault"/>: the player is a guest, has no notification channel, has an unfinished
    /// match, is in a room, or chose a mode or clock that is not offered.
    /// </exception>
    /// <exception cref="FaultException">
    /// The server could not read the session or the unfinished matches of the player.
    /// </exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(SearchRejectedFault))]
    void StartSearch(string? sessionToken, SearchOptions? options);

    /// <summary>
    /// Ends the player's search. When it returns, the player is no longer in the pool.
    /// Does nothing if the player is not searching or if the search was moved to another device.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException">The server could not read the session.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    void CancelSearch(string? sessionToken);

    /// <summary>
    /// Answers the presence check, so the search goes on. A late answer is ignored,
    /// and so is one from a device that no longer has the search.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException">The server could not read the session.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    void ConfirmPresence(string? sessionToken);
}
