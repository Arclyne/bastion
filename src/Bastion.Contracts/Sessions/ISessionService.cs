using System.ServiceModel;
using Bastion.Contracts.Notifications;

namespace Bastion.Contracts.Sessions;

/// <summary>
/// Opens the duplex channel through which the server sends notifications to a logged-in player.
/// </summary>
[ServiceContract(CallbackContract = typeof(INotificationCallback))]
public interface ISessionService
{
    /// <summary>
    /// Registers the caller's callback channel for the player of the session, replacing any earlier one.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <exception cref="FaultException{TDetail}">With <see cref="InvalidSessionFault"/>: the session is not open.</exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    void Subscribe(string? sessionToken);

    /// <summary>
    /// Tells the server that the client is still there. The server answers, so the client also finds out when the
    /// connection is gone. The client calls it every <see cref="ConnectionSignal.Interval"/>; the server closes the
    /// channel after <see cref="ConnectionSignal.LongestSilence"/> without hearing from it.
    /// </summary>
    [OperationContract]
    void KeepAlive();
}
