using System;

namespace Bastion.Server.Application.Matches.Closure;

/// <summary>
/// Closes again the matches whose closure could not be saved, as the game server keeps their result in memory until
/// the database takes it.
/// </summary>
public interface IMatchClosureRetryService
{
    /// <summary>
    /// Tries again the closure of each kept match whose next attempt is due. A closure that is saved leaves memory and
    /// the players learn the result; one that fails again waits longer before the next attempt.
    /// </summary>
    /// <param name="now">The current UTC time, compared with the next attempt of each kept closure.</param>
    void RetryDueClosures(DateTime now);
}
