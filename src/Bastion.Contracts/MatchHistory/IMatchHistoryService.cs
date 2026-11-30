using System.ServiceModel;
using Bastion.Contracts.Sessions;

namespace Bastion.Contracts.MatchHistory;

/// <summary>
/// Reads the finished matches of the logged-in player, ranked and private, newest first, a page at a time.
/// </summary>
[ServiceContract]
public interface IMatchHistoryService
{
    /// <summary>
    /// Reads one page of the player's finished matches, filtered by game mode and by how they ended. A page past the
    /// last one comes back empty.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session; guests can read their history too.</param>
    /// <param name="selection">The game mode filter, the end filter and the page to read.</param>
    /// <returns>The matches of the page, each with its result, rivals, duration and elo change.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="MatchHistoryRejectedFault"/>: the selection is missing, uses an unknown filter or asks for a
    /// negative page.
    /// </exception>
    /// <exception cref="FaultException">The server could not read the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(MatchHistoryRejectedFault))]
    MatchHistoryPage ListMatchHistory(string? sessionToken, MatchHistorySelection? selection);
}
