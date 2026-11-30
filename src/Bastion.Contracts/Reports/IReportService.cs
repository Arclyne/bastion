using System.ServiceModel;
using Bastion.Contracts.Sessions;

namespace Bastion.Contracts.Reports;

/// <summary>
/// Reports the conduct of another player. The evidence goes by reference: the match both played or the room both are
/// in. The reporter is never told what happened with the report or whether the reported player was sanctioned.
/// </summary>
[ServiceContract]
public interface IReportService
{
    /// <summary>
    /// Checks and saves the report. When three different players have pending reports against the same player, that
    /// player receives the next strike: the chat is restricted for a day, then the account is suspended for a week,
    /// then it is banned.
    /// </summary>
    /// <param name="sessionToken">The token of the reporter's open session.</param>
    /// <param name="form">The reported player, the reason, the optional description and the evidence to attach.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="ReportRejectedFault"/>: the reporter is a guest; the reported player does not exist, is the
    /// reporter or did not share the attached match or room; the reason is unknown; the description is too long; the
    /// reporter already reported that player for the same match, the same room or, without evidence, in the last day;
    /// or the reporter reached the limit of reports, and the detail says how many minutes to wait.
    /// </exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(ReportRejectedFault))]
    void ReportPlayer(string? sessionToken, PlayerReportForm? form);
}
