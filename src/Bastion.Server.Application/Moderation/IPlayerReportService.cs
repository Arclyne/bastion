using Bastion.Domain.Common;
using Bastion.Domain.Moderation;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Application.Moderation;

/// <summary>
/// Saves a report against another player and, when three different players have pending reports against the same
/// player, applies the strike that follows to that player (CU-27).
/// </summary>
public interface IPlayerReportService
{
    /// <summary>
    /// Checks and saves the report. Evidence goes by reference: the match the two played, or the room both are in.
    /// </summary>
    /// <param name="attempt">The reporter's session, connection and moment of the attempt.</param>
    /// <param name="report">What the reporter filled in.</param>
    /// <returns>The sanction the strike applied, or none when the report did not end in a strike.</returns>
    Lookup<Sanction> ReportPlayer(SessionAttempt attempt, PlayerReport report);
}
