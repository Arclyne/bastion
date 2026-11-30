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
    /// <returns>Whether the report ended in a strike that suspended or banned the reported account.</returns>
    ReportOutcome ReportPlayer(SessionAttempt attempt, PlayerReport report);
}
